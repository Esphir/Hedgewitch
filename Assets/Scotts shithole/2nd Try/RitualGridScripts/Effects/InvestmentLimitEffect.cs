using UnityEngine;

namespace RitualGridSystem
{
    public enum InvestmentAxis { Offence, Rite, Both }

    [CreateAssetMenu(menuName = "Ritual Grid/Effects/Investment Limit")]
    public sealed class InvestmentLimitEffect : ItemEffect
    {
        public InvestmentAxis axis = InvestmentAxis.Both;
        public float firstBandBonus;
        public float maximumPowerBonus;

        [Tooltip("Added once per eligible source, in percentage points. Used by the later balance evaluator.")]
        public float balanceToleranceBonus;

        public EffectTargeting targeting = new EffectTargeting
        {
            area = EffectArea.WholeGrid
        };
    }
}
