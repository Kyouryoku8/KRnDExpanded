using System;

namespace KRnD
{
    /// <summary>Pure progression helpers shared by the registry, GUI, and adapters.</summary>
    public static class UpgradeMath
    {
        public static double CalculateImprovement(double baseImprovement, double improvementScale, int level)
        {
            if (level <= 0) return 0d;
            double result = 0d;
            for (int i = 0; i < level; i++)
            {
                result += i == 0 ? baseImprovement : baseImprovement * Math.Pow(improvementScale, i - 1);
            }
            return Math.Round(result, 6);
        }

        public static double CompoundRemaining(double reduction, int level, double? minimum, double? maximum)
        {
            double remaining = Math.Pow(1d - Math.Min(1d, Math.Abs(reduction)), Math.Max(0, level));
            if (minimum.HasValue) remaining = Math.Max(minimum.Value, remaining);
            if (maximum.HasValue) remaining = Math.Min(maximum.Value, remaining);
            return Math.Max(0.000001d, remaining);
        }

        public static int ScaleScienceBaseCost(int baseCost, double sizeFactor, double referenceRatio)
        {
            double price = Math.Round(baseCost * sizeFactor * referenceRatio);
            return (int)Math.Max(1d, Math.Min(Int32.MaxValue, price));
        }

        public static int CalculateScienceCost(int baseCost, double costScale, int level)
        {
            if (level <= 0) return 0;
            double cost = 0d;
            for (int i = 0; i < level; i++)
            {
                cost = i == 0 ? baseCost : cost + baseCost * Math.Pow(costScale, i - 1);
                if (cost >= Int32.MaxValue) return Int32.MaxValue;
            }
            return Math.Max(1, (int)Math.Round(cost));
        }

        public static double CalculateMultiplier(double improvement, double improvementScale, int level,
            bool decrease, double? minimumMultiplier, double? maximumMultiplier)
        {
            double change = CalculateImprovement(Math.Abs(improvement), improvementScale, level);
            double multiplier = decrease ? 1d - change : 1d + change;
            if (minimumMultiplier.HasValue) multiplier = Math.Max(minimumMultiplier.Value, multiplier);
            if (maximumMultiplier.HasValue) multiplier = Math.Min(maximumMultiplier.Value, multiplier);
            return Math.Max(0.000001d, multiplier);
        }

        public static double CalculateValue(double baseValue, double multiplier, double? minimumValue, double? maximumValue)
        {
            double value = baseValue * multiplier;
            if (minimumValue.HasValue) value = Math.Max(minimumValue.Value, value);
            if (maximumValue.HasValue) value = Math.Min(maximumValue.Value, value);
            if (Double.IsNaN(value) || Double.IsInfinity(value)) return baseValue;
            return Math.Max(0d, value);
        }

        public static double ClampFinite(double value, double fallback, double minimum, double maximum)
        {
            if (Double.IsNaN(value) || Double.IsInfinity(value)) return fallback;
            return Math.Max(minimum, Math.Min(maximum, value));
        }
    }
}
