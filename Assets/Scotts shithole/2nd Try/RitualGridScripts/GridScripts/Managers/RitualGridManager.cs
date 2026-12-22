using TMPro;
using UnityEngine;
using UnityEngine.UI;

// To who it concerns this script and namespace is an affront to gods creations and should not exist and work yet it does.
// Do not attempt to fix this script, do not look at it, in fact don't even acknowledge it's existence.
// If you do however, and run into a bug, which you will at some point, don't try to fix it leave it and move on with your life.

// Times opening this script trying to debug the fucking null reference : 53 times
// Hours wasted : idk probably around 120 ish atp

namespace RitualGridSystem
{
    public sealed partial class RitualGridManager : MonoBehaviour
    {
        private enum ClickMode
        {
            Select,
            Place,
            Move
        }

        [Header("Board settings")]
        [SerializeField, Min(1)] private int width = 5;
        [SerializeField, Min(1)] private int height = 5;
        [SerializeField] private Vector2Int[] sealedCells = System.Array.Empty<Vector2Int>();

        [Header("Scene references")]
        [SerializeField] private GridLayoutGroup boardPanel;
        [SerializeField] private GridCellView cellPrefab;
        [SerializeField] private TMP_Text message;

        private RitualGrid grid;
        private GridCellView[,] cellViews;
        private GridItemDefinition chosenItem;
        private GridItem selectedItem;
        private ClickMode clickMode;

        [SerializeField] private PlacedGridItemView placedView;

        private void Start()
        {
            grid = new RitualGrid(Mathf.Max(1, width), Mathf.Max(1, height));

            InitialiseRowEquipment();
            InitialiseColumnAbilities();
            cellViews = new GridCellView[grid.Width, grid.Height];

            foreach (Vector2Int position in sealedCells)
            {
                Tile tile = grid.GetTile(position);

                if (tile != null)
                {
                    tile.IsSealed = true;
                }
                else
                {
                    Debug.LogWarning($"Sealed cell {position} is outside the grid.", this);
                }
            }

            boardPanel.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            boardPanel.constraintCount = grid.Width;

            // Lays out the buttons from the top of the panel.
            for (int y = grid.Height - 1; y >= 0; y--)
            {
                for (int x = 0; x < grid.Width; x++)
                {
                    var position = new Vector2Int(x, y);
                    GridCellView view = Instantiate(cellPrefab, boardPanel.transform);

                    view.SetUp(this, position);
                    cellViews[x, y] = view;
                }
            }

            OnLayoutChanged();
            message.text = "Choose an item to place.";
        }

        public void ChooseItem(GridItemDefinition definition)
        {
            if (IsDragging)
                return;
            if (definition == null || definition.shape == null || definition.shape.Length == 0)
            {
                message.text = "Assign an item with at least one shape cell.";
                return;
            }

            chosenItem = definition;
            selectedItem = null;
            clickMode = ClickMode.Place;
            message.text = $"Choose a cell for {definition.displayName}.";
        }

        public void ClickCell(Vector2Int position)
        {
            if (IsDragging || Time.frameCount == lastDropFrame)
                return;

            switch (clickMode)
            {
                case ClickMode.Place:
                    TryPlace(position);
                break;

                case ClickMode.Move:
                    MoveTo(position);
                break;

                default:
                    selectedItem = grid.GetTile(position).Occupant;

                    if (selectedItem == null)
                    {
                        message.text = "Click an occupied cell to select a piece.";
                    }
                    else
                    {
                        ShowSelection();
                    }
                break;
            }
        }

        private void TryPlace(Vector2Int origin)
        {
            Vector2Int[] cells = GetCells(chosenItem.shape, origin, 0);

            if (!grid.CanFit(cells))
            {
                message.text = "The item does not fit here. Try another cell.";
                return;
            }

            selectedItem = new GridItem(chosenItem, origin, cells);
            SetOccupant(cells, selectedItem);

            clickMode = ClickMode.Select;

            OnLayoutChanged();
            ShowSelection();
        }

        public void ChooseMove()
        {
            if (!HasSelection())
                return;

            clickMode = ClickMode.Move;
            message.text = "Click the new origin for the selected piece.";
        }

        private void MoveTo(Vector2Int origin)
        {
            if (!TryChangePlacement(selectedItem, origin, selectedItem.Rotation))
            {
                message.text = "Move blocked. Choose another cell.";
                return;
            }

            clickMode = ClickMode.Select;
            ShowSelection();
        }

        public void RotateSelected()
        {
            if (!HasSelection())
                return;

            clickMode = ClickMode.Select;
            int nextRotation = (selectedItem.Rotation + 1) % 4;

            if (TryChangePlacement(selectedItem, selectedItem.Origin, nextRotation))
            {
                ShowSelection();
            }
            else
            {
                message.text = "Rotation blocked. The piece stayed in place.";
            }
        }

        public void RemoveSelected()
        {
            if (!HasSelection())
                return;

            SetOccupant(selectedItem.OccupiedCells, null);

            selectedItem = null;
            clickMode = ClickMode.Select;

            OnLayoutChanged();
            message.text = "Piece removed.";
        }

        private bool TryChangePlacement(
    GridItem item,
    Vector2Int origin,
    int rotation)
        {
            Vector2Int[] newCells =
                GetCells(item.Definition.shape, origin, rotation);

            if (!grid.CanFit(newCells, item))
                return false;

            SetOccupant(item.OccupiedCells, null);
            item.SetPlacement(origin, rotation, newCells);
            SetOccupant(newCells, item);

            OnLayoutChanged();
            return true;
        }

        private static Vector2Int[] GetCells(Vector2Int[] shape, Vector2Int origin, int rotation)
        {
            var cells = new Vector2Int[shape.Length];

            for (int i = 0; i < shape.Length; i++)
            {
                Vector2Int offset = shape[i];

                // One quarter turn maps a rightward offset to an upward offset.
                for (int turn = 0; turn < rotation; turn++)
                {
                    offset = new Vector2Int(-offset.y, offset.x);
                }

                cells[i] = origin + offset;
            }

            return cells;
        }

        private void SetOccupant(Vector2Int[] cells, GridItem occupant)
        {
            foreach (Vector2Int position in cells)
            {
                grid.GetTile(position).Occupant = occupant;
            }
        }

        private bool HasSelection()
        {
            if (IsDragging)
                return false;
            if (selectedItem != null)
                return true;

            message.text = "Select a piece first.";
                return false;
        }

        private void ShowSelection()
        {
            message.text = $"{selectedItem.Definition.displayName} selected at " + $"{selectedItem.Origin}, {selectedItem.Rotation * 90}°.";
        }

        private void RefreshBoard()
        {
            for (int y = 0; y < grid.Height; y++)
            {
                for (int x = 0; x < grid.Width; x++)
                {
                    Tile tile = grid.GetTile(new Vector2Int(x, y));
                    cellViews[x, y].Show(tile);
                }
            }

            placedView.Refresh(grid, cellViews, draggedItem);
            RefreshLineReadouts();
        }
    }
}