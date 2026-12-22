using UnityEngine;
using UnityEngine.EventSystems;

namespace RitualGridSystem
{
    public sealed class GridItemDragSource : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        [SerializeField] private RitualGridManager manager;
        [SerializeField] private GridItemDefinition item;

        private bool startedDrag;

        public void OnBeginDrag(PointerEventData eventData)
        {
            startedDrag = eventData.button == PointerEventData.InputButton.Left &&
                          manager.BeginItemDrag(item);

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
            manager.EndItemDrag(GridCellView.FindUnderPointer(eventData));
        }
    }
}