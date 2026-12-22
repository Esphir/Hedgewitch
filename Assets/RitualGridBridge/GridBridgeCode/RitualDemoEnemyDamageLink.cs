using UnityEngine;
using UnityEngine.Events;

namespace RitualGridSystem
{
    // Add on the enemy/collider's parent and connect ONE event to its health method
    public sealed class RitualDemoEnemyDamageLink : MonoBehaviour, IDamageable
    {
        public UnityEvent<float> damageAsFloat = new UnityEvent<float>();

        public void TakeDamage(float amount)
        {
            if (amount <= 0f) return;
            damageAsFloat.Invoke(amount);
        }
    }
}
