using UnityEngine;

namespace RitualGridSystem
{
    public sealed partial class RitualGridManager
    {
        [Header("Equipment by row index")]
        [SerializeField]
        private MonoBehaviour[] rowEquipment =
            System.Array.Empty<MonoBehaviour>();

        private void InitialiseRowEquipment()
        {
            for (int i = 0; i < rowEquipment.Length; i++)
            {
                MonoBehaviour equipment = rowEquipment[i];

                if (equipment == null)
                    continue;

                if (i >= grid.Rows.Length)
                {
                    Debug.LogWarning(
                        $"Equipment was assigned to row {i}, " +
                        "which is outside the grid.",
                        this);

                    continue;
                }

                if (!grid.Rows[i].BindEquipment(equipment))
                {
                    Debug.LogWarning(
                        $"Row {i} equipment must implement IRowRewardProvider.",
                        equipment);
                }
            }
        }

        public bool BindRowEquipment(int rowIndex, MonoBehaviour equipment)
        {
            if (grid == null || rowIndex < 0 || rowIndex >= grid.Rows.Length)
                return false;

            if (!grid.Rows[rowIndex].BindEquipment(equipment))
            {
                Debug.LogWarning(
                    "The equipment must implement IRowRewardProvider.",
                    this);

                return false;
            }

            OnLayoutChanged();
            return true;
        }
    }
}