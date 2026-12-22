using UnityEngine;

namespace RitualGridSystem
{
    public sealed partial class RitualGridManager
    {
        [Header("Compilation")]
        [SerializeField, Min(0f)] private float baseManaRegeneration = 1f;

        private readonly GridResolver resolver = new GridResolver();

        public GridResult CurrentResult { get; private set; }

        private void OnLayoutChanged()
        {
            RebuildInvestment();
            CurrentResult = resolver.Resolve(grid, baseManaRegeneration, CurrentInvestment);
            RefreshBoard();

            foreach (RowRewardChange change in CurrentResult.CompletionChanges)
            {
                string state = "activated";

                if (!change.isActive)
                    state = "deactivated";

                Debug.Log($"Row {change.rowIndex} equipment reward {state}.", this);
            }

            foreach (ColumnRewardChange change in CurrentResult.ColumnCompletionChanges)
            {
                string state = "activated";

                if (!change.isActive)
                    state = "deactivated";

                Debug.Log($"Column {change.columnIndex} ability reward {state}.", this);
            }
        }
    }
}
