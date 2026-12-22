using UnityEngine;

namespace RitualGridSystem
{
    public static class InvestmentCalculator
    {
        public static InvestmentValue Calculate(
            float raw, InvestmentCurve curve,
            float firstBandBonus = 0f, float capBonus = 0f)
        {
            var result = new InvestmentValue { raw = Mathf.Max(0f, raw) };

            if (curve == null)
                return result;

            float remaining = result.raw;
            float power = 0f;

            if (curve.bands != null)
            {
                for (int i = 0; i < curve.bands.Length; i++)
                {
                    float width = curve.bands[i].pointsInBand;

                    // A threshold bonus extends the first, strongest band only.
                    if (i == 0)
                        width += firstBandBonus;

                    float used = Mathf.Min(remaining, Mathf.Max(0f, width));
                    power += used * Mathf.Max(0f, curve.bands[i].powerPerPoint);
                    remaining -= used;
                }
            }

            power += remaining * Mathf.Max(0f, curve.powerPerPointAfterBands);
            result.maximumPower = Mathf.Max(0f, curve.maximumPower + capBonus);
            result.firstBandBonus = firstBandBonus;
            result.beforeCap = power;
            result.power = Mathf.Min(power, result.maximumPower);
            return result;
        }
    }
}
