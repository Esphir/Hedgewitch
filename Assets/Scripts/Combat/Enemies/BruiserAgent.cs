// Heavy melee enemy that swings when close and now and then winds up a slow slam that nothing can interrupt
using System;
using UnityEngine;

namespace Hedgewitch.Combat
{
    [DisallowMultipleComponent]
    public class BruiserAgent : GroundEnemyAgent
    {
        public enum State
        {
            Wander,
            Chase,
            WindUp,
            Strike,
            Recover,

            // Long telegraphed slam that hits stagger and knockback cannot stop
            SlamWindUp,
            Slam
        }

        [Header("Attack")]
        [Tooltip("Starts the wind up when the player is this close.")]
        [Min(0.1f)] [SerializeField] private float attackRange = 1.8f;

        [Tooltip("Telegraph time before the swing lands.")]
        [Min(0f)] [SerializeField] private float windUpTime = 0.45f;

        [Min(0.02f)] [SerializeField] private float strikeTime = 0.18f;
        [Min(0f)] [SerializeField] private float lungeSpeed = 7f;

        [Tooltip("How far in front the hit sphere sits.")]
        [Min(0f)] [SerializeField] private float hitReach = 1.1f;

        [Min(0.1f)] [SerializeField] private float hitRadius = 1f;
        [Min(0f)] [SerializeField] private float damage = 12f;
        [Min(0f)] [SerializeField] private float knockback = 7f;
        [Min(0f)] [SerializeField] private float stagger = 0.2f;

        [Tooltip("Cooldown after a swing before chasing again.")]
        [Min(0f)] [SerializeField] private float recoverTime = 1.2f;

        [Header("Heavy slam")]
        [Tooltip("Starts a slam instead of a swing when the player is this close and the slam is ready.")]
        [Min(0.1f)] [SerializeField] private float slamRange = 4.5f;

        [Tooltip("Seconds between slams.")]
        [Min(0f)] [SerializeField] private float slamCooldown = 6f;

        [Tooltip("Seconds after appearing before the first slam.")]
        [Min(0f)] [SerializeField] private float firstSlamDelay = 2f;

        [Tooltip("Telegraph time before the slam lands. Long so it is easy to dodge.")]
        [Min(0.05f)] [SerializeField] private float slamWindUp = 1.2f;

        [Tooltip("Share of the wind up spent following the player before the spot locks in place.")]
        [Range(0f, 1f)] [SerializeField] private float slamAimShare = 0.5f;

        [Tooltip("How far in front of the bruiser the slam lands.")]
        [Min(0f)] [SerializeField] private float slamReach = 2.2f;

        [Min(0.1f)] [SerializeField] private float slamRadius = 2.4f;
        [Min(0f)] [SerializeField] private float slamDamage = 24f;
        [Min(0f)] [SerializeField] private float slamKnockback = 11f;
        [Min(0f)] [SerializeField] private float slamStagger = 0.35f;

        [Tooltip("Seconds stood winded after a slam, the window to punish him.")]
        [Min(0f)] [SerializeField] private float slamRecover = 1.8f;

        [SerializeField] private Color slamWarningColor = new Color(0.95f, 0.15f, 0.1f, 0.5f);

        private State state = State.Wander;
        private float stateTimer;
        private float recoverFor;
        private Vector3 strikeDirection;
        private Vector3 slamPoint;
        private float nextSlamTime;
        private bool struck;
        private HitReaction reaction;
        private Transform warning;
        private Transform warningFill;
        private Material warningMaterial;
        private Material warningFillMaterial;

        public State CurrentState => state;

        public float Damage => damage;

        public float SlamDamage => slamDamage;

        public float SlamRadius => slamRadius;

        public float SlamWindUp => slamWindUp;

        public float SlamAimTime => slamWindUp * slamAimShare;

        // Where the slam will land on the ground
        public Vector3 SlamPoint => slamPoint;

        public bool SlamReady => Time.time >= nextSlamTime;

        // Hook for the slam's ground impact sound and effects
        public event Action<BruiserAgent, Vector3> Slammed;

        protected override void Awake()
        {
            base.Awake();
            reaction = GetComponent<HitReaction>();
            nextSlamTime = Time.time + firstSlamDelay;
            recoverFor = recoverTime;
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            if (warning != null)
            {
                Destroy(warning.gameObject);
            }

            Destroy(warningMaterial);
            Destroy(warningFillMaterial);
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            ShowWarning(false);
            SetUnstoppable(false);
        }

        protected override void OnProvoked()
        {
            if (state == State.Wander)
            {
                Enter(State.Chase);
            }
        }

        private void OnEnable()
        {
            // Back from a stagger mid swing or from being switched off mid slam
            if (state == State.WindUp || state == State.Strike || state == State.SlamWindUp || state == State.Slam)
            {
                Enter(State.Recover);
            }
        }

        protected override void Tick(float deltaTime)
        {
            stateTimer += deltaTime;
            switch (state)
            {
                case State.Wander:
                    if (TickWander(deltaTime))
                    {
                        Enter(State.Chase);
                    }

                    break;
                case State.Chase:
                    TickChase(deltaTime);
                    break;
                case State.WindUp:
                    TickWindUp(deltaTime);
                    break;
                case State.Strike:
                    if (!struck)
                    {
                        struck = TryHitTarget(transform.position + strikeDirection * hitReach, hitRadius, strikeDirection, damage, knockback, stagger);
                    }

                    if (stateTimer >= strikeTime)
                    {
                        recoverFor = recoverTime;
                        Enter(State.Recover);
                    }

                    break;
                case State.Recover:
                    Brake();
                    if (stateTimer >= recoverFor)
                    {
                        Enter(State.Chase);
                    }

                    break;
                case State.SlamWindUp:
                    TickSlamWindUp(deltaTime);
                    break;
                case State.Slam:
                    Brake();
                    if (!struck)
                    {
                        struck = true;
                        Vector3 centre = slamPoint + Vector3.up * 0.9f;
                        TryHitTarget(centre, slamRadius, strikeDirection, slamDamage, slamKnockback, slamStagger);
                        Slammed?.Invoke(this, slamPoint);
                    }

                    if (stateTimer >= strikeTime)
                    {
                        recoverFor = slamRecover;
                        Enter(State.Recover);
                    }

                    break;
            }
        }

        // Follows the player for the first part then holds the spot so a late dodge gets clear
        private void TickSlamWindUp(float deltaTime)
        {
            Brake();
            if (stateTimer < SlamAimTime)
            {
                Vector3 toTarget = FlatToTarget();
                if (toTarget.sqrMagnitude > 1e-4f)
                {
                    strikeDirection = toTarget.normalized;
                }

                slamPoint = GroundUnder(transform.position + strikeDirection * slamReach);
            }

            Face(strikeDirection, deltaTime);
            float progress = stateTimer / slamWindUp;
            SetSquash(progress);
            UpdateWarning(progress, stateTimer >= SlamAimTime);
            if (stateTimer >= slamWindUp)
            {
                Enter(State.Slam);
            }
        }

        private void TickChase(float deltaTime)
        {
            if (ShouldGiveUp())
            {
                Enter(State.Wander);
                return;
            }

            float distance = TargetDistance();
            if (SlamReady && distance <= slamRange && CanSeeTarget(slamRange + 1f))
            {
                Enter(State.SlamWindUp);
                return;
            }

            if (distance <= attackRange && CanSeeTarget(attackRange + 1f))
            {
                Enter(State.WindUp);
                return;
            }

            PathTowards(target.position, runSpeed, deltaTime);
        }

        private void TickWindUp(float deltaTime)
        {
            Brake();

            Vector3 toTarget = FlatToTarget();
            if (toTarget.sqrMagnitude > 1e-4f)
            {
                strikeDirection = toTarget.normalized;
                Face(strikeDirection, deltaTime);
            }

            SetSquash(windUpTime > 0f ? stateTimer / windUpTime : 1f);
            if (stateTimer >= windUpTime)
            {
                Enter(State.Strike);
            }
        }

        private void Enter(State next)
        {
            state = next;
            stateTimer = 0f;
            repathTimer = 0f;
            SetUnstoppable(next == State.SlamWindUp || next == State.Slam);
            if (next != State.SlamWindUp)
            {
                ShowWarning(false);
            }

            switch (next)
            {
                case State.SlamWindUp:
                    Vector3 toTarget = FlatToTarget();
                    strikeDirection = toTarget.sqrMagnitude > 1e-4f ? toTarget.normalized : transform.forward;
                    slamPoint = GroundUnder(transform.position + strikeDirection * slamReach);
                    nextSlamTime = Time.time + slamWindUp + slamCooldown;
                    ShowWarning(true);
                    UpdateWarning(0f, false);
                    RaiseAttackStarted();
                    break;

                case State.Slam:
                    struck = false;
                    ResetModel();
                    RaiseAttackReleased();
                    break;

                case State.WindUp:
                    strikeDirection = transform.forward;
                    RaiseAttackStarted();
                    break;

                case State.Strike:
                    struck = false;
                    ResetModel();
                    Lunge(strikeDirection, lungeSpeed);
                    RaiseAttackReleased();
                    break;

                case State.Recover:
                    ResetModel();
                    break;

                case State.Chase:
                    recoverFor = recoverTime;
                    break;

                case State.Wander:
                    home = transform.position;
                    break;
            }
        }

        private void SetUnstoppable(bool on)
        {
            if (reaction != null)
            {
                reaction.Unstoppable = on;
            }
        }

        private Vector3 GroundUnder(Vector3 point)
        {
            Vector3 from = new Vector3(point.x, transform.position.y + 1f, point.z);
            RaycastHit[] hits = Physics.RaycastAll(from, Vector3.down, 6f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            Vector3 ground = new Vector3(point.x, transform.position.y - 1f, point.z);
            foreach (RaycastHit hit in hits)
            {
                if (hit.rigidbody != null || hit.distance >= best)
                {
                    continue;
                }

                best = hit.distance;
                ground = hit.point;
            }

            return ground;
        }

        // A faint circle the size of the slam and a solid disc that fills it as the slam comes
        private void ShowWarning(bool on)
        {
            if (on && warning == null)
            {
                warningMaterial = WarningMaterial(new Color(slamWarningColor.r, slamWarningColor.g, slamWarningColor.b, slamWarningColor.a * 0.4f));
                warningFillMaterial = WarningMaterial(slamWarningColor);
                warning = WarningDisc("Slam Warning", null, warningMaterial);
                warningFill = WarningDisc("Slam Warning Fill", warning, warningFillMaterial);
                warningFill.localPosition = Vector3.up * 0.5f;
            }

            if (warning != null)
            {
                warning.gameObject.SetActive(on);
            }
        }

        private void UpdateWarning(float progress, bool locked)
        {
            if (warning == null)
            {
                return;
            }

            warning.position = slamPoint + Vector3.up * 0.03f;
            warning.localScale = new Vector3(slamRadius * 2f, 0.01f, slamRadius * 2f);
            float fill = Mathf.Clamp01(progress);
            warningFill.localScale = new Vector3(fill, 1f, fill);

            // Brightens once the spot stops following so the moment to dodge reads
            Color color = slamWarningColor;
            color.a = locked ? Mathf.Min(1f, color.a * 1.5f) : color.a;
            warningFillMaterial.color = color;
            warningFillMaterial.SetColor("_BaseColor", color);
        }

        private Transform WarningDisc(string discName, Transform parent, Material material)
        {
            GameObject disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            disc.name = discName;
            Destroy(disc.GetComponent<Collider>());
            disc.transform.SetParent(parent, false);
            Renderer renderer = disc.GetComponent<Renderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return disc.transform;
        }

        private static Material WarningMaterial(Color color)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null)
            {
                shader = Shader.Find("Sprites/Default");
            }

            Material material = new Material(shader);
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 0f);
            material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = 3000;
            material.color = color;
            material.SetColor("_BaseColor", color);
            return material;
        }

        protected override void OnDrawGizmosSelected()
        {
            base.OnDrawGizmosSelected();
            Gizmos.color = Color.red;
            Vector3 forward = Application.isPlaying ? strikeDirection : transform.forward;
            Gizmos.DrawWireSphere(transform.position + forward * hitReach, hitRadius);
            Gizmos.color = new Color(1f, 0.4f, 0.1f);
            Gizmos.DrawWireSphere(Application.isPlaying ? slamPoint : transform.position + forward * slamReach, slamRadius);
        }
    }
}
