using UnityEngine;

namespace RitualGridSystem
{
    [CreateAssetMenu(menuName = "Ritual Grid/Column Ability Definition")]
    public sealed class ColumnAbilityDefinition : ScriptableObject
    {
        public string displayName = "New Ability";
        [Range(1, 3)] public int tier = 1;
        [Tooltip("Variants of the same ability share an ID, e.g. dash. Empty uses this asset's identity.")]
        public string abilityId;
        public AbilityScaling scaling = new AbilityScaling();

        public AbilitySettings normal = new AbilitySettings
        {
            cooldown = 3f,
            dashDistance = 4f,
            dashDuration = 0.2f
        };

        public AbilitySettings completedColumn = new AbilitySettings
        {
            cooldown = 1.5f,
            dashDistance = 7f,
            dashDuration = 0.1f,
            teleport = true,
            invulnerabilityDuration = 0.5f
        };

        public bool IsSameAbility(ColumnAbilityDefinition other)
        {
            if (other == null) return false;
            if (this == other) return true;
            return !string.IsNullOrEmpty(abilityId) &&
                   !string.IsNullOrEmpty(other.abilityId) && abilityId == other.abilityId;
        }

        public AbilitySettings GetSettings(bool columnComplete, float power)
        {
            AbilitySettings settings = GetSettings(columnComplete);
            return scaling == null ? settings : scaling.Apply(settings, power);
        }

        public AbilitySettings GetSettings(bool columnComplete)
        {
            if (columnComplete)
                return completedColumn;

            return normal;
        }
    }
}
