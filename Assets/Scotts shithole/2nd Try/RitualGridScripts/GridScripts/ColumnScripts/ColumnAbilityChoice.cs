using UnityEngine;

namespace RitualGridSystem
{
    public sealed class ColumnAbilityChoice : MonoBehaviour
    {
        [SerializeField] private RitualGridManager manager;
        [SerializeField, Min(0)] private int columnIndex;
        [SerializeField] private MonoBehaviour ability;

        public void Choose()
        {
            manager.BindColumnAbility(columnIndex, ability);
        }
    }
}