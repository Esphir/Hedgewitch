using UnityEngine;

namespace RitualGridSystem
{
    [RequireComponent(typeof(Rigidbody), typeof(SphereCollider))]
    public sealed class RitualProjectile : MonoBehaviour
    {
        [SerializeField, Min(0.1f)] private float lifetime = 4f;

        private Rigidbody body;
        private SphereCollider hitbox;
        private float damage;
        private CompiledProjectile settings;
        private Vector3 origin;
        private bool hasHit;
        private bool initialised;

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            hitbox = GetComponent<SphereCollider>();

            body.isKinematic = false;
            body.useGravity = false;
            body.linearDamping = 0f;
            body.constraints = RigidbodyConstraints.FreezeRotation;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

            hitbox.isTrigger = false;
        }

        public void Initialise(CompiledProjectile projectile, Transform owner)
        {
            damage = Mathf.Max(0f, projectile.damage);
            settings = projectile;
            origin = transform.position;

            if (owner != null)
            {
                foreach (Collider ownerCollider in owner.GetComponentsInChildren<Collider>())
                    Physics.IgnoreCollision(hitbox, ownerCollider);
            }

            initialised = true;

            float speed = Mathf.Max(0f, projectile.speed);
            body.maxLinearVelocity = Mathf.Max(body.maxLinearVelocity, speed);
            body.linearVelocity = transform.forward * speed;

            Destroy(gameObject, lifetime);
        }

        private float CalculateHitDamage()
        {
            float result = damage;
            if (settings.useDamageFalloff)
            {
                float distance = Vector3.Distance(origin, transform.position);
                float progress = Mathf.InverseLerp(settings.falloffStart, settings.falloffEnd, distance);
                result *= Mathf.Lerp(1f, settings.minimumDamageFraction, progress);
            }
            if (settings.criticalChance >= 100f || Random.value * 100f < settings.criticalChance)
                result *= Mathf.Max(1f, settings.criticalMultiplier);
            return result;
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (!initialised || hasHit)
                return;

            // The Projectile layer also disables physical projectile contacts.
            if (collision.collider.GetComponentInParent<RitualProjectile>() != null)
                return;

            hasHit = true;

            IDamageable target = collision.collider.GetComponentInParent<IDamageable>();

            if (target != null)
                target.TakeDamage(CalculateHitDamage());

            Destroy(gameObject);
        }
    }
}
