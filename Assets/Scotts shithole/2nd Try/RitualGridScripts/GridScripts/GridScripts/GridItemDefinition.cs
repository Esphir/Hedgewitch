using System.Collections.Generic;
using UnityEngine;

namespace RitualGridSystem
{
    [CreateAssetMenu(menuName = "Ritual Grid/Item Definition")]
    public sealed class GridItemDefinition : ScriptableObject
    {
        public string displayName = "New Item";
        public Color colour = Color.white;
        public Sprite icon;
        public Vector2Int[] shape = { Vector2Int.zero };
        public AxisContribution contribution;
        [Min(0f)] public float neutralInvestment;
        public ItemRequirement requirement = new ItemRequirement();
        public List<ItemEffect> effects = new List<ItemEffect>();
    }
}
