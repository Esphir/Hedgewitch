// Pool of acid left where a Clerk's glob lands that burns the player on a short repeat then dries up
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Hedgewitch.Combat
{
    [DisallowMultipleComponent]
    public class AcidPuddle : MonoBehaviour
    {
        [Min(0.1f)] [SerializeField] private float radius = 1.4f;

        [Tooltip("Seconds before the puddle dries up.")]
        [Min(0.1f)] [SerializeField] private float lifetime = 4f;

        [Tooltip("Damage each time the acid burns.")]
        [Min(0f)] [SerializeField] private float damage = 3f;

        [Tooltip("Seconds between burns while standing in it.")]
        [Min(0.05f)] [SerializeField] private float tickInterval = 0.5f;

        [Tooltip("Only objects with this tag are burned.")]
        [SerializeField] private string targetTag = "Player";

        [Tooltip("Seconds the puddle takes to shrink away at the end.")]
        [Min(0f)] [SerializeField] private float fadeTime = 0.6f;

        private readonly Dictionary<IDamageable, float> nextBurn = new Dictionary<IDamageable, float>();
        private readonly Collider[] overlaps = new Collider[16];
        private GameObject source;
        private Vector3 fullScale;
        private float age;

        public event Action<AcidPuddle, IDamageable> Burned;

        public float Radius => radius;

        public float Damage => damage;

        public float Lifetime => lifetime;

        public void Configure(float puddleRadius, float seconds, float burnDamage, float interval, GameObject owner)
        {
            radius = Mathf.Max(0.1f, puddleRadius);
            lifetime = Mathf.Max(0.1f, seconds);
            damage = Mathf.Max(0f, burnDamage);
            tickInterval = Mathf.Max(0.05f, interval);
            source = owner;
            transform.localScale = new Vector3(radius * 2f, transform.localScale.y, radius * 2f);
            fullScale = transform.localScale;
        }

        private void Awake()
        {
            fullScale = transform.localScale;
        }

        private void Update()
        {
            age += Time.deltaTime;
            if (age >= lifetime)
            {
                Destroy(gameObject);
                return;
            }

            float left = lifetime - age;
            float shrink = fadeTime > 0f && left < fadeTime ? left / fadeTime : 1f;
            transform.localScale = new Vector3(fullScale.x * shrink, fullScale.y, fullScale.z * shrink);
            Burn(radius * shrink);
        }

        private void Burn(float reach)
        {
            Vector3 centre = transform.position;
            int count = Physics.OverlapSphereNonAlloc(centre + Vector3.up * 0.5f, reach + 1f, overlaps, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                IDamageable victim = overlaps[i].GetComponentInParent<IDamageable>();
                if (victim == null || !victim.IsAlive || string.IsNullOrEmpty(targetTag) || !victim.Transform.CompareTag(targetTag))
                {
                    continue;
                }

                // Feet must be over the pool and not far above it
                Vector3 closest = overlaps[i].ClosestPoint(centre);
                Vector3 flat = closest - centre;
                float height = flat.y;
                flat.y = 0f;
                if (flat.magnitude > reach || height > 1.2f || height < -0.6f)
                {
                    continue;
                }

                if (nextBurn.TryGetValue(victim, out float next) && Time.time < next)
                {
                    continue;
                }

                nextBurn[victim] = Time.time + tickInterval;
                DamageResult result = victim.ApplyDamage(new DamageInfo
                {
                    Amount = damage,
                    Point = closest,
                    Direction = flat.sqrMagnitude > 1e-4f ? flat.normalized : Vector3.forward,
                    Tags = DamageTags.Acid,
                    Source = source != null ? source : gameObject
                });

                if (result.Applied)
                {
                    Burned?.Invoke(this, victim);
                }
            }
        }

        // Flat green disc built without a prefab
        public static AcidPuddle Create(Vector3 point, Material material)
        {
            GameObject pool = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pool.name = "Acid Puddle";
            Destroy(pool.GetComponent<Collider>());
            pool.transform.position = point + Vector3.up * 0.02f;
            pool.transform.localScale = new Vector3(2f, 0.01f, 2f);

            Renderer renderer = pool.GetComponent<Renderer>();
            if (renderer != null && material != null)
            {
                renderer.sharedMaterial = material;
            }

            return pool.AddComponent<AcidPuddle>();
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.5f, 1f, 0.2f, 0.6f);
            Gizmos.DrawWireSphere(transform.position, radius);
        }
    }
}
