using UnityEngine;

namespace RitualGridSystem
{
    public sealed class RowCompletionBonus : MonoBehaviour, IRowRewardProvider
    {
        [SerializeField]
        private string rewardDescription =
            "Completed row offence bonus";

        [SerializeField] private float offenceBonus = 5f;

        public RowReward GetCompletionReward(RowLine row)
        {
            return new RowReward(rewardDescription, offenceBonus);
        }
    }
}