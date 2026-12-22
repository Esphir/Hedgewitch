using UnityEngine;

namespace RitualGridSystem
{
    public enum AbilityStat
    {
        BonusHealth, HealthRegeneration, ManaRegeneration,
        ManaCost, Cooldown, DashDistance, DashDuration, InvulnerabilityDuration,
        Damage, Radius, Duration, ProjectileSpeed
    }

    [CreateAssetMenu(menuName = "Ritual Grid/Effects/Ability Modifier")]
    public sealed class AbilityModifierEffect : ItemEffect
    {
        public AbilityStat stat;
        public ModifierOperation operation = ModifierOperation.Add;
        public float amount;
        public ColumnAbilityDefinition requiredAbility;
        [Range(0, 3)] public int requiredTier;
        public EffectTargeting targeting = new EffectTargeting
        {
            area = EffectArea.SourceColumns
        };
    }
}
