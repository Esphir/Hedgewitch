using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace RitualGridSystem
{
    public sealed class FloatingGridItemView : MonoBehaviour
    {
        [SerializeField] private RectTransform visualLayer;
        [SerializeField] private Image itemImage;
        [SerializeField] private Image squarePrefab;

        private readonly List<Image> squares = new List<Image>();

        public void Show(GridItemDefinition definition, Vector2Int[] rotatedCells, int rotation, Vector2Int grabOffset, Vector2 screenPosition, Vector2 cellSize, Vector2 spacing, bool isBlocked)
        {
            Canvas canvas = visualLayer.GetComponentInParent<Canvas>();

            Camera camera = null;

            if (canvas.renderMode != RenderMode.ScreenSpaceOverlay)
                camera = canvas.worldCamera;

            bool foundPosition = RectTransformUtility.ScreenPointToLocalPointInRectangle(visualLayer, screenPosition, camera, out Vector2 pointerPosition);

            if (!foundPosition)
            {
                Hide();
                return;
            }

            Vector2 step = cellSize + spacing;

            // The grabbed square stays centred under the pointer.
            Vector2 originPosition = pointerPosition - new Vector2(grabOffset.x * step.x, grabOffset.y * step.y);

            Hide();

            if (definition.icon != null)
            {
                ShowSprite(definition, rotatedCells, rotation, originPosition, cellSize, step, isBlocked);
            }
            else
            {
                ShowSquares(definition, rotatedCells, originPosition, cellSize, step, isBlocked);
            }
        }

        private void ShowSprite(GridItemDefinition definition, Vector2Int[] rotatedCells, int rotation, Vector2 originPosition, Vector2 cellSize, Vector2 step, bool isBlocked)
        {
            GetBounds(rotatedCells, out Vector2Int minimum, out Vector2Int maximum);

            Vector2 centreOffset = new Vector2((minimum.x + maximum.x) * step.x * 0.5f, (minimum.y + maximum.y) * step.y * 0.5f);

            Vector2 size = new Vector2((maximum.x - minimum.x) * step.x + cellSize.x, (maximum.y - minimum.y) * step.y + cellSize.y);

            // Rotating the Image swaps its width and height on screen.
            // Prepare its size so it still matches rectangular grid cells.
            if (rotation % 2 == 1)
                size = new Vector2(size.y, size.x);

            RectTransform imageRect = itemImage.rectTransform;
            imageRect.anchoredPosition = originPosition + centreOffset;
            imageRect.sizeDelta = size;
            imageRect.localRotation = Quaternion.Euler(0f, 0f, rotation * 90f);

            itemImage.sprite = definition.icon;
            itemImage.color = isBlocked ? new Color(1f, 0.4f, 0.4f, 1f) : Color.white;

            itemImage.raycastTarget = false;
            itemImage.gameObject.SetActive(true);
        }

        private void ShowSquares(GridItemDefinition definition, Vector2Int[] rotatedCells, Vector2 originPosition, Vector2 cellSize, Vector2 step, bool isBlocked)
        {
            // Reuse the Images when the pointer moves.
            while (squares.Count < rotatedCells.Length)
            {
                Image square = Instantiate(squarePrefab, visualLayer);
                square.raycastTarget = false;
                squares.Add(square);
            }

            Color colour = definition.colour;

            if (isBlocked)
                colour = new Color(1f, 0.4f, 0.4f);

            colour.a = 1f;

            for (int i = 0; i < rotatedCells.Length; i++)
            {
                Vector2Int cell = rotatedCells[i];
                Image square = squares[i];

                square.rectTransform.anchoredPosition = originPosition + new Vector2(cell.x * step.x, cell.y * step.y);

                square.rectTransform.sizeDelta = cellSize;
                square.color = colour;
                square.gameObject.SetActive(true);
            }
        }

        private static void GetBounds(Vector2Int[] cells, out Vector2Int minimum, out Vector2Int maximum)
        {
            minimum = cells[0];
            maximum = cells[0];

            foreach (Vector2Int cell in cells)
            {
                minimum = Vector2Int.Min(minimum, cell);
                maximum = Vector2Int.Max(maximum, cell);
            }
        }

        public void Hide()
        {
            itemImage.gameObject.SetActive(false);

            foreach (Image square in squares)
                square.gameObject.SetActive(false);
        }

        private void Awake()
        {
            Hide();
        }
    }
}