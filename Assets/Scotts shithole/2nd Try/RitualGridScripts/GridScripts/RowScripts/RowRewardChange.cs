using UnityEngine;

namespace RitualGridSystem
{
    public struct RowRewardChange
    {
        public int rowIndex;
        public MonoBehaviour equipment;
        public RowReward reward;

        public bool isActive;
    }
}