using UnityEngine;

namespace Hedgewitch.Vacuum.Demo
{
    /// <summary>
    /// A rigidbody player for an isometric camera: input is interpreted in the camera's basis, the
    /// character turns to face where it is going, and while the vacuum is running it slows down and
    /// turns to face the aim direction instead, the way a Poltergust-style character braces behind
    /// the nozzle.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Rigidbody))]
    public class IsometricPlayerController : MonoBehaviour
    {
        [Header("Wiring")]
        [SerializeField] private PlayerInputReader input;
        [SerializeField] private IsometricCameraRig cameraRig;
        [SerializeField] private VacuumController vacuum;
        [SerializeField] private VacuumAimController aim;

        [Header("Movement")]
        [Min(0f)] [SerializeField] private float moveSpeed = 5f;
        [Min(0.1f)] [SerializeField] private float acceleration = 35f;
        [Min(0.1f)] [SerializeField] private float deceleration = 45f;

        [Tooltip("Speed multiplier while the vacuum is running.")]
        [Range(0.1f, 1f)] [SerializeField] private float vacuumingSpeedScale = 0.45f;

        [Min(0f)] [SerializeField] private float turnSpeed = 720f;

        [Tooltip("Turn speed while an action (a swing, a shot) holds the facing. Faster than walking turns, so attacks go where they are aimed.")]
        [Min(0f)] [SerializeField] private float actionTurnSpeed = 1800f;

        [Header("Jump")]
        [SerializeField] private bool allowJump = true;
        [Min(0f)] [SerializeField] private float jumpSpeed = 5.5f;

        [Tooltip("Extra downward force so jumps feel snappy instead of floaty.")]
        [Min(0f)] [SerializeField] private float fallGravityBoost = 18f;

        [Header("Ground")]
        [SerializeField] private LayerMask groundLayers = 1;

        [Tooltip("How far below the feet the ground still counts as underfoot.")]
        [Min(0.01f)] [SerializeField] private float groundCheckDistance = 0.18f;

        [Min(0.01f)] [SerializeField] private float coyoteTime = 0.12f;

        private Rigidbody body;
        private CapsuleCollider capsule;
        private float footHeight = 1f;
        private float footRadius = 0.5f;
        private Vector3 planarInput;
        private bool jumpQueued;
        private float lastGroundedTime;
        private bool grounded;

        private Vector3 heldFacing;
        private float heldFacingTimer;
        private float heldMoveScale = 1f;
        private float heldMoveScaleTimer;
        private float groundScale = 1f;
        private float groundScaleTimer;
        private Vector3 lungeVelocity;
        private float lungeTimer;
        private Vector3 dashVelocity;
        private float dashTimer;

        public bool IsGrounded => grounded;

        public bool IsVacuuming => vacuum != null && vacuum.IsSucking;

        public bool IsDashing => dashTimer > 0f;

        // Stick or keys in world space with length up to 1
        public Vector3 MoveIntent => planarInput;

        // Overrides walk and aim facing for a while
        public void HoldFacing(Vector3 direction, float seconds)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude < 1e-4f || seconds <= 0f)
            {
                return;
            }

            heldFacing = direction.normalized;
            heldFacingTimer = Mathf.Max(heldFacingTimer, seconds);
        }

        // Latest request wins
        public void HoldMoveScale(float scale, float seconds)
        {
            if (seconds <= 0f)
            {
                return;
            }

            heldMoveScale = Mathf.Clamp01(scale);
            heldMoveScaleTimer = seconds;
        }

        // Slows walking on rough ground such as bog, kept apart from weapon slows so both apply
        public void HoldGroundScale(float scale, float seconds)
        {
            if (seconds <= 0f)
            {
                return;
            }

            groundScale = Mathf.Clamp01(scale);
            groundScaleTimer = Mathf.Max(groundScaleTimer, seconds);
        }

        public float GroundScale => groundScaleTimer > 0f ? groundScale : 1f;

        // Extra velocity on top of walking for swings or recoil
        public void Lunge(Vector3 velocity, float seconds)
        {
            velocity.y = 0f;
            if (seconds <= 0f)
            {
                return;
            }

            lungeVelocity = velocity;
            lungeTimer = seconds;
        }

        // Drives the body at this exact velocity ignoring input and seconds of 0 or less ends it early
        public void Dash(Vector3 velocity, float seconds)
        {
            velocity.y = 0f;
            if (seconds <= 0f)
            {
                EndDash();
                return;
            }

            dashVelocity = velocity;
            dashTimer = seconds;
            lungeTimer = 0f;
        }

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            body.freezeRotation = true;

            // Derive the foot sphere from the collider rather than assuming the pivot is at the
            // feet: a Unity capsule's pivot sits at its centre.
            capsule = GetComponent<CapsuleCollider>();
            if (capsule != null)
            {
                float scaleXZ = Mathf.Max(Mathf.Abs(transform.lossyScale.x), Mathf.Abs(transform.lossyScale.z));
                footRadius = capsule.radius * scaleXZ;
                float halfHeight = Mathf.Max(capsule.height * 0.5f * Mathf.Abs(transform.lossyScale.y), footRadius);
                footHeight = halfHeight - footRadius;
            }

            if (input == null)
            {
                input = GetComponent<PlayerInputReader>();
                if (input == null)
                {
                    input = FindAnyObjectByType<PlayerInputReader>();
                }
            }

            if (vacuum == null)
            {
                vacuum = GetComponentInChildren<VacuumController>();
            }

            if (aim == null)
            {
                aim = GetComponentInChildren<VacuumAimController>();
            }

            if (cameraRig == null)
            {
                cameraRig = FindAnyObjectByType<IsometricCameraRig>();
            }
        }

        // A stagger switches this off so its knockback must not be overwritten by a dash
        private void OnDisable()
        {
            dashTimer = 0f;
            dashVelocity = Vector3.zero;
        }

        private void Update()
        {
            if (input == null)
            {
                return;
            }

            Vector2 move = Vector2.ClampMagnitude(input.Move, 1f);
            Vector3 forward = cameraRig != null ? cameraRig.PlanarForward : Vector3.forward;
            Vector3 right = cameraRig != null ? cameraRig.PlanarRight : Vector3.right;

            planarInput = forward * move.y + right * move.x;
            planarInput.y = 0f;

            if (allowJump && input.JumpPressed)
            {
                jumpQueued = true;
            }
        }

        private void FixedUpdate()
        {
            float deltaTime = Time.fixedDeltaTime;

            grounded = CheckGrounded();
            if (grounded)
            {
                lastGroundedTime = Time.time;
            }

            if (dashTimer > 0f)
            {
                DashBody(deltaTime);
            }
            else
            {
                MoveBody(deltaTime);
            }

            FaceDirection(deltaTime);
            HandleJump();
            ApplyFallBoost();

            heldFacingTimer = Mathf.Max(0f, heldFacingTimer - deltaTime);
            heldMoveScaleTimer = Mathf.Max(0f, heldMoveScaleTimer - deltaTime);
            groundScaleTimer = Mathf.Max(0f, groundScaleTimer - deltaTime);
            lungeTimer = Mathf.Max(0f, lungeTimer - deltaTime);
        }

        private void DashBody(float deltaTime)
        {
            Vector3 velocity = body.linearVelocity;
            body.linearVelocity = new Vector3(dashVelocity.x, velocity.y, dashVelocity.z);

            dashTimer -= deltaTime;
            if (dashTimer <= 0f)
            {
                EndDash();
            }
        }

        // Drops to walking speed so the dash stops crisply instead of sliding
        private void EndDash()
        {
            if (dashTimer <= 0f && dashVelocity == Vector3.zero)
            {
                return;
            }

            dashTimer = 0f;
            dashVelocity = Vector3.zero;
            if (body == null)
            {
                return;
            }

            Vector3 velocity = body.linearVelocity;
            Vector3 planar = Vector3.ClampMagnitude(new Vector3(velocity.x, 0f, velocity.z), moveSpeed);
            body.linearVelocity = new Vector3(planar.x, velocity.y, planar.z);
        }

        private void MoveBody(float deltaTime)
        {
            float speed = moveSpeed * (IsVacuuming ? vacuumingSpeedScale : 1f);
            speed *= GroundScale;
            if (heldMoveScaleTimer > 0f)
            {
                speed *= heldMoveScale;
            }

            Vector3 desired = planarInput * speed;
            if (lungeTimer > 0f)
            {
                desired += lungeVelocity;
            }

            Vector3 velocity = body.linearVelocity;
            Vector3 planar = new Vector3(velocity.x, 0f, velocity.z);
            Vector3 difference = desired - planar;

            float rate = desired.sqrMagnitude > planar.sqrMagnitude ? acceleration : deceleration;
            Vector3 step = Vector3.ClampMagnitude(difference, rate * deltaTime);

            // Airborne control is deliberately weak so a jump commits to its arc.
            if (!grounded)
            {
                step *= 0.35f;
            }

            body.AddForce(step / deltaTime, ForceMode.Acceleration);
        }

        private void FaceDirection(float deltaTime)
        {
            Vector3 facing;
            float rate = turnSpeed;

            if (dashTimer > 0f)
            {
                facing = dashVelocity;
                rate = Mathf.Max(turnSpeed, actionTurnSpeed);
            }
            else if (heldFacingTimer > 0f)
            {
                facing = heldFacing;
                rate = Mathf.Max(turnSpeed, actionTurnSpeed);
            }
            else if (IsVacuuming && aim != null && aim.HasAim)
            {
                facing = aim.AimDirection;
            }
            else
            {
                facing = planarInput;
            }

            facing.y = 0f;
            if (facing.sqrMagnitude < 1e-4f)
            {
                return;
            }

            Quaternion desired = Quaternion.LookRotation(facing.normalized, Vector3.up);
            body.MoveRotation(Quaternion.RotateTowards(transform.rotation, desired, rate * deltaTime));
        }

        private void HandleJump()
        {
            if (!jumpQueued)
            {
                return;
            }

            jumpQueued = false;

            if (Time.time - lastGroundedTime > coyoteTime)
            {
                return;
            }

            Vector3 velocity = body.linearVelocity;
            velocity.y = jumpSpeed;
            body.linearVelocity = velocity;
            lastGroundedTime = -999f;
        }

        private void ApplyFallBoost()
        {
            if (grounded || fallGravityBoost <= 0f)
            {
                return;
            }

            if (body.linearVelocity.y < 0f)
            {
                body.AddForce(Vector3.down * fallGravityBoost, ForceMode.Acceleration);
            }
        }

        private bool CheckGrounded()
        {
            Vector3 origin = FootSphereCentre();
            return Physics.SphereCast(
                origin,
                footRadius * 0.95f,
                Vector3.down,
                out _,
                groundCheckDistance,
                groundLayers,
                QueryTriggerInteraction.Ignore);
        }

        private Vector3 FootSphereCentre()
        {
            Vector3 centre = transform.position;
            if (capsule != null)
            {
                centre += transform.TransformVector(capsule.center);
            }

            return centre - Vector3.up * footHeight;
        }

        private void OnDrawGizmosSelected()
        {
            if (capsule == null)
            {
                capsule = GetComponent<CapsuleCollider>();
            }

            Gizmos.color = grounded ? Color.green : Color.red;
            Gizmos.DrawWireSphere(FootSphereCentre() + Vector3.down * groundCheckDistance, footRadius * 0.95f);
        }
    }
}
