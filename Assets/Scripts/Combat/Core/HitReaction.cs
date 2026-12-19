// Knockback knock up flash and stagger when a body takes a hit, plus a wall slam when knocked into something solid
using System.Collections.Generic;
using UnityEngine;

namespace Hedgewitch.Combat
{
    // Stagger switches off the listed behaviours so AI cannot steer out of knockback
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Health))]
    public class HitReaction : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        [Tooltip("Body that is shoved. Found on this object if left empty.")]
        [SerializeField] private Rigidbody body;

        [Tooltip("0 takes knockback in full, 1 ignores it. Big enemies shrug more of it off.")]
        [Range(0f, 1f)] [SerializeField] private float knockbackResistance;

        [Tooltip("Scales how long hits stagger this body.")]
        [Min(0f)] [SerializeField] private float staggerMultiplier = 1f;

        [Tooltip("Seconds after a stagger wears off when new hits cannot stagger again, so big enemies cannot be stun locked. 0 for none.")]
        [Min(0f)] [SerializeField] private float staggerImmunity;

        [Tooltip("Behaviours switched off while staggered, typically the AI brain, so it cannot steer out of a knockback.")]
        [SerializeField] private Behaviour[] disableWhileStaggered = new Behaviour[0];

        [Header("Wall slam")]
        [Tooltip("Knocked hard into a wall, stone or deep water's edge this body takes extra damage. The witch never does.")]
        [SerializeField] private bool wallSlams = true;

        [Min(0f)] [SerializeField] private float slamDamage = 10f;

        [Tooltip("Slowest knockback in m/s that slams. Light sweeps only nudge.")]
        [Min(0f)] [SerializeField] private float slamSpeed = 3f;

        [Min(0f)] [SerializeField] private float slamStagger = 0.4f;

        [Tooltip("Seconds after a knockback in which hitting something still counts as a slam.")]
        [Min(0f)] [SerializeField] private float slamWindow = 0.6f;

        [SerializeField] private string playerTag = "Player";

        [Header("Flash")]
        [SerializeField] private Color flashColor = new Color(1f, 0.95f, 0.85f, 1f);

        [Min(0f)] [SerializeField] private float flashDuration = 0.09f;

        [Tooltip("Renderers that flash. Every renderer under this object if left empty.")]
        [SerializeField] private Renderer[] flashRenderers = new Renderer[0];

        private readonly List<Behaviour> disabledByUs = new List<Behaviour>();
        private Health health;
        private MaterialPropertyBlock flashBlock;
        private MaterialPropertyBlock clearBlock;
        private float staggerTimer;
        private float flashTimer;
        private float immuneUntil = -1f;
        private float slamUntil = -1f;

        // Hook for a slam sound or effect
        public static event System.Action<HitReaction, Vector3> WallSlammed;

        public bool IsStaggered => staggerTimer > 0f;

        // Shrugging off staggers after the last one wore off
        public bool IsStaggerImmune => Time.time < immuneUntil;

        // Hits still hurt and flash but cannot stagger or shove, used while an attack cannot be interrupted
        public bool Unstoppable { get; set; }

        public float StaggerImmunity
        {
            get => staggerImmunity;
            set => staggerImmunity = Mathf.Max(0f, value);
        }

        public float StaggerRemaining => Mathf.Max(0f, staggerTimer);

        public float KnockbackResistance
        {
            get => knockbackResistance;
            set => knockbackResistance = Mathf.Clamp01(value);
        }

        private void Awake()
        {
            health = GetComponent<Health>();
            if (body == null)
            {
                body = GetComponent<Rigidbody>();
            }

            if (flashRenderers == null || flashRenderers.Length == 0)
            {
                flashRenderers = GetComponentsInChildren<Renderer>(true);
            }

            flashBlock = new MaterialPropertyBlock();
            clearBlock = new MaterialPropertyBlock();
        }

        // True while the white hit flash owns the body's colour
        public bool IsFlashing => flashTimer > 0f;

        private void OnEnable()
        {
            health.Damaged += HandleDamaged;
        }

        private void OnDisable()
        {
            health.Damaged -= HandleDamaged;
            EndStagger();
            EndFlash();
        }

        private void Update()
        {
            if (flashTimer > 0f)
            {
                flashTimer -= Time.deltaTime;
                if (flashTimer <= 0f)
                {
                    EndFlash();
                }
            }

            if (staggerTimer > 0f)
            {
                staggerTimer -= Time.deltaTime;
                if (staggerTimer <= 0f)
                {
                    EndStagger();
                    immuneUntil = Time.time + staggerImmunity;
                }
            }
        }

        public void SetStaggerBehaviours(params Behaviour[] behaviours)
        {
            EndStagger();
            disableWhileStaggered = behaviours ?? new Behaviour[0];
        }

        // Knockback and stagger without damage
        public void ApplyImpact(in DamageInfo info)
        {
            Shove(info);
            Stagger(info.Stagger);
        }

        public void Stagger(float seconds)
        {
            seconds *= staggerMultiplier;
            if (seconds <= 0f || Unstoppable || IsStaggerImmune)
            {
                return;
            }

            staggerTimer = Mathf.Max(staggerTimer, seconds);

            for (int i = 0; i < disableWhileStaggered.Length; i++)
            {
                Behaviour behaviour = disableWhileStaggered[i];
                if (behaviour != null && behaviour.enabled)
                {
                    behaviour.enabled = false;
                    disabledByUs.Add(behaviour);
                }
            }
        }

        private void HandleDamaged(DamageInfo info, DamageResult result)
        {
            Shove(info);
            Stagger(info.Stagger);
            StartFlash();
        }

        private void Shove(in DamageInfo info)
        {
            if (body == null || body.isKinematic || Unstoppable)
            {
                return;
            }

            float take = 1f - knockbackResistance;
            if (take <= 0f)
            {
                return;
            }

            Vector3 direction = info.Direction;
            direction.y = 0f;
            if (direction.sqrMagnitude > 1e-6f)
            {
                direction.Normalize();
            }

            Vector3 velocity = body.linearVelocity;

            if (info.Knockback > 0f && direction.sqrMagnitude > 0f)
            {
                // Replace horizontal velocity so each hit moves the target the same distance
                Vector3 planar = direction * (info.Knockback * take);
                velocity.x = planar.x;
                velocity.z = planar.z;
            }

            if (info.Launch > 0f)
            {
                velocity.y = Mathf.Max(velocity.y, info.Launch * take);
            }

            body.linearVelocity = velocity;
            body.WakeUp();

            if (wallSlams && info.Knockback * take >= slamSpeed)
            {
                slamUntil = Time.time + slamWindow;
            }
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (Time.time > slamUntil || !wallSlams || CompareTag(playerTag))
            {
                return;
            }

            // Only fixed things count, floors and loose props do not
            Rigidbody other = collision.rigidbody;
            if (other != null && !other.isKinematic)
            {
                return;
            }

            ContactPoint contact = collision.GetContact(0);
            if (Mathf.Abs(contact.normal.y) > 0.5f)
            {
                return;
            }

            Vector3 into = collision.relativeVelocity;
            into.y = 0f;
            if (into.magnitude < slamSpeed * 0.6f)
            {
                return;
            }

            slamUntil = -1f;
            Vector3 away = contact.normal;
            away.y = 0f;
            health.ApplyDamage(new DamageInfo
            {
                Amount = slamDamage,
                Point = contact.point,
                Direction = away.sqrMagnitude > 1e-4f ? away.normalized : -transform.forward,
                Stagger = slamStagger,
                Source = collision.gameObject
            });
            WallSlammed?.Invoke(this, contact.point);
        }

        private void EndStagger()
        {
            staggerTimer = 0f;
            for (int i = 0; i < disabledByUs.Count; i++)
            {
                if (disabledByUs[i] != null)
                {
                    disabledByUs[i].enabled = true;
                }
            }

            disabledByUs.Clear();
        }

        private void StartFlash()
        {
            if (flashDuration <= 0f || flashRenderers == null)
            {
                return;
            }

            flashTimer = flashDuration;
            flashBlock.SetColor(BaseColorId, flashColor);
            flashBlock.SetColor(ColorId, flashColor);

            for (int i = 0; i < flashRenderers.Length; i++)
            {
                if (flashRenderers[i] != null && !(flashRenderers[i] is ParticleSystemRenderer))
                {
                    flashRenderers[i].SetPropertyBlock(flashBlock);
                }
            }
        }

        private void EndFlash()
        {
            flashTimer = 0f;
            if (flashRenderers == null)
            {
                return;
            }

            for (int i = 0; i < flashRenderers.Length; i++)
            {
                if (flashRenderers[i] != null && !(flashRenderers[i] is ParticleSystemRenderer))
                {
                    flashRenderers[i].SetPropertyBlock(clearBlock);
                }
            }
        }
    }
}
