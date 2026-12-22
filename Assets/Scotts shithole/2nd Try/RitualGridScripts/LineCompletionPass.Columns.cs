using System.Collections.Generic;
using UnityEngine;

namespace RitualGridSystem
{
    public sealed partial class LineCompletionPass
    {
        private Dictionary<int, ColumnRewardChange> activeColumnRewards =
            new Dictionary<int, ColumnRewardChange>();

        public ColumnRewardChange[] RunColumns(
            RitualGrid grid,
            GridResult result)
        {
            var currentRewards = new Dictionary<int, ColumnRewardChange>();
            var changes = new List<ColumnRewardChange>();

            for (int x = 0; x < grid.Width; x++)
            {
                ColumnLine column = grid.Columns[x];
                ColumnResult columnResult = result.Columns[x];
                MonoBehaviour ability = column.BoundAbility;

                if (!columnResult.isComplete || ability == null)
                    continue;

                currentRewards.Add(x, new ColumnRewardChange
                {
                    columnIndex = x,
                    ability = ability,
                    reward = columnResult.reward,
                    isActive = true
                });
            }

            foreach (ColumnRewardChange previous in activeColumnRewards.Values)
            {
                bool stillActive = currentRewards.TryGetValue(
                    previous.columnIndex,
                    out ColumnRewardChange current);

                if (stillActive && current.ability == previous.ability)
                    continue;

                ColumnRewardChange deactivation = previous;
                deactivation.isActive = false;

                changes.Add(deactivation);
            }

            foreach (ColumnRewardChange current in currentRewards.Values)
            {
                bool wasActive = activeColumnRewards.TryGetValue(
                    current.columnIndex,
                    out ColumnRewardChange previous);

                if (wasActive && previous.ability == current.ability)
                    continue;

                changes.Add(current);
            }

            activeColumnRewards = currentRewards;

            return changes.ToArray();
        }
    }
}