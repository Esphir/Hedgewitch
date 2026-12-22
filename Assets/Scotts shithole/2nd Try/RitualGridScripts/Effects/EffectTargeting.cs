using System;
using UnityEngine;

namespace RitualGridSystem
{
    public enum EffectArea
    {
        ForwardInRow,
        SourceRows,
        SourceColumns,
        OffsetRows,
        OffsetColumns,
        WholeGrid
    }

    [Serializable]
    public sealed class EffectTargeting
    {
        public EffectArea area = EffectArea.ForwardInRow;
        [Min(0)] public int forwardCells = 2;
        public int rowOffset;
        public int columnOffset;

        public bool[,] BuildMask(RitualGrid grid, GridItem source)
        {
            var mask = new bool[grid.Width, grid.Height];

            foreach (Vector2Int cell in source.OccupiedCells)
            {
                switch (area)
                {
                    case EffectArea.ForwardInRow:
                        int first = FirstColumn(source, cell.y);
                        int last = first + Mathf.Max(0, forwardCells);

                        for (int x = first; x <= Mathf.Min(last, grid.Width - 1); x++)
                            SetCell(mask, x, cell.y);
                        break;

                    case EffectArea.SourceRows:
                        FillRow(mask, cell.y);
                        break;

                    case EffectArea.SourceColumns:
                        FillColumn(mask, cell.x);
                        break;

                    case EffectArea.OffsetRows:
                        FillRow(mask, cell.y + rowOffset);
                        break;

                    case EffectArea.OffsetColumns:
                        FillColumn(mask, cell.x + columnOffset);
                        break;

                    case EffectArea.WholeGrid:
                        for (int y = 0; y < grid.Height; y++)
                            FillRow(mask, y);
                        return mask;
                }
            }

            return mask;
        }

        // Read from the first occupied square in this row.
        // For a remote row, use the source item's leftmost square overall.
        public static int FirstColumn(GridItem item, int rowIndex)
        {
            int firstInRow = int.MaxValue;
            int firstOverall = int.MaxValue;

            foreach (Vector2Int cell in item.OccupiedCells)
            {
                firstOverall = Mathf.Min(firstOverall, cell.x);

                if (cell.y == rowIndex)
                    firstInRow = Mathf.Min(firstInRow, cell.x);
            }

            if (firstInRow != int.MaxValue)
                return firstInRow;

            return firstOverall;
        }

        public static bool TouchesItem(bool[,] mask, GridItem item, int rowIndex)
        {
            foreach (Vector2Int cell in item.OccupiedCells)
            {
                if (cell.y == rowIndex && mask[cell.x, cell.y])
                    return true;
            }

            return false;
        }

        public static bool TouchesRow(bool[,] mask, int rowIndex)
        {
            for (int x = 0; x < mask.GetLength(0); x++)
            {
                if (mask[x, rowIndex])
                    return true;
            }

            return false;
        }

        public static bool TouchesColumn(bool[,] mask, int columnIndex)
        {
            for (int y = 0; y < mask.GetLength(1); y++)
                if (mask[columnIndex, y]) return true;
            return false;
        }

        private static void FillRow(bool[,] mask, int y)
        {
            for (int x = 0; x < mask.GetLength(0); x++)
                SetCell(mask, x, y);
        }

        private static void FillColumn(bool[,] mask, int x)
        {
            for (int y = 0; y < mask.GetLength(1); y++)
                SetCell(mask, x, y);
        }

        private static void SetCell(bool[,] mask, int x, int y)
        {
            if (x >= 0 && x < mask.GetLength(0) &&
                y >= 0 && y < mask.GetLength(1))
            {
                mask[x, y] = true;
            }
        }
    }
}
