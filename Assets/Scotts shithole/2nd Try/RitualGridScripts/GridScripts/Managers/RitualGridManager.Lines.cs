using TMPro;
using UnityEngine;

namespace RitualGridSystem
{
    public sealed partial class RitualGridManager
    {
        [Header("Line readouts")]
        [SerializeField] private TMP_Text rowReadout;
        [SerializeField] private TMP_Text columnReadout;

        private void RefreshLineReadouts()
        {
            if (CurrentResult == null)
                return;

            if (rowReadout != null)
                rowReadout.text = BuildRowReadout();

            if (columnReadout != null)
                columnReadout.text = BuildColumnReadout();
        }

        private string BuildRowReadout()
        {
            string text = "";

            for (int y = CurrentResult.Rows.Length - 1; y >= 0; y--)
            {
                RowResult row = CurrentResult.Rows[y];

                string status = GetLineStatus(
                    row.filledCells,
                    row.totalCells,
                    row.hasSealedCells,
                    row.isComplete);

                text += $"Row {row.index} — {status}\n";
                text += $"Base offence {row.baseOffence:0.##}\n";
                text += $"Equipment bonus {row.reward.offenceBonus:0.##}\n";
                text += $"Total offence {row.TotalOffence:0.##}\n";

                if (!string.IsNullOrEmpty(row.reward.description))
                    text += $"{row.reward.description}\n";

                text += CastReadout.Build(row.compilation);
                text += $"Items {row.itemOrder}\n\n";
            }

            return text;
        }

        private string BuildColumnReadout()
        {
            string text = "";

            for (int x = 0; x < CurrentResult.Columns.Length; x++)
            {
                ColumnResult column = CurrentResult.Columns[x];

                string status = GetLineStatus(
                    column.filledCells,
                    column.totalCells,
                    column.hasSealedCells,
                    column.isComplete);

                text += $"Column {column.index} — {status}\n";
                text += $"Base rite {column.riteContribution:0.##}\n";
                text += $"Ability bonus {column.reward.riteBonus:0.##}\n";
                text += $"Total rite {column.TotalRite:0.##}\n";

                if (!string.IsNullOrEmpty(column.reward.description))
                    text += $"{column.reward.description}\n";

                text += $"Items {column.itemOrder}\n\n";
            }

            return text;
        }

        private string GetLineStatus(
            int filledCells,
            int totalCells,
            bool hasSealedCells,
            bool isComplete)
        {
            string status = $"{filledCells}/{totalCells} filled";

            if (hasSealedCells)
                return status + " — Sealed";

            if (isComplete)
                return status + " — Complete";

            return status;
        }
    }
}