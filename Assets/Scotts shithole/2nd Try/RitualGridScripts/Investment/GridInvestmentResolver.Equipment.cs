using System.Collections.Generic;
using UnityEngine;

namespace RitualGridSystem
{
    public sealed partial class GridInvestmentResolver
    {
        private void ApplyEquipment(RitualGrid grid, GridInvestmentResult result,
            EquipmentKind selected, IList<RitualEquipment> carriedEquipment)
        {
            var owned = new List<RitualEquipment>();
            foreach (RowInvestment row in result.rows)
                if (row.equipment != null && !owned.Contains(row.equipment))
                    owned.Add(row.equipment);

            if (carriedEquipment != null)
                foreach (RitualEquipment equipment in carriedEquipment)
                    if (equipment != null && !owned.Contains(equipment)) owned.Add(equipment);

            foreach (RitualEquipment equipment in owned)
            {
                EquipmentDefinition definition = equipment.Definition;
                if (definition == null) continue;

                int rowIndex = FindRow(result, definition.kind);
                if (rowIndex < 0) continue;
                RowInvestment sourceRow = result.rows[rowIndex];
                bool inLoadout = sourceRow.equipment == equipment;
                bool isSelected = inLoadout && definition.kind == selected;
                bool complete = grid.Rows[rowIndex].IsComplete();
                float power = sourceRow.investment.power;

                var activeRule = new EquipmentBonus
                {
                    availability = definition.activeAvailability,
                    requiresCompletedRow = definition.activeRequiresCompletedRow
                };
                result.equipmentAbilities.Add(new EquipmentAbilityState
                {
                    equipment = equipment,
                    rowIndex = rowIndex,
                    available = activeRule.IsAvailable(inLoadout, isSelected, complete),
                    settings = definition.GetAbilitySettings(complete, power)
                });

                if (definition.passiveBonuses == null) continue;
                foreach (EquipmentBonus bonus in definition.passiveBonuses)
                {
                    if (bonus == null || !bonus.IsAvailable(inLoadout, isSelected, complete)) continue;
                    float strength = Mathf.Max(0f, 1f + power * bonus.strengthPercentPerOffence / 100f);
                    result.bonusHealth += bonus.bonusHealth * strength;
                    result.maximumHealthPercent += bonus.maximumHealthPercent * strength;
                    result.healthRegeneration += bonus.healthRegeneration * strength;
                    result.manaRegeneration += bonus.manaRegeneration * strength;

                    foreach (RowInvestment target in result.rows)
                    {
                        if (target.kind == EquipmentKind.Gloves) continue;
                        if (bonus.targetEquipment != EquipmentKind.Any && bonus.targetEquipment != target.kind) continue;
                        target.stats.damagePercent += bonus.damagePercent * strength;
                        target.stats.projectileSpeedPercent += bonus.projectileSpeedPercent * strength;
                        target.stats.attackSpeedPercent += bonus.attackSpeedPercent * strength;
                        target.stats.criticalChance += bonus.criticalChance * strength;
                    }
                }
            }
        }

        private int FindRow(GridInvestmentResult result, EquipmentKind kind)
        {
            for (int i = 0; i < result.rows.Length; i++)
                if (result.rows[i].kind == kind) return i;
            return -1;
        }
    }
}
