using TMPro;
using UnityEngine;

namespace RitualGridSystem
{
    public sealed class InvestmentReadout : MonoBehaviour
    {
        [SerializeField] private RitualGridManager manager;
        [SerializeField] private TMP_Text readout;

        private void Update()
        {
            if (readout == null) return;
            if (manager == null || manager.CurrentInvestment == null)
            {
                readout.text = "Assign Investment Settings to the grid manager.";
                return;
            }

            GridInvestmentResult result = manager.CurrentInvestment;
            string text = "Selected weapon: " + manager.SelectedWeapon + "\n";
            text += Describe("Shared neutral", result.neutral);
            text += $"Extra balance tolerance: {result.balanceToleranceBonus:0.##} percentage points\n";

            for (int y = 0; y < result.rows.Length; y++)
            {
                RowInvestment row = result.rows[y];
                text += Describe($"Row {y} ({row.kind})", row.investment);
                text += $"Damage +{row.stats.damagePercent:0.##}%, " +
                        $"attack speed +{row.stats.attackSpeedPercent:0.##}%, " +
                        $"crit {Mathf.Clamp(row.stats.criticalChance, 0f, 100f):0.##}%\n";
            }

            for (int x = 0; x < result.columns.Length; x++)
            {
                ColumnInvestment column = result.columns[x];
                text += Describe("Column " + x, column.investment);
                if (column.definition != null)
                    text += $"{column.definition.displayName}: distance {column.settings.dashDistance:0.##}, " +
                            $"cooldown {column.settings.cooldown:0.##}s, mana {column.settings.manaCost:0.##}\n";
            }

            text += $"Equipment health bonus: {result.bonusHealth:0.##} + " +
                    $"{result.maximumHealthPercent:0.##}%\n";
            foreach (ItemStatus status in result.items)
                text += status.item.Definition.displayName + ": " +
                        (status.eligible ? "eligible" : "INACTIVE - required row/column not touched") + "\n";

            readout.text = text;
        }

        private string Describe(string name, InvestmentValue value)
        {
            return $"{name}: investment {value.raw:0.##} -> power {value.power:0.##} " +
                   $"(before cap {value.beforeCap:0.##}, cap {value.maximumPower:0.##}, " +
                   $"first band +{value.firstBandBonus:0.##})\n";
        }
    }
}
