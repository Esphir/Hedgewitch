using System.Text;
using UnityEngine;

namespace RitualGridSystem
{
    // A temporary handoff for this demo, Static data survives LoadScene
    // It lasts for this play session only
    public static class RitualDemoBuildData
    {
        public static RowCompilation[] Rows { get; private set; }
        public static float MovementMultiplier { get; private set; } = 1f;
        public static int StartingRow { get; private set; } = 1;
        public static float[] PassiveManaByRow { get; private set; }
        public static bool HasBuild { get { return Rows != null; } }

        // Also clears stale data when Enter Play Mode has domain reload disabled.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Clear()
        {
            Rows = null;
            MovementMultiplier = 1f;
            StartingRow = 1;
            PassiveManaByRow = null;
        }

        public static bool Capture(RitualGridManager manager, RitualDemoSettings settings, out string message)
        {
            message = "The grid is not ready yet";
            if (manager == null) 
                return false;

            manager.RefreshResults();
            if (manager.CurrentResult == null || manager.CurrentResult.Rows == null)
                return false;

            var source = manager.CurrentResult.Rows;
            var copy = new RowCompilation[source.Length];
            var passiveMana = new float[source.Length];
            EquipmentKind originalSelection = manager.SelectedWeapon;
            bool foundWeaponSpell = false;

            for (int row = 0; row < source.Length; row++)
            {
                copy[row] = CopyRow(source[row].compilation);
            }

            // Capture each weapon AS IF IT IS HELD. This also includes any
            // WhileSelected equipment bonuses belonging to that weapon
            for (int row = 0; row < Mathf.Min(2, source.Length); row++)
            {
                manager.SelectWeapon(row == 0 ? EquipmentKind.Broom : EquipmentKind.Ranged);
                copy[row] = CopyRow(manager.CurrentResult.Rows[row].compilation);
                passiveMana[row] = manager.CurrentInvestment == null ? 0f : manager.CurrentInvestment.manaRegeneration;

                if (HasShots(copy[row])) 
                    foundWeaponSpell = true;
            }
            manager.SelectWeapon(originalSelection);

            if (!foundWeaponSpell)
            {
                message = "Place at least one spell item in a weapon row.";
                return false;
            }

            // Check the prefabs BEFORE leaving the scene, while the error is fixable I ain't doing it chief
            for (int row = 0; row < Mathf.Min(2, copy.Length); row++)
            {
                if (copy[row].casts == null) continue;
                foreach (CompiledCast shot in copy[row].casts)
                {
                    if (shot.projectiles == null) continue;
                    foreach (CompiledProjectile spell in shot.projectiles)
                    {
                        if (spell.prefab == null || !spell.prefab.activeSelf || spell.prefab.GetComponent<RitualProjectile>() == null || !spell.prefab.GetComponent<RitualProjectile>().enabled)
                        {
                            message = "A spell needs an active prefab with RitualProjectile on it";
                            return false;
                        }
                        if (spell.prefab.scene.IsValid())
                        {
                            message = "A spell uses a scene object. Assign a projectile prefab from the Project folders";
                            return false;
                        }
                    }
                }
            }

            // Keep only calculated values and prefab ASSET references
            // No reference to the grid's scene objects is carried into combat
            Rows = copy;
            PassiveManaByRow = passiveMana;
            MovementMultiplier = CalculateMovement(manager, settings);
            StartingRow = manager.SelectedWeapon == EquipmentKind.Broom ? 0 : 1;

            if (StartingRow >= Rows.Length || !HasShots(Rows[StartingRow]))
                StartingRow = HasShots(Rows[0]) ? 0 : 1;

            message = "Build captured";
            return true;
        }

        public static RowCompilation CopyRow(RowCompilation source)
        {
            var result = new RowCompilation { manaRegeneration = source.manaRegeneration };
            if (source.casts == null)
            {
                result.casts = new CompiledCast[0];
                return result;
            }

            result.casts = new CompiledCast[source.casts.Length];
            for (int i = 0; i < source.casts.Length; i++)
            {
                result.casts[i] = source.casts[i];

                if (source.casts[i].projectiles != null)
                    result.casts[i].projectiles = (CompiledProjectile[])source.casts[i].projectiles.Clone();
            }
            return result;
        }

        public static bool HasShots(RowCompilation row)
        {
            if (row.casts == null) 
                return false;

            foreach (CompiledCast shot in row.casts)
            {
                if (shot.projectiles != null && shot.projectiles.Length > 0) 
                    return true;
            }
            return false;
        }

        public static float CalculateMovement(RitualGridManager manager, RitualDemoSettings settings)
        {
            if (settings == null || settings.bootsItem == null || manager == null || manager.CurrentInvestment == null) 
                return 1f;

            int copies = 0;
            foreach (ItemStatus entry in manager.CurrentInvestment.items)
            {
                if (entry.eligible && entry.item != null && entry.item.Definition == settings.bootsItem)
                {  
                    copies++; 
                }
            }

            return Mathf.Clamp(1f + copies * settings.movementBonusPerBoots, 1f, Mathf.Max(1f, settings.maximumMovementMultiplier));
        }

        public static string DescribeRow(RowCompilation row, string label)
        {
            var text = new StringBuilder(label + "\n");
            if (!HasShots(row)) return text + "no spells\n";

            for (int i = 0; i < row.casts.Length; i++)
            {
                CompiledCast shot = row.casts[i];
                text.Append("Shot ").Append(i + 1).Append(": ");

                if (shot.projectiles != null)
                {
                    foreach (CompiledProjectile spell in shot.projectiles)
                    {
                        text.Append(spell.name).Append(" ").Append(spell.damage.ToString("0.#")).Append(" dmg; ");
                        text.Append("delay ").Append(shot.castDelay.ToString("0.00")).Append("s\n");
                    }
                }
            }

            return text.ToString();
        }
    }
}
