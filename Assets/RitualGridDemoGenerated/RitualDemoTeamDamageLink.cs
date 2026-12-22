using UnityEngine;
using JaredsCode = Hedgewitch.Combat;

namespace RitualGridSystem
{
    // Connect RitualDemoEnemyDamageLink's Dynamic float event to ReceiveDamage
    public sealed class RitualDemoTeamDamageLink : MonoBehaviour
    {
        [Header("Team health component")]
        public JaredsCode.Health health;

        [Header("Optional information for the team's damage listeners")]
        public JaredsCode.DamageTags tags = JaredsCode.DamageTags.Ranged;
        public GameObject damageSource;
        public UnityEngine.Object weapon;

        private void Reset()
        {
            health = GetComponentInParent<JaredsCode.Health>();
        }

        private void Awake()
        {
            if (health == null)
                health = GetComponentInParent<JaredsCode.Health>();
        }

        // This can be selected under Dynamic float in the UnityEvent
        public void ReceiveDamage(float amount)
        {
            if (amount <= 0f) return;

            if (health == null)
            {
                Debug.LogWarning("Assign Health component to this damage link.", this);
                return;
            }

            Vector3 point = health.transform.position;
            Vector3 direction = damageSource == null ? Vector3.zero :
                point - damageSource.transform.position;
            direction.y = 0f;

            var info = new JaredsCode.DamageInfo
            {
                Amount = amount, // already calculated by the ritual grid/projectile
                Point = point,
                Direction = direction.normalized,
                Knockback = 0f,
                Launch = 0f,
                Stagger = 0f,
                Tags = tags,
                Source = damageSource,
                Weapon = weapon
            };

            health.ApplyDamage(in info);
        }
    }
}
