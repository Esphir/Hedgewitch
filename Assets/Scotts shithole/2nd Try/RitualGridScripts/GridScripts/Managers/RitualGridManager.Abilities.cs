using UnityEngine;

namespace RitualGridSystem
{
    public sealed partial class RitualGridManager
    {
        [Header("Initial abilities by column index")]
        [SerializeField]
        private MonoBehaviour[] columnAbilities =
            System.Array.Empty<MonoBehaviour>();

        [SerializeField] private bool requireFullAbilitySelection;

        public bool ColumnAbilitiesLocked { get; private set; }
        public string AbilitySelectionMessage { get; private set; } = "Ability setup";

        private void InitialiseColumnAbilities()
        {
            for (int x = 0; x < columnAbilities.Length; x++)
            {
                if (columnAbilities[x] == null)
                    continue;

                if (CanAssignColumnAbility(x, columnAbilities[x]))
                    grid.Columns[x].BindAbility(columnAbilities[x]);
            }
        }

        public ColumnAbility GetColumnAbility(int columnIndex)
        {
            if (grid == null || columnIndex < 0 || columnIndex >= grid.Columns.Length)
                return null;

            return grid.Columns[columnIndex].BoundAbility as ColumnAbility;
        }

        public bool BindColumnAbility(int columnIndex, MonoBehaviour ability)
        {
            if (!CanAssignColumnAbility(columnIndex, ability))
                return false;

            grid.Columns[columnIndex].BindAbility(ability);
            AbilitySelectionMessage = $"Updated column {columnIndex}.";
            OnLayoutChanged();
            return true;
        }

        private bool CanAssignColumnAbility(int columnIndex, MonoBehaviour ability)
        {
            if (ColumnAbilitiesLocked)
                return RejectAbility("Ability choices are locked for this run.");

            if (grid == null || columnIndex < 0 || columnIndex >= grid.Columns.Length)
                return RejectAbility("The selected column is unavailable.");

            // Null clears a slot during setup.
            if (ability == null)
                return true;

            ColumnAbility choice = ability as ColumnAbility;

            if (choice == null || choice.Definition == null)
                return RejectAbility("Assign a ColumnAbility with a definition asset.");

            for (int x = 0; x < grid.Columns.Length; x++)
            {
                if (x == columnIndex) continue;
                ColumnAbility existing = GetColumnAbility(x);
                if (existing != null && existing.Definition != null &&
                    existing.Definition.IsSameAbility(choice.Definition))
                    return RejectAbility("This ability is already assigned to another column.");
            }

            int tier = choice.Definition.tier;
            int limit = GetTierLimit(tier);

            if (limit == 0)
                return RejectAbility("The ability tier must be 1, 2 or 3.");

            // Ignore the old occupant of the slot being replaced.
            int newCount = CountAbilitiesOfTier(tier, columnIndex) + 1;

            if (newCount > limit)
                return RejectAbility($"Tier {tier} allows a maximum of {limit} abilities.");

            return true;
        }

        private int CountAbilitiesOfTier(int tier, int ignoredColumn)
        {
            int count = 0;

            for (int x = 0; x < grid.Columns.Length; x++)
            {
                if (x == ignoredColumn)
                    continue;

                ColumnAbility ability = GetColumnAbility(x);

                if (ability != null && ability.Definition != null &&
                    ability.Definition.tier == tier)
                {
                    count++;
                }
            }

            return count;
        }

        private int GetTierLimit(int tier)
        {
            if (tier == 1 || tier == 2)
                return 2;

            if (tier == 3)
                return 1;

            return 0;
        }

        private bool RejectAbility(string reason)
        {
            AbilitySelectionMessage = reason;
            Debug.LogWarning(reason, this);
            return false;
        }

        public void LockColumnAbilities()
        {
            if (grid == null || ColumnAbilitiesLocked)
                return;

            if (requireFullAbilitySelection)
            {
                for (int x = 0; x < grid.Columns.Length; x++)
                {
                    if (GetColumnAbility(x) == null)
                    {
                        RejectAbility("Choose an ability for every column before starting.");
                        return;
                    }
                }
            }

            ColumnAbilitiesLocked = true;
            EquipmentChangesAllowed = false;
            AbilitySelectionMessage = "Run started. Ability choices locked.";
        }
    }
}
