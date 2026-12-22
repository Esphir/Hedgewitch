using UnityEngine;

namespace RitualGridSystem
{
    [CreateAssetMenu(menuName = "Ritual Grid/Projectile Definition")]
    public sealed class ProjectileDefinition : ScriptableObject
    {
        public string displayName = "Projectile";
        public GameObject prefab;
        [Min(0f)] public float damage = 10f;
        [Min(0f)] public float speed = 8f;
        [Min(0f)] public float manaCost = 2f;
        [Min(0f)] public float castDelay = 0.25f;
    }
}
