using UnityEngine;

namespace RitualGridSystem
{
    public sealed class RitualTarget : MonoBehaviour, IDamageable
    {
        [SerializeField, Min(1f)] private float maximumHealth = 100f;

        public float CurrentHealth { get; private set; }

        private void Awake()
        {
            CurrentHealth = maximumHealth;
        }

        public void TakeDamage(float amount)
        {
            if (CurrentHealth <= 0f)
                return;

            CurrentHealth = Mathf.Max(0f, CurrentHealth - Mathf.Max(0f, amount));

            Debug.Log(
                $"{name} took {amount:0.##} damage. Health {CurrentHealth:0.##}.",
                this);

            if (CurrentHealth <= 0f)
                Destroy(gameObject);
        }
    }
}
