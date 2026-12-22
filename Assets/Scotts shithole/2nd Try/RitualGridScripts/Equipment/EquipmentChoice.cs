using UnityEngine;

namespace RitualGridSystem
{
    public sealed class EquipmentChoice : MonoBehaviour
    {
        [SerializeField] private RitualGridManager manager;
        [SerializeField, Min(0)] private int rowIndex;
        [SerializeField] private RitualEquipment equipment;

        public void Choose()
        {
            if (manager != null && !manager.TryEquipRow(rowIndex, equipment))
                Debug.LogWarning("Equipment change rejected. Check the slot and safe-area state.", this);
        }
    }
}
