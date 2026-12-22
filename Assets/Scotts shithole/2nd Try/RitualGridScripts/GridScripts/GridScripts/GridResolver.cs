using System.Collections.Generic;

namespace RitualGridSystem
{
    public sealed class GridResolver
    {
        private readonly LineCompletionPass completionPass =
            new LineCompletionPass();

        private readonly RowCastCompiler castCompiler = new RowCastCompiler();

        public GridResult Resolve(RitualGrid grid, float baseManaRegeneration = 1f,
            GridInvestmentResult investment = null)
        {
            RowCompilation[] compilations =
                castCompiler.Compile(grid, baseManaRegeneration, investment);

            var rows = new RowResult[grid.Height];
            var columns = new ColumnResult[grid.Width];

            for (int y = 0; y < grid.Height; y++)
            {
                RowLine row = grid.Rows[y];

                rows[y] = new RowResult
                {
                    index = row.Index,
                    filledCells = row.FilledCount(),
                    totalCells = grid.Width,
                    hasSealedCells = row.UsableCount() < grid.Width,
                    isComplete = row.IsComplete(),
                    baseOffence = investment == null ? row.TotalContribution() : investment.rows[y].baseInvestment,
                    reward = row.GetCompletionReward(),
                    itemOrder = GetItemOrder(row),
                    compilation = compilations[y]
                };
            }

            for (int x = 0; x < grid.Width; x++)
            {
                ColumnLine column = grid.Columns[x];

                columns[x] = new ColumnResult
                {
                    index = column.Index,
                    filledCells = column.FilledCount(),
                    totalCells = grid.Height,
                    hasSealedCells = column.UsableCount() < grid.Height,
                    isComplete = column.IsComplete(),
                    riteContribution = investment == null ? column.TotalContribution() : investment.columns[x].baseInvestment,
                    reward = column.GetCompletionReward(),
                    itemOrder = GetItemOrder(column)
                };
            }

            var result = new GridResult(rows, columns);
            result.CompletionChanges = completionPass.Run(grid, result);
            result.ColumnCompletionChanges = completionPass.RunColumns(grid, result);

            return result;
        }

        private string GetItemOrder(GridLine line)
        {
            List<GridItem> items = line.GetItemsInOrder();

            if (items.Count == 0)
                return "Empty";

            string names = "";

            for (int i = 0; i < items.Count; i++)
            {
                if (i > 0)
                    names += " → ";

                names += items[i].Definition.displayName;
            }

            return names;
        }
    }
}
