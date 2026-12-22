using UnityEngine;

namespace RitualGridSystem
{
    [CreateAssetMenu(menuName = "Ritual Grid/Effects/Investment Bonus")]
    public sealed class InvestmentBonusEffect : ItemEffect
    {
        public float offence;
        public float rite;
        public EffectTargeting targeting = new EffectTargeting
        {
            area = EffectArea.WholeGrid
        };
    }
}
