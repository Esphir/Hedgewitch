using System.Collections.Generic;
using UnityEngine;

namespace RitualGridSystem
{
    public sealed partial class LineCompletionPass
    {
        private Dictionary<int, RowRewardChange> activeRewards =
            new Dictionary<int, RowRewardChange>();

        public RowRewardChange[] Run(RitualGrid grid, GridResult result)
        {
            var currentRewards = new Dictionary<int, RowRewardChange>();
            var changes = new List<RowRewardChange>();

            // Find the equipment rewards that should currently be active.
            for (int y = 0; y < grid.Height; y++)
            {
                RowLine row = grid.Rows[y];
                RowResult rowResult = result.Rows[y];
                MonoBehaviour equipment = row.BoundEquipment;

                if (!rowResult.isComplete || equipment == null)
                    continue;

                currentRewards.Add(y, new RowRewardChange
                {
                    rowIndex = y,
                    equipment = equipment,
                    reward = rowResult.reward,
                    isActive = true
                });
            }

            // Deactivate rewards whose row is incomplete or equipment changed.
            foreach (RowRewardChange previous in activeRewards.Values)
            {
                bool stillActive = currentRewards.TryGetValue(
                    previous.rowIndex,
                    out RowRewardChange current);

                if (stillActive && current.equipment == previous.equipment)
                    continue;

                RowRewardChange deactivation = previous;
                deactivation.isActive = false;

                changes.Add(deactivation);
            }

            // Activate rewards that were absent from the previous calculation.
            foreach (RowRewardChange current in currentRewards.Values)
            {
                bool wasActive = activeRewards.TryGetValue(
                    current.rowIndex,
                    out RowRewardChange previous);

                if (wasActive && previous.equipment == current.equipment)
                    continue;

                changes.Add(current);
            }

            // Remember this calculation for the next comparison.
            activeRewards = currentRewards;

            return changes.ToArray();
        }
    }
}