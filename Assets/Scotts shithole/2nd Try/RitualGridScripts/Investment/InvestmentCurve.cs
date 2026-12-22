using System;
using UnityEngine;

namespace RitualGridSystem
{
    [Serializable]
    public struct InvestmentBand
    {
        [Min(0f)] public float pointsInBand;
        [Min(0f)] public float powerPerPoint;

        public InvestmentBand(float points, float rate)
        {
            pointsInBand = points;
            powerPerPoint = rate;
        }
    }

    [Serializable]
    public sealed class InvestmentCurve
    {
        public InvestmentBand[] bands =
        {
            new InvestmentBand(20f, 1f),
            new InvestmentBand(20f, 0.5f)
        };

        [Min(0f)] public float powerPerPointAfterBands = 0.25f;
        [Min(0f)] public float maximumPower = 100f;
    }

    [Serializable]
    public struct InvestmentValue
    {
        public float raw;
        public float beforeCap;
        public float power;
        public float maximumPower;
        public float firstBandBonus;
    }
}
