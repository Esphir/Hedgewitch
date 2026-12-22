using Hedgewitch.Combat;
using UnityEngine;
using UnityEngine.Events;

namespace RitualGridSystem
{
    // Only needed if the team's enemy health does not already implement IDamageable.
    // Add on the enemy/collider's parent and connect ONE event to its health method.
    public sealed class RitualDemoEnemyDamageLink : MonoBehaviour, IDamageable
    {
        [Tooltip("Connect a health method taking float damage. Use this OR the int event.")]
        public UnityEvent<float> damageAsFloat = new UnityEvent<float>();
        [Tooltip("Alternative for a health method taking int damage. Do not wire both to the same health.")]
        public UnityEvent<int> damageAsInt = new UnityEvent<int>();

        public UnityEvent<DamageResult> damageToTake = new UnityEvent<DamageResult>();

        public void TakeDamage(float amount)
        {
            if (amount <= 0f) return;
            damageAsFloat.Invoke(amount);
            damageAsInt.Invoke(Mathf.CeilToInt(amount));
        }
    }
}
