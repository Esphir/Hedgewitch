using UnityEngine;

namespace RitualGridSystem
{
    public sealed class ManaPool : MonoBehaviour
    {
        [SerializeField, Min(0f)] private float maximumMana = 20f;
        [SerializeField, Min(0f)] private float startingMana = 20f;

        private float weaponRegeneration;
        private float passiveRegeneration;

        public float Current { get; private set; }
        public float Maximum { get { return maximumMana; } }
        public float Regeneration
        {
            get { return weaponRegeneration + passiveRegeneration; }
        }

        private void Awake()
        {
            Current = Mathf.Clamp(startingMana, 0f, maximumMana);
        }

        private void Update()
        {
            Current = Mathf.Clamp(
                Current + Regeneration * Time.deltaTime, 0f, maximumMana);
        }

        public void SetRegeneration(float amount)
        {
            weaponRegeneration = Mathf.Max(0f, amount);
        }

        public void SetPassiveRegeneration(float amount)
        {
            passiveRegeneration = Mathf.Max(0f, amount);
        }

        public void Refund(float amount)
        {
            if (amount < 0f || float.IsNaN(amount) || float.IsInfinity(amount)) return;
            Current = Mathf.Min(maximumMana, Current + amount);
        }

        public bool TrySpend(float amount)
        {
            if (amount < 0f || float.IsNaN(amount) ||
                float.IsInfinity(amount) || Current < amount)
            {
                return false;
            }

            Current -= amount;
            return true;
        }
    }
}
