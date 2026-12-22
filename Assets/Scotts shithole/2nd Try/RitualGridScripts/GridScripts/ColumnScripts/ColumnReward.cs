using System;

namespace RitualGridSystem
{
    [Serializable]
    public struct ColumnReward
    {
        public string description;
        public float riteBonus;

        public ColumnReward(string description, float riteBonus)
        {
            this.description = description;
            this.riteBonus = riteBonus;
        }
    }
}