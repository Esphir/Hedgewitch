using UnityEngine;

namespace RitualGridSystem
{
    public enum ModifiedStat
    {
        Damage,
        ProjectileSpeed,
        ManaCost,
        CastDelay,
        ManaRegeneration
    }

    public enum ModifierOperation
    {
        Add,
        Multiply
    }

    [CreateAssetMenu(menuName = "Ritual Grid/Effects/Stat Modifier")]
    public sealed class StatModifierEffect : ItemEffect
    {
        public ModifiedStat stat = ModifiedStat.Damage;
        public ModifierOperation operation = ModifierOperation.Multiply;
        public float amount = 2f;
        public EffectTargeting targeting = new EffectTargeting();
    }
}
