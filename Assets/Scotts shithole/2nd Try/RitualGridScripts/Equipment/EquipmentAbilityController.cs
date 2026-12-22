using System.Collections.Generic;
using UnityEngine;

namespace RitualGridSystem
{
    public sealed class EquipmentAbilityController : MonoBehaviour
    {
        [SerializeField] private RitualGridManager manager;
        [SerializeField] private ManaPool manaPool;
        [SerializeField] private PlayerHealth playerHealth;

        private readonly Dictionary<RitualEquipment, float> nextUseTimes =
            new Dictionary<RitualEquipment, float>();
        public string Message { get; private set; } = "Ready";

        public void UseRow(int row)
        {
            if (manager == null || manager.CurrentInvestment == null ||
                row < 0 || row >= manager.CurrentInvestment.rows.Length) return;
            UseEquipment(manager.CurrentInvestment.rows[row].equipment);
        }

        public void UseEquipment(RitualEquipment equipment)
        {
            if (!isActiveAndEnabled || manager == null || manager.CurrentInvestment == null ||
                !manager.ColumnAbilitiesLocked || equipment == null || !equipment.HasActiveUse)
                return;
            if (playerHealth != null && !playerHealth.IsAlive) return;

            EquipmentAbilityState state = null;
            foreach (EquipmentAbilityState candidate in manager.CurrentInvestment.equipmentAbilities)
                if (candidate.equipment == equipment) state = candidate;

            if (state == null || !state.available)
            {
                Message = "This equipment ability is not currently available.";
                return;
            }
            if (nextUseTimes.TryGetValue(equipment, out float nextUse) && Time.time < nextUse)
            {
                Message = "Equipment ability is cooling down.";
                return;
            }

            AbilitySettings settings = state.settings;
            if (settings.manaCost > 0f && (manaPool == null || !manaPool.TrySpend(settings.manaCost)))
            {
                Message = "Not enough mana.";
                return;
            }
            if (!equipment.TryUse(settings))
            {
                if (settings.manaCost > 0f && manaPool != null) manaPool.Refund(settings.manaCost);
                Message = "The action could not start.";
                return;
            }

            nextUseTimes[equipment] = Time.time + Mathf.Max(0f, settings.cooldown);
            Message = "Used " + equipment.Definition.displayName + ".";
        }
    }
}
