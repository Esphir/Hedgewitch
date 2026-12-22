using System.Collections.Generic;
using UnityEngine;

namespace RitualGridSystem
{
    [CreateAssetMenu(menuName = "Ritual Grid/Equipment Definition")]
    public sealed class EquipmentDefinition : ScriptableObject
    {
        public string displayName = "New Equipment";
        public EquipmentKind kind = EquipmentKind.Broom;
        public EquipmentStats baseStats = EquipmentStats.Default();
        public EquipmentScaling scaling = new EquipmentScaling();
        public List<EquipmentBonus> passiveBonuses = new List<EquipmentBonus>();

        [Header("Completed row investment reward")]
        public string completionDescription = "Completed equipment row";
        public float completionOffenceBonus;

        [Header("Optional built-in active ability")]
        public EquipmentAvailability activeAvailability = EquipmentAvailability.WhileSelected;
        public bool activeRequiresCompletedRow;
        public AbilitySettings normalAbility = new AbilitySettings { cooldown = 3f };
        public AbilitySettings completedAbility = new AbilitySettings { cooldown = 2f };
        public AbilityScaling abilityScaling = new AbilityScaling();

        public EquipmentStats GetStats(float power)
        {
            if (scaling == null)
                return baseStats;

            return scaling.Apply(baseStats, power);
        }

        public AbilitySettings GetAbilitySettings(bool complete, float power)
        {
            AbilitySettings settings = complete ? completedAbility : normalAbility;
            return abilityScaling == null ? settings : abilityScaling.Apply(settings, power);
        }
    }
}
