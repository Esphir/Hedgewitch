using UnityEngine;

namespace RitualGridSystem
{
    public sealed class GridItem
    {
        public GridItemDefinition Definition { get; }
        public Vector2Int Origin { get; private set; }
        public int Rotation { get; private set; }
        public Vector2Int[] OccupiedCells { get; private set; }

        public GridItem(
            GridItemDefinition definition,
            Vector2Int origin,
            Vector2Int[] occupiedCells)
        {
            Definition = definition;
            SetPlacement(origin, 0, occupiedCells);
        }

        internal void SetPlacement(
            Vector2Int origin,
            int rotation,
            Vector2Int[] occupiedCells)
        {
            Origin = origin;
            Rotation = rotation;
            OccupiedCells = occupiedCells;
        }
    }

    public sealed class Tile
    {
        public bool IsSealed { get; internal set; }
        public GridItem Occupant { get; internal set; }
    }

    public sealed class RitualGrid
    {
        private readonly Tile[,] tiles;

        public int Width { get; }
        public int Height { get; }

        public RowLine[] Rows { get; }
        public ColumnLine[] Columns { get; }

        public RitualGrid(int width, int height)
        {
            Width = width;
            Height = height;

            tiles = new Tile[width, height];

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                    tiles[x, y] = new Tile();
            }

            Rows = new RowLine[height];

            for (int y = 0; y < height; y++)
                Rows[y] = new RowLine(y, this);

            Columns = new ColumnLine[width];

            for (int x = 0; x < width; x++)
                Columns[x] = new ColumnLine(x, this);
        }

        public Tile GetTile(Vector2Int position)
        {
            if (position.x < 0 || position.x >= Width ||
                position.y < 0 || position.y >= Height)
            {
                return null;
            }

            return tiles[position.x, position.y];
        }

        public bool CanFit(Vector2Int[] cells, GridItem ignoreItem = null)
        {
            if (cells == null || cells.Length == 0)
                return false;

            foreach (Vector2Int position in cells)
            {
                Tile tile = GetTile(position);

                if (tile == null || tile.IsSealed)
                    return false;

                if (tile.Occupant != null && tile.Occupant != ignoreItem)
                    return false;
            }

            return true;
        }
    }
}