namespace RitualGridSystem
{
    public struct RowResult
    {
        public int index;
        public int filledCells;
        public int totalCells;
        public bool hasSealedCells;
        public bool isComplete;

        public float baseOffence;
        public RowReward reward;
        public RowCompilation compilation;
        public string itemOrder;

        public float TotalOffence
        {
            get { return baseOffence + reward.offenceBonus; }
        }
    }

    public struct ColumnResult
    {
        public int index;
        public int filledCells;
        public int totalCells;
        public bool hasSealedCells;
        public bool isComplete;

        public float riteContribution;
        public ColumnReward reward;
        public string itemOrder;

        public float TotalRite
        {
            get { return riteContribution + reward.riteBonus; }
        }
    }

    public sealed class GridResult
    {
        public RowResult[] Rows { get; }
        public ColumnResult[] Columns { get; }

        public RowRewardChange[] CompletionChanges { get; internal set; } =
            System.Array.Empty<RowRewardChange>();
        public ColumnRewardChange[] ColumnCompletionChanges { get; internal set; } =
System.Array.Empty<ColumnRewardChange>();

        public GridResult(RowResult[] rows, ColumnResult[] columns)
        {
            Rows = rows;
            Columns = columns;
        }
    }
}