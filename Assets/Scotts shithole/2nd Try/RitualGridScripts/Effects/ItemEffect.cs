using UnityEngine;

namespace RitualGridSystem
{
    public abstract class ItemEffect : ScriptableObject
    {
        [Tooltip("Optional receiving equipment filter. Source contact is configured on the item definition.")]
        public EquipmentKind requiredEquipment = EquipmentKind.Any;
    }
}
