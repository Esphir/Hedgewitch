using System;
using UnityEngine;

namespace RitualGridSystem
{
    [Serializable]
    public sealed class EquipmentBonus
    {
        public string description;
        public EquipmentAvailability availability = EquipmentAvailability.WhileInLoadout;
        public bool requiresCompletedRow;

        [Tooltip("Strength multiplier = 1 + own row power * this value / 100.")]
        public float strengthPercentPerOffence;

        [Header("Player bonuses")]
        public float bonusHealth;
        public float maximumHealthPercent;
        public float healthRegeneration;
        public float manaRegeneration;

        [Header("Weapon support; Any means both weapons")]
        public EquipmentKind targetEquipment = EquipmentKind.Any;
        public float damagePercent;
        public float projectileSpeedPercent;
        public float attackSpeedPercent;
        public float criticalChance;

        public bool IsAvailable(bool inLoadout, bool selected, bool rowComplete)
        {
            if (requiresCompletedRow && !rowComplete)
                return false;

            if (availability == EquipmentAvailability.WhileSelected)
                return inLoadout && selected;

            if (availability == EquipmentAvailability.WhileInLoadout)
                return inLoadout;

            // The caller only evaluates equipment registered as owned.
            return true;
        }
    }
}
