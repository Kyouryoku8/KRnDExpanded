using System;
using KRnD;

internal static class ModCompatibilityMathTests
{
    private static int failures;

    private static void Equal(double expected, double actual, string name)
    {
        if (Math.Abs(expected - actual) <= 0.000001d) return;
        Console.Error.WriteLine(name + ": expected " + expected + ", got " + actual);
        failures++;
    }

    public static int Main()
    {
        Equal(6d, ModCompatibilityMath.InverseDuration(6d, 1d, 0.1d), "level zero duration");
        Equal(3d, ModCompatibilityMath.InverseDuration(6d, 2d, 0.1d), "improved duration");
        Equal(0.1d, ModCompatibilityMath.InverseDuration(0.15d, 2d, 0.1d), "duration floor");

        double minimum, maximum;
        ModCompatibilityMath.ExpandScanAltitudeEnvelope(10000d, 150000d, 500000d, 1.1d,
            out minimum, out maximum);
        Equal(9500d, minimum, "SCANsat first-level minimum");
        Equal(550000d, maximum, "SCANsat first-level maximum");
        ModCompatibilityMath.ExpandScanAltitudeEnvelope(10000d, 150000d, 500000d, 2d,
            out minimum, out maximum);
        Equal(5000d, minimum, "SCANsat minimum cap");
        Equal(1000000d, maximum, "SCANsat maximum cap");
        ModCompatibilityMath.ExpandScanAltitudeEnvelope(0d, 0d, 2000d, 1.1d,
            out minimum, out maximum);
        Equal(0d, minimum, "SCANsat zero minimum remains valid");
        Equal(2200d, maximum, "SCANsat low-altitude maximum");

        Equal(0d, ModCompatibilityMath.DishAngleCosine(90d), "dish angle cosine");
        Console.WriteLine(failures == 0 ? "Mod compatibility math tests passed." : failures + " mod compatibility math tests failed.");
        return failures == 0 ? 0 : 1;
    }
}
