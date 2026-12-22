using UnityEngine;
using UnityEngine.EventSystems;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace RitualGridSystem
{
    public sealed partial class RitualGridManager
    {
        private GridItemDefinition draggedDefinition;
        private GridItem draggedItem;
        private GridCellView hoveredCell;

        private Vector2Int grabOffset;
        private int dragRotation;
        private int lastDropFrame = -1;
        [SerializeField] private FloatingGridItemView floatingView;

        private Vector2 dragScreenPosition;
        private bool hasDragPointer;

        public bool IsDragging => draggedDefinition != null;

        public bool BeginItemDrag(GridItemDefinition definition)
        {
            if (!isActiveAndEnabled || grid == null || IsDragging || definition == null || definition.shape == null || definition.shape.Length == 0)
            {
                return false;
            }

            draggedDefinition = definition;
            dragRotation = 0;
            grabOffset = Vector2Int.zero;
            message.text = "Drag onto the board. Q / E rotate. Esc cancels.";
            return true;
        }

        public bool BeginBoardDrag(Vector2Int position)
        {
            GridItem item = grid?.GetTile(position)?.Occupant;

            if (item == null || !BeginItemDrag(item.Definition))
                return false;

            draggedItem = item;
            dragRotation = item.Rotation;

            // Keep the square we grabbed under the pointer.
            grabOffset = position - item.Origin;

            ShowDragAt(cellViews[position.x, position.y]);
            return true;
        }

        public void ShowDragAt(GridCellView cell)
        {
            if (!IsDragging)
                return;

            hoveredCell = cell;
            RefreshBoard();

            // Fade the original position while keeping its occupancy in the data.
            if (draggedItem != null)
            {
                foreach (Vector2Int position in draggedItem.OccupiedCells)
                    cellViews[position.x, position.y].ShowGhost();
            }

            bool canDrop = false;

            if (hoveredCell != null)
            {
                Vector2Int origin = hoveredCell.Position - grabOffset;

                Vector2Int[] destinationCells = GetCells(draggedDefinition.shape, origin, dragRotation);

                canDrop = grid.CanFit(destinationCells, draggedItem);

                foreach (Vector2Int position in destinationCells)
                {
                    if (grid.GetTile(position) != null)
                        cellViews[position.x, position.y].ShowPreview(draggedDefinition, canDrop);
                }

                message.text = canDrop ? $"Release to place at {origin}. Q / E rotate." : "Placement blocked. Move or rotate the piece.";
            }
            else
            {
                message.text = "Drag onto the grid. Q / E rotate. Esc cancels.";
            }

            if (hasDragPointer)
            {
                Vector2Int[] rotatedShape = GetCells(draggedDefinition.shape, Vector2Int.zero, dragRotation);

                bool isBlocked = hoveredCell != null && !canDrop;

                floatingView.Show(draggedDefinition, rotatedShape, dragRotation, grabOffset, dragScreenPosition, boardPanel.cellSize, boardPanel.spacing, isBlocked);
            }
        }

        public void EndItemDrag(GridCellView cell)
        {
            if (!IsDragging)
                return;

            lastDropFrame = Time.frameCount;

            if (cell == null)
            {
                CancelDrag();
                return;
            }

            GridItemDefinition definition = draggedDefinition;
            GridItem item = draggedItem;

            int rotation = dragRotation;
            Vector2Int origin = cell.Position - grabOffset;

            Vector2Int[] cells =
                GetCells(definition.shape, origin, rotation);

            if (!grid.CanFit(cells, item))
            {
                CancelDrag();
                message.text = "Placement blocked. The piece stayed where it was.";
                return;
            }

            ClearDrag();
            clickMode = ClickMode.Select;

            if (item == null)
            {
                selectedItem = new GridItem(definition, origin, cells);
                selectedItem.SetPlacement(origin, rotation, cells);

                SetOccupant(cells, selectedItem);
                OnLayoutChanged();
            }
            else
            {
                selectedItem = item;
                TryChangePlacement(item, origin, rotation);
            }

            ShowSelection();
        }

        public void RotateDragClockwise()
        {
            RotateDrag(-1);
        }

        public void RotateDragCounterClockwise()
        {
            RotateDrag(1);
        }

        private void ClearDrag()
        {
            draggedDefinition = null;
            draggedItem = null;
            hoveredCell = null;
            hasDragPointer = false;

            floatingView.Hide();
        }

        private void RotateDrag(int direction)
        {
            if (!IsDragging)
                return;

            dragRotation = (dragRotation + direction + 4) % 4;

            // Rotate the grabbed offset around the same origin as the shape.
            if (direction > 0)
            {
                grabOffset = new Vector2Int(-grabOffset.y, grabOffset.x);
            }
            else
            {
                grabOffset = new Vector2Int(grabOffset.y, -grabOffset.x);
            }

            ShowDragAt(hoveredCell);
        }

        public void CancelDrag()
        {
            if (!IsDragging)
                return;

            lastDropFrame = Time.frameCount;
            ClearDrag();
            RefreshBoard();
            message.text = "Drag cancelled.";
        }

        private void Update()
        {
            if (!IsDragging)
                return;

#if ENABLE_INPUT_SYSTEM
            Keyboard keyboard = Keyboard.current;

            if (keyboard == null)
                return;

            if (keyboard.escapeKey.wasPressedThisFrame)
                CancelDrag();
            else if (keyboard.qKey.wasPressedThisFrame)
                RotateDragCounterClockwise();
            else if (keyboard.eKey.wasPressedThisFrame)
                RotateDragClockwise();
#elif ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKeyDown(KeyCode.Escape))
                CancelDrag();
            else if (Input.GetKeyDown(KeyCode.Q))
                RotateDragCounterClockwise();
            else if (Input.GetKeyDown(KeyCode.E))
                RotateDragClockwise();
#endif
        }
        public void UpdateDragPointer(PointerEventData eventData)
        {
            if (!IsDragging)
                return;

            dragScreenPosition = eventData.position;
            hasDragPointer = true;

            ShowDragAt(GridCellView.FindUnderPointer(eventData));
        }
        private void OnDisable()
        {
            CancelDrag();
        }
    }
}