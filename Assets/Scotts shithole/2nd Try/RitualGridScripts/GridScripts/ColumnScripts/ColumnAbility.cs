using UnityEngine;

namespace RitualGridSystem
{
    public sealed class ColumnAbility : MonoBehaviour, IColumnRewardProvider
    {
        [SerializeField] private ColumnAbilityDefinition definition;
        [SerializeField] private ActiveAbilityAction activeAction;

        // These names preserve the existing completion-reward Inspector values.
        [SerializeField] private string rewardDescription = "Completed column rite bonus";
        [SerializeField] private float riteBonus = 5f;

        public ColumnAbilityDefinition Definition { get { return definition; } }
        public float RiteInvestmentBonus { get { return riteBonus; } }
        public bool HasActiveUse { get { return activeAction != null; } }

        public bool TryUse(AbilitySettings settings)
        {
            if (activeAction == null || !activeAction.isActiveAndEnabled)
                return false;

            return activeAction.TryUse(settings);
        }

        public ColumnReward GetCompletionReward(ColumnLine column)
        {
            return new ColumnReward(rewardDescription, riteBonus);
        }
    }
}
