using System;
using UnityEngine;

namespace RitualGridSystem
{
    [Serializable]
    public sealed class RitualDemoItemEntry
    {
        public GridItemDefinition item;
        [TextArea] public string description;
    }

    // The setup menu creates and fills this asset for you.
    [CreateAssetMenu(menuName = "Ritual Grid/Demo Settings")]
    public sealed class RitualDemoSettings : ScriptableObject
    {
        public RitualDemoItemEntry[] palette = new RitualDemoItemEntry[0];
        public GridItemDefinition bootsItem;
        public float movementBonusPerBoots = 0.2f;
        public float maximumMovementMultiplier = 2.5f;
        public GridInvestmentSettings investmentSettings;
        public Material floorMaterial;
        public Material wallMaterial;
        public Material playerMaterial;
        public Material targetMaterial;
        public string gridScenePath = "RitualDemo_Grid";
        public string combatScenePath = "RitualDemo_Combat";
    }
}
