using UnityEngine;

namespace RitualGridSystem
{
    [CreateAssetMenu(menuName = "Ritual Grid/Investment Settings")]
    public sealed class GridInvestmentSettings : ScriptableObject
    {
        public InvestmentCurve offence = new InvestmentCurve();
        public InvestmentCurve rite = new InvestmentCurve();
        public InvestmentCurve neutral = new InvestmentCurve();

        [Header("Shared neutral benefits, per effective neutral point")]
        [Min(0f)] public float firstBandBonusPerNeutral = 0.1f;
        [Min(0f)] public float capBonusPerNeutral = 0.05f;
        [Min(0f)] public float toleranceBonusPerNeutral = 0.05f;

        [Header("Fixed equipment rows, bottom to top")]
        public EquipmentKind[] equipmentRows =
        {
            EquipmentKind.Broom, EquipmentKind.Ranged, EquipmentKind.Gloves
        };

        public EquipmentKind GetRowKind(int row)
        {
            if (equipmentRows == null || row < 0 || row >= equipmentRows.Length)
                return EquipmentKind.Any;

            return equipmentRows[row];
        }
    }
}
