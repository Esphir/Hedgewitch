using System;
using System.Collections.Generic;
using UnityEngine;

namespace RitualGridSystem
{
    public enum ItemAssociation
    {
        Unrestricted = 0,
        EquipmentRow = 1,
        AbilityColumn = 2,
        AbilityTierColumn = 3
    }

    [Serializable]
    public sealed class ItemRequirement
    {
        public ItemAssociation association;
        public EquipmentKind equipment = EquipmentKind.Broom;
        public ColumnAbilityDefinition ability;
        [Range(1, 3)] public int abilityTier = 1;

        public bool CanCastInEquipment(EquipmentKind receiver)
        {
            return receiver != EquipmentKind.Gloves &&
                   (association != ItemAssociation.EquipmentRow || equipment == receiver);
        }

        public bool IsMet(IEnumerable<Vector2Int> cells,
            EquipmentKind[] equipmentRows, ColumnAbilityDefinition[] abilities)
        {
            if (association == ItemAssociation.Unrestricted)
                return true;

            if (cells == null)
                return false;

            foreach (Vector2Int cell in cells)
            {
                if (association == ItemAssociation.EquipmentRow)
                {
                    if (equipment != EquipmentKind.Any && cell.y >= 0 &&
                        cell.y < equipmentRows.Length && equipmentRows[cell.y] == equipment)
                        return true;
                }
                else if (cell.x >= 0 && cell.x < abilities.Length)
                {
                    ColumnAbilityDefinition selected = abilities[cell.x];

                    if (selected == null)
                        continue;

                    if (association == ItemAssociation.AbilityColumn &&
                        selected.IsSameAbility(ability))
                        return true;

                    if (association == ItemAssociation.AbilityTierColumn &&
                        selected.tier == abilityTier)
                        return true;
                }
            }

            return false;
        }
    }
}
