using System.Collections.Generic;
using UnityEngine;

namespace RitualGridSystem
{
    public sealed partial class RitualGridManager
    {
        [Header("Investment and fixed equipment slots")]
        [SerializeField] private GridInvestmentSettings investmentSettings;
        [SerializeField] private EquipmentKind selectedWeapon = EquipmentKind.Broom;
        [SerializeField] private List<RitualEquipment> carriedEquipment = new List<RitualEquipment>();

        private readonly GridInvestmentResolver investmentResolver = new GridInvestmentResolver();
        public GridInvestmentResult CurrentInvestment { get; private set; }
        public event System.Action<EquipmentKind> WeaponSelected;
        public EquipmentKind SelectedWeapon { get { return selectedWeapon; } }
        public bool EquipmentChangesAllowed { get; private set; } = true;

        private void RebuildInvestment()
        {
            CurrentInvestment = investmentSettings == null ? null :
                investmentResolver.Resolve(grid, investmentSettings, selectedWeapon, carriedEquipment);
        }

        public void RefreshResults()
        {
            if (grid != null) OnLayoutChanged();
        }

        public bool IsWeaponRowSelected(int row)
        {
            if (CurrentInvestment == null) return true; // Earlier single-weapon test setup.
            if (row < 0 || row >= CurrentInvestment.rows.Length) return false;
            EquipmentKind kind = CurrentInvestment.rows[row].kind;
            return kind != EquipmentKind.Gloves && kind != EquipmentKind.Any && kind == selectedWeapon &&
                   CurrentInvestment.rows[row].equipment != null;
        }

        public void SelectBroom() { SelectWeapon(EquipmentKind.Broom); }
        public void SelectRangedWeapon() { SelectWeapon(EquipmentKind.Ranged); }

        public bool SelectWeapon(EquipmentKind kind)
        {
            if (kind != EquipmentKind.Broom && kind != EquipmentKind.Ranged) return false;
            if (selectedWeapon == kind) return true;
            selectedWeapon = kind;
            WeaponSelected?.Invoke(kind);
            RefreshResults();
            return true;
        }

        public void SetEquipmentChangesAllowed(bool allowed)
        {
            EquipmentChangesAllowed = allowed;
        }

        public bool TryEquipRow(int row, RitualEquipment equipment)
        {
            if (!EquipmentChangesAllowed || grid == null || investmentSettings == null ||
                row < 0 || row >= grid.Height || equipment == null || equipment.Definition == null)
                return false;
            if (investmentSettings.GetRowKind(row) != equipment.Definition.kind) return false;

            RitualEquipment previous = grid.Rows[row].BoundEquipment as RitualEquipment;
            if (previous != null && previous != equipment && !carriedEquipment.Contains(previous))
                carriedEquipment.Add(previous);
            carriedEquipment.Remove(equipment);

            // Keep using the existing binding API and its layout-change event.
            BindRowEquipment(row, equipment);
            return grid.Rows[row].BoundEquipment == equipment;
        }

        public void RegisterCarriedEquipment(RitualEquipment equipment)
        {
            if (equipment != null && !carriedEquipment.Contains(equipment))
                carriedEquipment.Add(equipment);
            RefreshResults();
        }

        public void RemoveCarriedEquipment(RitualEquipment equipment)
        {
            carriedEquipment.Remove(equipment);
            RefreshResults();
        }
    }
}
