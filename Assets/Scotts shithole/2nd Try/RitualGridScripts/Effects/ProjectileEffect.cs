using UnityEngine;

namespace RitualGridSystem
{
    [CreateAssetMenu(menuName = "Ritual Grid/Effects/Projectile")]
    public sealed class ProjectileEffect : ItemEffect
    {
        public ProjectileDefinition projectile;
        [Min(1)] public int count = 1;
    }
}
