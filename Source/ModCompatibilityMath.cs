using System;

namespace KRnD
{
    /// <summary>Pure calculations shared by optional-mod adapters and their standalone tests.</summary>
    internal static class ModCompatibilityMath
    {
        public static double InverseDuration(double baseDuration, double improvementMultiplier, double minimumDuration)
        {
            if (!IsFinite(baseDuration) || baseDuration <= 0d) return baseDuration;
            if (!IsFinite(improvementMultiplier) || improvementMultiplier <= 0d) return baseDuration;
            return Math.Max(minimumDuration, baseDuration / improvementMultiplier);
        }

        public static void ExpandScanAltitudeEnvelope(double baseMinimum, double baseBest, double baseMaximum,
            double improvementMultiplier, out double minimum, out double maximum)
        {
            double gain = Math.Max(0d, improvementMultiplier - 1d);
            double minimumMultiplier = Math.Max(0.5d, 1d - (gain * 0.5d));
            minimum = Math.Min(baseBest, Math.Max(0d, baseMinimum * minimumMultiplier));
            maximum = Math.Max(baseBest, baseMaximum * (1d + gain));
        }

        public static double DishAngleCosine(double angleDegrees)
        {
            return Math.Cos(angleDegrees * Math.PI / 180d);
        }

        private static bool IsFinite(double value)
        {
            return !Double.IsNaN(value) && !Double.IsInfinity(value);
        }
    }
}
