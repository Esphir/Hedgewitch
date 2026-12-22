using UnityEngine;

namespace RitualGridSystem
{
    public sealed class ColumnLine : GridLine
    {
        private MonoBehaviour boundAbility;

        public MonoBehaviour BoundAbility
        {
            get { return boundAbility; }
        }

        public ColumnLine(int index, RitualGrid grid) : base(index)
        {
            for (int y = 0; y < grid.Height; y++)
            {
                Tile tile = grid.GetTile(new Vector2Int(index, y));
                tiles.Add(tile);
            }
        }

        public bool BindAbility(MonoBehaviour ability)
        {
            if (ability == null)
            {
                boundAbility = null;
                return true;
            }

            if (!(ability is IColumnRewardProvider))
                return false;

            boundAbility = ability;
            return true;
        }

        public override float TotalContribution()
        {
            float total = 0f;

            foreach (GridItem item in GetItemsInOrder())
                total += item.Definition.contribution.columnValue;

            return total;
        }

        public ColumnReward GetCompletionReward()
        {
            if (boundAbility == null || !IsComplete())
                return new ColumnReward("", 0f);

            IColumnRewardProvider provider =
                (IColumnRewardProvider)boundAbility;

            return provider.GetCompletionReward(this);
        }

        public float RiteTotal()
        {
            ColumnReward reward = GetCompletionReward();

            return TotalContribution() + reward.riteBonus;
        }
    }
}