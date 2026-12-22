using UnityEngine;

namespace RitualGridSystem
{
    public sealed class RitualEquipment : MonoBehaviour, IRowRewardProvider
    {
        [SerializeField] private EquipmentDefinition definition;
        [SerializeField] private ActiveAbilityAction activeAction;

        public EquipmentDefinition Definition { get { return definition; } }
        public bool HasActiveUse { get { return activeAction != null; } }

        public bool TryUse(AbilitySettings settings)
        {
            return activeAction != null && activeAction.isActiveAndEnabled &&
                   activeAction.TryUse(settings);
        }

        public RowReward GetCompletionReward(RowLine row)
        {
            if (definition == null)
                return new RowReward("", 0f);

            return new RowReward(definition.completionDescription,
                definition.completionOffenceBonus);
        }
    }
}
