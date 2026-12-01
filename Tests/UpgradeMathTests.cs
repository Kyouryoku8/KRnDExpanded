using System;
using KRnD;

internal static class UpgradeMathTests
{
    private static int failures;

    private static void Equal(double expected, double actual, string name)
    {
        if (Math.Abs(expected - actual) > 0.000001d)
        {
            Console.Error.WriteLine(name + ": expected " + expected + ", got " + actual);
            failures++;
        }
    }

    private static void Equal(int expected, int actual, string name)
    {
        if (expected != actual)
        {
            Console.Error.WriteLine(name + ": expected " + expected + ", got " + actual);
            failures++;
        }
    }

    public static int Main()
    {
        Equal(0d, UpgradeMath.CalculateImprovement(0.1d, 0.8d, 0), "level zero improvement");
        Equal(0.1d, UpgradeMath.CalculateImprovement(0.1d, 0.8d, 1), "level one improvement");
        Equal(0.2d, UpgradeMath.CalculateImprovement(0.1d, 0.8d, 2), "legacy level two progression");
        Equal(0.28d, UpgradeMath.CalculateImprovement(0.1d, 0.8d, 3), "diminishing improvement");
        Equal(10, UpgradeMath.CalculateScienceCost(10, 2d, 1), "level one science");
        Equal(20, UpgradeMath.CalculateScienceCost(10, 2d, 2), "level two science");
        Equal(40, UpgradeMath.CalculateScienceCost(10, 2d, 3), "level three science");
        Equal(0, UpgradeMath.CalculateScienceCost(10, 2d, -1), "negative level science");
        Equal(0.8d, UpgradeMath.CalculateMultiplier(0.1d, 0.8d, 2, true, 0.4d, null), "lower is better");
        Equal(0.4d, UpgradeMath.CalculateMultiplier(0.1d, 1d, 10, true, 0.4d, null), "reduction cap");
        Equal(1.25d, UpgradeMath.CalculateMultiplier(0.1d, 1d, 10, false, null, 1.25d), "increase cap");
        Equal(100d, UpgradeMath.CalculateValue(80d, 2d, null, 100d), "absolute maximum");
        Equal(1d, UpgradeMath.CalculateValue(10d, 0.01d, 1d, null), "absolute minimum");
        Equal(5d, UpgradeMath.ClampFinite(Double.NaN, 5d, 0d, 10d), "NaN fallback");
        Equal(10d, UpgradeMath.ClampFinite(12d, 5d, 0d, 10d), "maximum clamp");
        Equal(0.81d, UpgradeMath.CompoundRemaining(0.10d, 2, 0.1d, null), "dry mass compounds");
        Equal(0.12157665d, UpgradeMath.CompoundRemaining(0.10d, 20, 0.1d, null), "dry mass level 20");
        Equal(60, UpgradeMath.ScaleScienceBaseCost(15, 4, 1), "2x area-based research");
        Equal(120, UpgradeMath.ScaleScienceBaseCost(15, 8, 1), "2x volume-based research");
        Equal(60, UpgradeMath.ScaleScienceBaseCost(15, 8, 0.5), "capacity relative to reference");
        Equal(Int32.MaxValue, UpgradeMath.ScaleScienceBaseCost(Int32.MaxValue, 125, 2), "scaled cost saturation");
        Console.WriteLine(failures == 0 ? "UpgradeMath tests passed." : failures + " UpgradeMath tests failed.");
        return failures == 0 ? 0 : 1;
    }
}
