using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace RitualGridSystem
{
    public sealed class PlacedGridItemView : MonoBehaviour
    {
        [SerializeField] private Image imagePrefab;

        private readonly List<GridItem> visibleItems = new List<GridItem>();
        private readonly List<Image> images = new List<Image>();
        private readonly Vector3[] worldCorners = new Vector3[4];

        public void Refresh(RitualGrid grid, GridCellView[,] cellViews, GridItem draggedItem)
        {
            FindVisibleItems(grid);

            // Create extra Images only when we need them.
            while (images.Count < visibleItems.Count)
            {
                Image image = Instantiate(imagePrefab, transform);

                image.raycastTarget = false;
                image.preserveAspect = false;

                RectTransform imageRect = image.rectTransform;
                imageRect.anchorMin = new Vector2(0.5f, 0.5f);
                imageRect.anchorMax = new Vector2(0.5f, 0.5f);
                imageRect.pivot = new Vector2(0.5f, 0.5f);
                imageRect.localScale = Vector3.one;

                images.Add(image);
            }

            for (int i = 0; i < images.Count; i++)
            {
                bool hasItem = i < visibleItems.Count;
                images[i].gameObject.SetActive(hasItem);

                if (hasItem)
                    ShowItem(images[i], visibleItems[i], cellViews, draggedItem);
            }
        }

        private void FindVisibleItems(RitualGrid grid)
        {
            visibleItems.Clear();

            for (int y = 0; y < grid.Height; y++)
            {
                for (int x = 0; x < grid.Width; x++)
                {
                    Tile tile = grid.GetTile(new Vector2Int(x, y));
                    GridItem item = tile.Occupant;

                    if (item == null || item.Definition.icon == null)
                        continue;

                    // Several cells can refer to the same item.
                    if (!visibleItems.Contains(item))
                        visibleItems.Add(item);
                }
            }
        }

        private void ShowItem(Image image, GridItem item, GridCellView[,] cellViews, GridItem draggedItem)
        {
            GetItemBounds(item, cellViews, out Vector2 minimum, out Vector2 maximum);

            Vector2 size = maximum - minimum;

            // A quarter-turn swaps the Image's displayed width and height.
            if (item.Rotation % 2 == 1)
                size = new Vector2(size.y, size.x);

            RectTransform imageRect = image.rectTransform;
            imageRect.anchoredPosition = (minimum + maximum) * 0.5f;
            imageRect.sizeDelta = size;
            imageRect.localRotation = Quaternion.Euler(0f, 0f, item.Rotation * 90f);

            image.sprite = item.Definition.icon;

            Color colour = Color.white;

            if (item == draggedItem)
                colour.a = 0.3f;

            image.color = colour;
        }

        private void GetItemBounds(GridItem item, GridCellView[,] cellViews, out Vector2 minimum, out Vector2 maximum)
        {
            minimum = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
            maximum = new Vector2(float.NegativeInfinity, float.NegativeInfinity);

            RectTransform layer = (RectTransform)transform;

            foreach (Vector2Int position in item.OccupiedCells)
            {
                RectTransform cellRect = (RectTransform)cellViews[position.x, position.y].transform;

                cellRect.GetWorldCorners(worldCorners);

                foreach (Vector3 corner in worldCorners)
                {
                    // Convert the cell corners into this visual layer's space.
                    Vector2 localCorner = layer.InverseTransformPoint(corner);

                    minimum = Vector2.Min(minimum, localCorner);
                    maximum = Vector2.Max(maximum, localCorner);
                }
            }
        }
    }
}