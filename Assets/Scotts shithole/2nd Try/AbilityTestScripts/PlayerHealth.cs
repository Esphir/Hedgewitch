using UnityEngine;

namespace RitualGridSystem
{
    public sealed class PlayerHealth : MonoBehaviour, IDamageable
    {
        [SerializeField, Min(1f)] private float baseMaximumHealth = 100f;
        [SerializeField, Min(0f)] private float baseRegeneration;

        private float invulnerableUntil;

        public float Current { get; private set; }
        public float Maximum { get; private set; }
        public float Regeneration { get; private set; }
        public bool IsAlive { get { return Current > 0f; } }
        public bool IsInvulnerable { get { return Time.time < invulnerableUntil; } }

        private void Awake()
        {
            Maximum = baseMaximumHealth;
            Current = Maximum;
            Regeneration = baseRegeneration;
        }

        private void Update()
        {
            if (IsAlive)
                Current = Mathf.Min(Maximum, Current + Regeneration * Time.deltaTime);
        }

        public void SetPassiveBonuses(float bonusHealth, float bonusRegeneration, float maximumHealthPercent = 0f)
        {
            Maximum = Mathf.Max(1f, (baseMaximumHealth + bonusHealth) *
                (1f + maximumHealthPercent / 100f));
            Regeneration = baseRegeneration + Mathf.Max(0f, bonusRegeneration);
            Current = Mathf.Min(Current, Maximum);
        }

        public void GrantInvulnerability(float duration)
        {
            invulnerableUntil = Mathf.Max(
                invulnerableUntil, Time.time + Mathf.Max(0f, duration));
        }

        public void TakeDamage(float amount)
        {
            if (!IsAlive || IsInvulnerable)
                return;

            Current = Mathf.Max(0f, Current - Mathf.Max(0f, amount));
        }

        public void TakeTestDamage()
        {
            TakeDamage(25f);
        }
    }
}
