using UnityEngine;

namespace RitualGridSystem
{
    [CreateAssetMenu(menuName = "Ritual Grid/Effects/Multicast")]
    public sealed class MulticastEffect : ItemEffect
    {
        [Min(1)] public int drawCount = 2;

        public EffectTargeting targeting = new EffectTargeting
        {
            area = EffectArea.SourceRows
        };
    }
}
