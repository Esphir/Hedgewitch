using TMPro;
using UnityEngine;

namespace RitualGridSystem
{
    public sealed class WeaponReadout : MonoBehaviour
    {
        [SerializeField] private WeaponCaster weapon;
        [SerializeField] private TMP_Text label;
        [SerializeField] private RitualTarget target;

        private void LateUpdate()
        {
            if (weapon == null || label == null)
                return;

            label.text = $"Weapon row {weapon.RowIndex}\n{weapon.Status}\n";

            ManaPool mana = weapon.Mana;

            if (mana != null)
            {
                label.text += $"Mana {mana.Current:0.##}/{mana.Maximum:0.##}\n";
                label.text += $"Regeneration {mana.Regeneration:0.##}/s\n";
            }

            if (target != null)
                label.text += $"Target health {target.CurrentHealth:0.##}";
        }
    }
}
