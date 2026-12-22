using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RitualGridSystem
{
    public sealed class GridCellView : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        [SerializeField] private Button button;
        [SerializeField] private Image background;
        [SerializeField] private TMP_Text label;
        [SerializeField] private Color emptyColour = Color.white;
        [SerializeField] private Color sealedColour = new Color(1f, 0.5f, 0.5f);
        [SerializeField] private Color blockedColour = new Color(1f, 0.3f, 0.3f);

        private RitualGridManager manager;
        private Color normalLabelColour;
        private bool startedDrag;

        public Vector2Int Position { get; private set; }

        public void SetUp(RitualGridManager gridManager, Vector2Int cellPosition)
        {
            manager = gridManager;
            Position = cellPosition;
            normalLabelColour = label.color;
            button.onClick.AddListener(Click);
        }

        public void Show(Tile tile)
        {
            label.color = normalLabelColour;
            label.text = $"{Position.x}, {Position.y}";
            background.color = emptyColour;

            if (tile.IsSealed)
            {
                label.text += "\nSealed";
                background.color = sealedColour;
                return;
            }

            if (tile.Occupant == null)
                return;

            GridItemDefinition item = tile.Occupant.Definition;

            if (item.icon != null)
            {
                // The placed sprite provides the item's appearance.
                label.text = "";
                return;
            }

            label.text += "\n" + item.displayName;
            background.color = item.colour;
        }

        public void ShowGhost()
        {
            Color fadedBackground = background.color;
            fadedBackground.a *= 0.3f;
            background.color = fadedBackground;

            Color fadedText = label.color;
            fadedText.a *= 0.5f;
            label.color = fadedText;
        }

        public void ShowPreview(GridItemDefinition item, bool canDrop)
        {
            Color previewColour = new Color(0.3f, 1f, 0.5f, 0.35f);

            if (!canDrop)
                previewColour = new Color(1f, 0.3f, 0.3f, 0.35f);

            background.color = previewColour;
            label.color = normalLabelColour;
            label.text = $"{Position.x}, {Position.y}";
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            startedDrag = eventData.button == PointerEventData.InputButton.Left && manager.BeginBoardDrag(Position);

            if (startedDrag)
                manager.UpdateDragPointer(eventData);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (startedDrag)
                manager.UpdateDragPointer(eventData);
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (!startedDrag)
                return;

            startedDrag = false;
            manager.EndItemDrag(FindUnderPointer(eventData));
        }

        public static GridCellView FindUnderPointer(PointerEventData eventData)
        {
            GameObject hit = eventData.pointerCurrentRaycast.gameObject;

            if (hit == null)
                return null;

            return hit.GetComponentInParent<GridCellView>();
        }

        private void Click()
        {
            manager.ClickCell(Position);
        }
    }
}