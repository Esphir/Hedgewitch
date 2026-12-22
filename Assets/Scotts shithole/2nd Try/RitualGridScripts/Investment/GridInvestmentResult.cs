using System.Collections.Generic;

namespace RitualGridSystem
{
    public sealed class RowInvestment
    {
        public EquipmentKind kind;
        public RitualEquipment equipment;
        public float baseInvestment;
        public InvestmentValue investment;
        public EquipmentStats stats = EquipmentStats.Default();
    }

    public sealed class ColumnInvestment
    {
        public ColumnAbilityDefinition definition;
        public float baseInvestment;
        public InvestmentValue investment;
        public AbilitySettings settings;
    }

    public sealed class ItemStatus
    {
        public GridItem item;
        public bool eligible;
    }

    public sealed class EquipmentAbilityState
    {
        public RitualEquipment equipment;
        public int rowIndex;
        public bool available;
        public AbilitySettings settings;
    }

    public sealed class GridInvestmentResult
    {
        public RowInvestment[] rows;
        public ColumnInvestment[] columns;
        public readonly List<ItemStatus> items = new List<ItemStatus>();
        public readonly List<EquipmentAbilityState> equipmentAbilities =
            new List<EquipmentAbilityState>();
        public InvestmentValue neutral;
        public float balanceToleranceBonus;
        public float bonusHealth;
        public float maximumHealthPercent;
        public float healthRegeneration;
        public float manaRegeneration;

        public bool IsEligible(GridItem item)
        {
            foreach (ItemStatus status in items)
                if (status.item == item)
                    return status.eligible;

            return false;
        }

        public bool CanAffectRow(GridItem source, ItemEffect effect, int row)
        {
            if (!IsEligible(source))
                return false;

            return effect.requiredEquipment == EquipmentKind.Any ||
                   effect.requiredEquipment == rows[row].kind;
        }

        public bool CanCastInRow(GridItem source, ItemEffect effect, int row)
        {
            if (rows[row].kind == EquipmentKind.Gloves ||
                !CanAffectRow(source, effect, row))
                return false;

            ItemRequirement requirement = source.Definition.requirement;

            // Contact enables the source; an equipment-specific spell still
            // only fires from its associated equipment's row.
            return requirement == null || requirement.CanCastInEquipment(rows[row].kind);
        }
    }
}
