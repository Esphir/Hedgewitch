using System;
using UnityEngine;

namespace RitualGridSystem
{
    [Serializable]
    public struct EquipmentStats
    {
        public float damagePercent;
        public float projectileSpeedPercent;
        public float attackSpeedPercent;
        public float manaCostReductionPercent;
        public float criticalChance;
        public float criticalMultiplier;
        public bool useDamageFalloff;
        public float falloffStart;
        public float falloffEnd;
        public float minimumDamageFraction;

        public static EquipmentStats Default()
        {
            return new EquipmentStats
            {
                criticalMultiplier = 2f,
                falloffStart = 15f,
                falloffEnd = 30f,
                minimumDamageFraction = 0.1f
            };
        }
    }

    [Serializable]
    public sealed class EquipmentScaling
    {
        [Header("Percentage points added per effective offence point")]
        public float damagePercent = 1f;
        public float projectileSpeedPercent;
        public float attackSpeedPercent;
        public float manaCostReductionPercent;
        public float criticalChance;
        public float rangePercent;

        public EquipmentStats Apply(EquipmentStats stats, float power)
        {
            stats.damagePercent += power * damagePercent;
            stats.projectileSpeedPercent += power * projectileSpeedPercent;
            stats.attackSpeedPercent += power * attackSpeedPercent;
            stats.manaCostReductionPercent += power * manaCostReductionPercent;
            stats.criticalChance += power * criticalChance;

            float rangeMultiplier = Mathf.Max(0f, 1f + power * rangePercent / 100f);
            stats.falloffStart *= rangeMultiplier;
            stats.falloffEnd *= rangeMultiplier;
            return stats;
        }
    }
}
