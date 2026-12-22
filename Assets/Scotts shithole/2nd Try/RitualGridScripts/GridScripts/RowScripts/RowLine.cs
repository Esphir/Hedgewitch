using UnityEngine;

namespace RitualGridSystem
{
    public sealed class RowLine : GridLine
    {
        private MonoBehaviour boundEquipment;

        public MonoBehaviour BoundEquipment
        {
            get { return boundEquipment; }
        }

        public RowLine(int index, RitualGrid grid) : base(index)
        {
            for (int x = 0; x < grid.Width; x++)
            {
                Tile tile = grid.GetTile(new Vector2Int(x, index));
                tiles.Add(tile);
            }
        }

        public bool BindEquipment(MonoBehaviour equipment)
        {
            // Passing null clears the current binding.
            if (equipment == null)
            {
                boundEquipment = null;
                return true;
            }

            if (!(equipment is IRowRewardProvider))
                return false;

            boundEquipment = equipment;
            return true;
        }

        public override float TotalContribution()
        {
            float total = 0f;

            foreach (GridItem item in GetItemsInOrder())
                total += item.Definition.contribution.rowValue;

            return total;
        }

        public RowReward GetCompletionReward()
        {
            if (boundEquipment == null || !IsComplete())
                return new RowReward("", 0f);

            IRowRewardProvider provider =
                (IRowRewardProvider)boundEquipment;

            return provider.GetCompletionReward(this);
        }

        public float OffenceTotal()
        {
            RowReward reward = GetCompletionReward();

            return TotalContribution() + reward.offenceBonus;
        }
    }
}