using System.Collections.Generic;

namespace RitualGridSystem
{
    public abstract class GridLine
    {
        protected readonly List<Tile> tiles = new List<Tile>();

        public int Index { get; }

        protected GridLine(int index)
        {
            Index = index;
        }

        public int FilledCount()
        {
            int count = 0;

            foreach (Tile tile in tiles)
            {
                if (!tile.IsSealed && tile.Occupant != null)
                    count++;
            }

            return count;
        }

        public int UsableCount()
        {
            int count = 0;

            foreach (Tile tile in tiles)
            {
                if (!tile.IsSealed)
                    count++;
            }

            return count;
        }

        public bool IsComplete()
        {
            if (tiles.Count == 0)
                return false;

            foreach (Tile tile in tiles)
            {
                if (tile.IsSealed || tile.Occupant == null)
                    return false;
            }

            return true;
        }

        public List<GridItem> GetItemsInOrder()
        {
            var items = new List<GridItem>();

            foreach (Tile tile in tiles)
            {
                if (tile.IsSealed || tile.Occupant == null)
                    continue;

                GridItem item = tile.Occupant;

                // Several tiles may contain the same piece.
                // Add that piece only on its first appearance.
                if (!items.Contains(item))
                    items.Add(item);
            }

            return items;
        }

        public abstract float TotalContribution();
    }
}