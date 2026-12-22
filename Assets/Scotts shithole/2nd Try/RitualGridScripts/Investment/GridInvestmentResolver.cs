using System.Collections.Generic;
using UnityEngine;

namespace RitualGridSystem
{
    public sealed partial class GridInvestmentResolver
    {
        public GridInvestmentResult Resolve(RitualGrid grid,
            GridInvestmentSettings settings, EquipmentKind selected,
            IList<RitualEquipment> carriedEquipment)
        {
            var result = new GridInvestmentResult
            {
                rows = new RowInvestment[grid.Height],
                columns = new ColumnInvestment[grid.Width]
            };
            var rowKinds = new EquipmentKind[grid.Height];
            var abilities = new ColumnAbilityDefinition[grid.Width];

            for (int y = 0; y < grid.Height; y++)
            {
                rowKinds[y] = settings.GetRowKind(y);
                RitualEquipment equipment = grid.Rows[y].BoundEquipment as RitualEquipment;

                if (equipment != null && equipment.Definition != null &&
                    equipment.Definition.kind != rowKinds[y])
                    equipment = null;

                result.rows[y] = new RowInvestment { kind = rowKinds[y], equipment = equipment };
            }

            for (int x = 0; x < grid.Width; x++)
            {
                ColumnAbility ability = grid.Columns[x].BoundAbility as ColumnAbility;
                abilities[x] = ability == null ? null : ability.Definition;
                result.columns[x] = new ColumnInvestment { definition = abilities[x] };
            }

            float neutralRaw = 0f;

            // Distinct placed instances, in the compiler's usual stable order.
            for (int y = 0; y < grid.Height; y++)
            {
                foreach (GridItem item in grid.Rows[y].GetItemsInOrder())
                {
                    bool alreadyAdded = false;
                    foreach (ItemStatus existing in result.items)
                        if (existing.item == item)
                            alreadyAdded = true;

                    if (alreadyAdded)
                        continue;

                    ItemRequirement requirement = item.Definition.requirement;
                    bool eligible = requirement == null ||
                        requirement.IsMet(item.OccupiedCells, rowKinds, abilities);
                    result.items.Add(new ItemStatus { item = item, eligible = eligible });

                    if (!eligible)
                        continue;

                    neutralRaw += Mathf.Max(0f, item.Definition.neutralInvestment);

                    // A large item contributes once to each touched line.
                    var touchedRows = new bool[grid.Height];
                    var touchedColumns = new bool[grid.Width];
                    foreach (Vector2Int cell in item.OccupiedCells)
                    {
                        touchedRows[cell.y] = true;
                        touchedColumns[cell.x] = true;
                    }

                    for (int row = 0; row < grid.Height; row++)
                        if (touchedRows[row])
                            result.rows[row].baseInvestment += item.Definition.contribution.rowValue;

                    for (int column = 0; column < grid.Width; column++)
                        if (touchedColumns[column])
                            result.columns[column].baseInvestment += item.Definition.contribution.columnValue;
                }
            }

            result.neutral = InvestmentCalculator.Calculate(neutralRaw, settings.neutral);
            float thresholdBonus = result.neutral.power * settings.firstBandBonusPerNeutral;
            float capBonus = result.neutral.power * settings.capBonusPerNeutral;
            result.balanceToleranceBonus = result.neutral.power * settings.toleranceBonusPerNeutral;

            var rowThresholds = new float[grid.Height];
            var rowCaps = new float[grid.Height];
            var columnThresholds = new float[grid.Width];
            var columnCaps = new float[grid.Width];
            ApplyInvestmentEffects(grid, result, rowThresholds, rowCaps, columnThresholds, columnCaps);

            for (int y = 0; y < grid.Height; y++)
            {
                RowInvestment row = result.rows[y];
                float raw = row.baseInvestment;

                if (row.equipment != null && row.equipment.Definition != null)
                {
                    if (grid.Rows[y].IsComplete())
                        raw += row.equipment.Definition.completionOffenceBonus;
                }

                row.investment = InvestmentCalculator.Calculate(raw, settings.offence,
                    thresholdBonus + rowThresholds[y], capBonus + rowCaps[y]);

                if (row.equipment != null && row.equipment.Definition != null)
                    row.stats = row.equipment.Definition.GetStats(row.investment.power);
            }

            for (int x = 0; x < grid.Width; x++)
            {
                ColumnInvestment column = result.columns[x];
                ColumnAbility ability = grid.Columns[x].BoundAbility as ColumnAbility;
                bool complete = grid.Columns[x].IsComplete();
                float raw = column.baseInvestment;

                if (complete && ability != null)
                    raw += ability.RiteInvestmentBonus;

                column.investment = InvestmentCalculator.Calculate(raw, settings.rite,
                    thresholdBonus + columnThresholds[x], capBonus + columnCaps[x]);

                if (column.definition != null)
                {
                    column.settings = column.definition.GetSettings(complete, column.investment.power);
                    column.settings = ApplyAbilityEffects(grid, result, x, column.settings);
                }
            }

            ApplyEquipment(grid, result, selected, carriedEquipment);
            result.balanceToleranceBonus = Mathf.Max(0f, result.balanceToleranceBonus);
            return result;
        }
    }
}
