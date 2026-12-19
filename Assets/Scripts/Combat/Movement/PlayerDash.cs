// Dash on the dash button whose look depends on the weapon in hand
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Hedgewitch.Combat
{
    public enum DashStyle
    {
        // Musket vacuum or empty hands
        Regular,

        // Sitting on a horizontal floating broom
        BroomRide,

        // Standing on the bristle head of an upright broom
        BroomSweep
    }

    [Serializable]
    public struct DashMove
    {
        [Min(0f)] public float distance;
        [Min(0.05f)] public float duration;

        public DashMove(float distance, float duration)
        {
            this.distance = distance;
            this.duration = duration;
        }

        public float Speed => duration > 0f ? distance / duration : 0f;
    }

    [DisallowMultipleComponent]
    public class PlayerDash : MonoBehaviour
    {
        [Header("Wiring (found on this object if left empty)")]
        [SerializeField] private WeaponInventory inventory;
        [SerializeField] private Health health;
        [SerializeField] private HitReaction hitReaction;

        [Header("Moves")]
        [Tooltip("Musket vacuum or empty hands.")]
        [SerializeField] private DashMove regular = new DashMove(4.5f, 0.28f);

        [SerializeField] private DashMove broomRide = new DashMove(6f, 0.34f);

        [SerializeField] private DashMove broomSweep = new DashMove(5.5f, 0.36f);

        [Header("Timing")]
        [Tooltip("Seconds from the start of each dash during which hits are ignored.")]
        [Min(0f)] [SerializeField] private float invulnerableTime = 0.2f;

        [Tooltip("Seconds after a dash ends before another can start.")]
        [Min(0f)] [SerializeField] private float cooldown = 0.3f;

        [Tooltip("Seconds a dash press is remembered during cooldown.")]
        [Min(0f)] [SerializeField] private float inputBufferTime = 0.15f;

        [Header("Enemies")]
        [Tooltip("Dashes slip through enemies instead of shoving them. Each turns solid again once the witch is clear of it.")]
        [SerializeField] private bool passThroughEnemies = true;

        private ICombatInput input;
        private ICombatMotor motor;
        private float elapsed;
        private float duration;
        private float cooldownTimer;
        private float bufferTimer;
        private Vector3 bufferedDirection;
        private Rigidbody ownBody;
        private readonly List<Collider> ownColliders = new List<Collider>();
        private readonly List<Collider> ghosted = new List<Collider>();
        private readonly Collider[] nearby = new Collider[32];

        public bool IsDashing { get; private set; }

        public DashStyle Style { get; private set; }

        public Vector3 Direction { get; private set; } = Vector3.forward;

        public float Elapsed => elapsed;

        public float Duration => duration;

        // 0 to 1 through the current dash
        public float Progress => IsDashing && duration > 0f ? Mathf.Clamp01(elapsed / duration) : 0f;

        public float CooldownRemaining => Mathf.Max(0f, cooldownTimer);

        // The broom look used next since the two alternate
        public DashStyle NextBroomStyle { get; private set; } = DashStyle.BroomRide;

        public bool CanDash => !IsDashing && cooldownTimer <= 0f
                               && (health == null || health.IsAlive)
                               && (hitReaction == null || !hitReaction.IsStaggered);

        public event Action<PlayerDash, DashStyle> Started;
        public event Action<PlayerDash, DashStyle> Ended;

        private void Awake()
        {
            if (inventory == null)
            {
                inventory = GetComponent<WeaponInventory>();
            }

            if (health == null)
            {
                health = GetComponent<Health>();
            }

            if (hitReaction == null)
            {
                hitReaction = GetComponent<HitReaction>();
            }

            ownBody = GetComponent<Rigidbody>();
        }

        private void OnEnable()
        {
            if (health != null)
            {
                health.Damaged += HandleDamaged;
            }
        }

        private void OnDisable()
        {
            if (health != null)
            {
                health.Damaged -= HandleDamaged;
            }

            Stop(false);
            SolidifyAll();
        }

        private void FixedUpdate()
        {
            if (IsDashing)
            {
                GhostNearbyEnemies();
            }

            if (ghosted.Count > 0)
            {
                SolidifyClearedEnemies();
            }
        }

        // Stops enemies just ahead from colliding with the witch so the dash slips through them
        private void GhostNearbyEnemies()
        {
            float reach = MoveFor(Style).Speed * Time.fixedDeltaTime * 2f + 0.5f;
            foreach (Collider own in ownColliders)
            {
                if (own == null || !own.enabled)
                {
                    continue;
                }

                Bounds bounds = own.bounds;
                float radius = Mathf.Max(bounds.extents.x, bounds.extents.z) + reach;
                int count = Physics.OverlapSphereNonAlloc(bounds.center, radius, nearby, ~0, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < count; i++)
                {
                    Collider other = nearby[i];
                    if (ghosted.Contains(other))
                    {
                        continue;
                    }

                    // Deep water and drops let a dash carry her over
                    if (other.GetComponent<DashGap>() != null)
                    {
                        SetGhost(other, true);
                        ghosted.Add(other);
                        continue;
                    }

                    Rigidbody otherBody = other.attachedRigidbody;
                    if (!passThroughEnemies || otherBody == null || otherBody == ownBody || otherBody.isKinematic)
                    {
                        continue;
                    }

                    if (other.GetComponentInParent<IDamageable>() == null)
                    {
                        continue;
                    }

                    SetGhost(other, true);
                    ghosted.Add(other);
                }
            }
        }

        // Enemies turn solid again once the witch no longer overlaps them so nobody gets popped apart
        private void SolidifyClearedEnemies()
        {
            for (int i = ghosted.Count - 1; i >= 0; i--)
            {
                Collider other = ghosted[i];
                if (other == null)
                {
                    ghosted.RemoveAt(i);
                    continue;
                }

                if (IsDashing)
                {
                    continue;
                }

                // A dash that ends over the gap puts her back on the nearest bank
                DashGap gap = other.GetComponent<DashGap>();
                if (gap != null && PushOutOf(other))
                {
                    gap.ReportFellShort(gameObject);
                }
                else if (Overlaps(other))
                {
                    continue;
                }

                SetGhost(other, false);
                ghosted.RemoveAt(i);
            }
        }

        private void SolidifyAll()
        {
            foreach (Collider other in ghosted)
            {
                if (other != null)
                {
                    SetGhost(other, false);
                }
            }

            ghosted.Clear();
        }

        private void SetGhost(Collider other, bool ignore)
        {
            foreach (Collider own in ownColliders)
            {
                if (own != null)
                {
                    Physics.IgnoreCollision(own, other, ignore);
                }
            }
        }

        // Moves the witch sideways to the nearest edge of a gap and returns true if she was over it
        private bool PushOutOf(Collider other)
        {
            if (!Overlaps(other))
            {
                return false;
            }

            float radius = 0f;
            foreach (Collider own in ownColliders)
            {
                if (own != null && own.enabled)
                {
                    radius = Mathf.Max(radius, Mathf.Max(own.bounds.extents.x, own.bounds.extents.z));
                }
            }

            Bounds gap = other.bounds;
            Vector3 at = ownBody != null ? ownBody.position : transform.position;
            float clear = radius + 0.05f;
            float toWest = at.x - (gap.min.x - clear);
            float toEast = (gap.max.x + clear) - at.x;
            float toSouth = at.z - (gap.min.z - clear);
            float toNorth = (gap.max.z + clear) - at.z;
            float nearest = Mathf.Min(Mathf.Min(toWest, toEast), Mathf.Min(toSouth, toNorth));
            Vector3 shift = nearest == toWest ? Vector3.left * toWest
                : nearest == toEast ? Vector3.right * toEast
                : nearest == toSouth ? Vector3.back * toSouth
                : Vector3.forward * toNorth;

            if (ownBody != null)
            {
                ownBody.position += shift;
                ownBody.linearVelocity = new Vector3(0f, ownBody.linearVelocity.y, 0f);
            }

            transform.position += shift;
            Physics.SyncTransforms();
            return true;
        }

        private bool Overlaps(Collider other)
        {
            foreach (Collider own in ownColliders)
            {
                if (own != null && own.enabled && Physics.ComputePenetration(
                        own, own.transform.position, own.transform.rotation,
                        other, other.transform.position, other.transform.rotation,
                        out _, out _))
                {
                    return true;
                }
            }

            return false;
        }

        // The witch's own solid colliders gathered at each dash in case a weapon swap changed them
        private void CollectOwnColliders()
        {
            ownColliders.Clear();
            foreach (Collider own in GetComponentsInChildren<Collider>())
            {
                if (!own.isTrigger && own.attachedRigidbody == ownBody)
                {
                    ownColliders.Add(own);
                }
            }
        }

        // True while the witch is passing through an enemy or still standing inside one after a dash
        public bool IsGhostingThrough(Collider other) => ghosted.Contains(other);

        private void Update()
        {
            ResolveSources();
            float deltaTime = Time.deltaTime;

            if (IsDashing)
            {
                elapsed += deltaTime;
                if (elapsed >= duration)
                {
                    Stop(false);
                }
            }
            else if (cooldownTimer > 0f)
            {
                cooldownTimer -= deltaTime;
            }

            if (input != null)
            {
                CombatInputFrame frame = input.ReadCombatInput();
                if (frame.DashPressed)
                {
                    bufferTimer = inputBufferTime;
                    bufferedDirection = frame.MoveDirection;
                }
            }

            if (bufferTimer > 0f)
            {
                bufferTimer -= deltaTime;
                if (TryDash(bufferedDirection))
                {
                    bufferTimer = 0f;
                }
            }
        }

        // Dashes along direction or facing when it is zero and returns false if a dash cannot start now
        public bool TryDash(Vector3 direction)
        {
            ResolveSources();
            if (!CanDash || motor == null)
            {
                return false;
            }

            direction.y = 0f;
            if (direction.sqrMagnitude < 0.01f)
            {
                direction = transform.forward;
                direction.y = 0f;
            }

            Direction = direction.sqrMagnitude > 1e-4f ? direction.normalized : Vector3.forward;
            Style = PickStyle();
            DashMove move = MoveFor(Style);

            if (inventory != null)
            {
                inventory.Current?.CancelAction();
                inventory.InputSuspended = true;
            }

            CollectOwnColliders();

            health?.GrantInvulnerability(invulnerableTime);
            motor.Dash(Direction * move.Speed, move.duration);

            elapsed = 0f;
            duration = move.duration;
            IsDashing = true;
            Started?.Invoke(this, Style);
            return true;
        }

        public DashMove MoveFor(DashStyle style)
        {
            switch (style)
            {
                case DashStyle.BroomRide:
                    return broomRide;
                case DashStyle.BroomSweep:
                    return broomSweep;
                default:
                    return regular;
            }
        }

        private DashStyle PickStyle()
        {
            if (inventory == null || !(inventory.Current is BroomWeapon))
            {
                return DashStyle.Regular;
            }

            DashStyle style = NextBroomStyle;
            NextBroomStyle = style == DashStyle.BroomRide ? DashStyle.BroomSweep : DashStyle.BroomRide;
            return style;
        }

        // A hit that gets through after the invulnerable start ends the dash so the knockback reads
        private void HandleDamaged(DamageInfo info, DamageResult result)
        {
            if (IsDashing)
            {
                Stop(true);
            }
        }

        private void Stop(bool interrupted)
        {
            if (!IsDashing)
            {
                return;
            }

            IsDashing = false;
            cooldownTimer = cooldown;

            if (interrupted)
            {
                motor?.Dash(Vector3.zero, 0f);
            }

            if (inventory != null)
            {
                inventory.InputSuspended = false;
            }

            Ended?.Invoke(this, Style);
        }

        private void ResolveSources()
        {
            if (input != null && motor != null)
            {
                return;
            }

            input ??= inventory != null && inventory.Input != null ? inventory.Input : GetComponent<ICombatInput>();
            motor ??= inventory != null && inventory.Motor != null ? inventory.Motor : GetComponent<ICombatMotor>();
        }
    }
}
