using System;

namespace RitualGridSystem
{
    [Serializable]
    public struct RowReward
    {
        public string description;
        public float offenceBonus;

        public RowReward(string description, float offenceBonus)
        {
            this.description = description;
            this.offenceBonus = offenceBonus;
        }
    }
}