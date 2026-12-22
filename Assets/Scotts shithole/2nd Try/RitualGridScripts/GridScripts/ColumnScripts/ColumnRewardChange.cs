using UnityEngine;

namespace RitualGridSystem
{
    public struct ColumnRewardChange
    {
        public int columnIndex;
        public MonoBehaviour ability;
        public ColumnReward reward;

        public bool isActive;
    }
}