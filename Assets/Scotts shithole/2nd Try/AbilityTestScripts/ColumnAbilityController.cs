using TMPro;
using UnityEngine;

namespace RitualGridSystem
{
    public sealed class ColumnAbilityController : MonoBehaviour
    {
        [SerializeField] private RitualGridManager manager;
        [SerializeField] private PlayerHealth playerHealth;
        [SerializeField] private ManaPool manaPool;
        [SerializeField] private TMP_Text readout;

        private float[] nextUseTimes = new float[0];
        private string message = "Choose abilities, then begin the run.";

        private void Update()
        {
            if (manager == null || manager.CurrentResult == null)
            {
                ClearPassiveBonuses();
                return;
            }

            int columnCount = manager.CurrentResult.Columns.Length;

            if (nextUseTimes.Length != columnCount)
                nextUseTimes = new float[columnCount];

            float bonusHealth = manager.CurrentInvestment == null ? 0f : manager.CurrentInvestment.bonusHealth;
            float healthRegeneration = manager.CurrentInvestment == null ? 0f : manager.CurrentInvestment.healthRegeneration;
            float manaRegeneration = manager.CurrentInvestment == null ? 0f : manager.CurrentInvestment.manaRegeneration;
            string text = manager.AbilitySelectionMessage + "\n";

            for (int x = 0; x < columnCount; x++)
            {
                ColumnAbility ability = manager.GetColumnAbility(x);

                if (ability == null || ability.Definition == null)
                {
                    text += $"Column {x}: Empty\n";
                    continue;
                }

                bool complete = manager.CurrentResult.Columns[x].isComplete;
                AbilitySettings settings = GetSettings(x, ability, complete);

                // Rebuild totals from the selected settings each frame.
                bonusHealth += settings.bonusHealth;
                healthRegeneration += settings.healthRegeneration;
                manaRegeneration += settings.manaRegeneration;

                string state = "Normal";

                if (complete)
                    state = "Enhanced";

                text += $"Column {x}: {ability.Definition.displayName} " +
                        $"(Tier {ability.Definition.tier}) — {state}";

                if (ability.HasActiveUse)
                {
                    float remaining = Mathf.Max(0f, nextUseTimes[x] - Time.time);
                    text += $" — Cooldown {remaining:0.0}s";
                }

                text += "\n";
            }

            if (playerHealth != null)
                playerHealth.SetPassiveBonuses(bonusHealth, healthRegeneration,
                    manager.CurrentInvestment == null ? 0f : manager.CurrentInvestment.maximumHealthPercent);

            if (manaPool != null)
            {
                // One controller owns shared regeneration, including the base value once.
                float weaponRegeneration = 0f;
                for (int y = 0; y < manager.CurrentResult.Rows.Length; y++)
                {
                    if (!manager.IsWeaponRowSelected(y)) continue;
                    weaponRegeneration = manager.CurrentResult.Rows[y].compilation.manaRegeneration;
                    break;
                }
                manaPool.SetRegeneration(weaponRegeneration);
                manaPool.SetPassiveRegeneration(manaRegeneration);
            }

            if (readout != null)
            {
                text += $"Health bonus {bonusHealth:0.##}\n";
                text += $"Health regen bonus {healthRegeneration:0.##}/s\n";
                text += $"Mana regen bonus {manaRegeneration:0.##}/s\n";

                if (playerHealth != null)
                {
                    text += $"Health {playerHealth.Current:0.##}/" +
                            $"{playerHealth.Maximum:0.##}";

                    if (playerHealth.IsInvulnerable)
                        text += " — Invulnerable";

                    text += "\n";
                }

                readout.text = text + message;
            }
        }

        public void UseColumn(int columnIndex)
        {
            if (!isActiveAndEnabled || manager == null || manager.CurrentResult == null)
                return;

            if (playerHealth != null && !playerHealth.IsAlive) return;

            if (!manager.ColumnAbilitiesLocked)
            {
                message = "Begin the run before using active abilities.";
                return;
            }

            if (nextUseTimes.Length != manager.CurrentResult.Columns.Length)
                nextUseTimes = new float[manager.CurrentResult.Columns.Length];

            if (columnIndex < 0 || columnIndex >= nextUseTimes.Length)
                return;

            ColumnAbility ability = manager.GetColumnAbility(columnIndex);

            if (ability == null || ability.Definition == null || !ability.HasActiveUse)
            {
                message = "This column has no active ability.";
                return;
            }

            if (Time.time < nextUseTimes[columnIndex])
            {
                message = "Ability is cooling down.";
                return;
            }

            bool complete = manager.CurrentResult.Columns[columnIndex].isComplete;
            AbilitySettings settings = GetSettings(columnIndex, ability, complete);

            if (settings.manaCost > 0f && (manaPool == null || !manaPool.TrySpend(settings.manaCost)))
            {
                message = "Not enough mana for this ability.";
                return;
            }

            if (ability.TryUse(settings))
            {
                nextUseTimes[columnIndex] = Time.time + Mathf.Max(0f, settings.cooldown);
                message = $"Used {ability.Definition.displayName}.";
            }
            else
            {
                if (settings.manaCost > 0f && manaPool != null) manaPool.Refund(settings.manaCost);
                message = "The active action could not start.";
            }
        }

        private AbilitySettings GetSettings(int column, ColumnAbility ability, bool complete)
        {
            if (manager.CurrentInvestment != null)
                return manager.CurrentInvestment.columns[column].settings;
            return ability.Definition.GetSettings(complete);
        }

        private void ClearPassiveBonuses()
        {
            if (playerHealth != null)
                playerHealth.SetPassiveBonuses(0f, 0f);

            if (manaPool != null)
            {
                manaPool.SetRegeneration(0f);
                manaPool.SetPassiveRegeneration(0f);
            }
        }

        private void OnDisable()
        {
            ClearPassiveBonuses();
        }
    }
}
