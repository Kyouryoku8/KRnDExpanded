using System;
using System.IO;
using System.Reflection;
using KRnD;

internal static class PersistenceAndConfigTests
{
    private static int failures;
    private static string repositoryRoot;
    private static string kspRoot;

    public static int Main(string[] args)
    {
        if (args.Length != 2)
        {
            Console.Error.WriteLine("Usage: PersistenceAndConfigTests <repository-root> <KSP-root>");
            return 2;
        }
        repositoryRoot = args[0];
        kspRoot = args[1];
        AppDomain.CurrentDomain.AssemblyResolve += ResolveAssembly;
        return RunTests();
    }

    private static Assembly ResolveAssembly(object sender, ResolveEventArgs args)
    {
        string fileName = new AssemblyName(args.Name).Name + ".dll";
        string[] candidates =
        {
            Path.Combine(repositoryRoot, "Source", "bin", "Debug", fileName),
            Path.Combine(kspRoot, "KSP_x64_Data", "Managed", fileName),
            Path.Combine(kspRoot, "GameData", "000_ClickThroughBlocker", "Plugins", fileName),
            Path.Combine(kspRoot, "GameData", "001_ToolbarControl", "Plugins", fileName),
            Path.Combine(kspRoot, "GameData", "SpaceTuxLibrary", "Plugins", fileName)
        };
        foreach (string candidate in candidates)
            if (File.Exists(candidate)) return Assembly.LoadFrom(candidate);
        return null;
    }

    private static int RunTests()
    {
        ConfigParsing();
        LegacyAndNewPersistence();
        PreviewResearchMigrates();
        ResearchTracksRoundTrip();
        UnknownIdRoundTrip();
        CloneAndCaseBehavior();
        Console.WriteLine(failures == 0 ? "Persistence/config tests passed." : failures + " persistence/config tests failed.");
        return failures == 0 ? 0 : 1;
    }

    private static void ConfigParsing()
    {
        ConfigNode valid = DefinitionNode("testRate", "stockTest");
        valid.AddValue("direction", "Decrease");
        valid.AddValue("minimumMultiplier", "0.4");
        UpgradeDefinition definition;
        string error;
        True(UpgradeDefinition.TryParse(valid, out definition, out error), "valid definition parses");
        Equal(UpgradeDirection.Decrease, definition.Direction, "direction parses");
        Equal(0.9d, definition.GetMultiplier(1), "decrease multiplier");

        ConfigNode nan = DefinitionNode("nanValue", "stockTest");
        nan.SetValue("improvement", "NaN", true);
        False(UpgradeDefinition.TryParse(nan, out definition, out error), "NaN definition rejected");

        ConfigNode negativeCap = DefinitionNode("negativeCap", "stockTest");
        negativeCap.AddValue("maximumValue", "-1");
        False(UpgradeDefinition.TryParse(negativeCap, out definition, out error), "negative absolute cap rejected");

        ConfigNode zeroMultiplier = DefinitionNode("zeroMultiplier", "stockTest");
        zeroMultiplier.AddValue("minimumMultiplier", "0");
        False(UpgradeDefinition.TryParse(zeroMultiplier, out definition, out error), "zero multiplier rejected");
    }

    private static void LegacyAndNewPersistence()
    {
        ConfigNode node = new ConfigNode("liquidEngine");
        node.AddValue(KRnDUpgrade.ISP_VAC, "2");
        node.AddValue(KRnDUpgrade.FUEL_FLOW, "1");
        ConfigNode replacement = node.AddNode("UPGRADE");
        replacement.AddValue("id", KRnDUpgrade.ISP_VAC);
        replacement.AddValue("level", "3");

        KRnDUpgrade levels = KRnDUpgrade.createFromConfigNode(node);
        Equal(3, levels.GetLevel(KRnDUpgrade.ISP_VAC), "new node wins over legacy value");
        Equal(1, levels.GetLevel(KRnDUpgrade.FUEL_FLOW), "legacy value migrates");

        ConfigNode saved = levels.createConfigNode("liquidEngine");
        Equal(2, saved.GetNodes("UPGRADE").Length, "positive levels save as readable nodes");
        False(saved.HasValue(KRnDUpgrade.ISP_VAC), "new global save omits legacy scalar values");
    }

    private static void PreviewResearchMigrates()
    {
        ConfigNode old = new ConfigNode("lab");
        Equal(0, KRnDUpgrade.createFromConfigNode(old).GetLevel(KRnDUpgrade.PART_SIZE), "old saves default to 1x");
        old.AddValue("jointStiffness", "2");
        ConfigNode lab = old.AddNode("UPGRADE");
        lab.AddValue("id", "labDataCapacity");
        lab.AddValue("level", "3");
        for (int size = 2; size <= 5; size++)
        {
            old.SetValue("unlockedSize", size.ToString(), true);
            KRnDUpgrade levels = KRnDUpgrade.createFromConfigNode(old);
            KRnDUpgrade restored = KRnDUpgrade.createFromConfigNode(levels.createConfigNode("lab"));
            Equal(size - 1, restored.GetLevel(KRnDUpgrade.PART_SIZE), "preview size unlock migrates");
            Equal(2, restored.GetLevel(KRnDUpgrade.JOINT_STIFFNESS), "preview stiffness level migrates");
            Equal(3, restored.GetLevel("labDataCapacity"), "lab research survives migration");
        }
    }

    private static void ResearchTracksRoundTrip()
    {
        var old = new ConfigNode("tank");
        old.AddValue(KRnDUpgrade.DRY_MASS, "3");
        old.AddValue("unlockedSize", "3");
        KRnDUpgrade research = KRnDUpgrade.LoadResearch(old);
        Equal(3, research.GetResearchLevel(KRnDUpgrade.DRY_MASS, 1), "legacy research stays at 1x");
        Equal(0, research.GetResearchLevel(KRnDUpgrade.DRY_MASS, 2), "new sizes start unresearched");
        Equal(2, research.GetResearchLevel(KRnDUpgrade.PART_SIZE, 2), "size unlocks are shared");
        research.SetResearchLevel(KRnDUpgrade.DRY_MASS, 2, 1);
        research.SetResearchLevel(KRnDUpgrade.FUEL_CAPACITY, 3, 2);
        var clone = research.clone();
        clone.SetResearchLevel(KRnDUpgrade.DRY_MASS, 2, 4);
        Equal(1, research.GetResearchLevel(KRnDUpgrade.DRY_MASS, 2), "size track clones independently");
        var restored = KRnDUpgrade.LoadResearch(research.createConfigNode("tank"));
        Equal(3, restored.GetResearchLevel(KRnDUpgrade.DRY_MASS, 1), "1x research round trip");
        Equal(1, restored.GetResearchLevel(KRnDUpgrade.DRY_MASS, 2), "2x research round trip");
        Equal(2, restored.GetResearchLevel(KRnDUpgrade.FUEL_CAPACITY, 3), "3x research round trip");
        Equal(0, restored.GetResearchLevel(KRnDUpgrade.DRY_MASS, 3), "research stays isolated");
        Equal(2, restored.GetResearchLevel(KRnDUpgrade.PART_SIZE, 3), "shared unlock round trip");
    }

    private static void UnknownIdRoundTrip()
    {
        ConfigNode node = new ConfigNode("futurePart");
        ConfigNode unknown = node.AddNode("UPGRADE");
        unknown.AddValue("id", "futureAdapterUpgrade");
        unknown.AddValue("level", "4");
        KRnDUpgrade levels = KRnDUpgrade.createFromConfigNode(node);
        Equal(4, levels.GetLevel("futureAdapterUpgrade"), "unknown ID retained on load");
        KRnDUpgrade restored = KRnDUpgrade.createFromConfigNode(levels.createConfigNode("futurePart"));
        Equal(4, restored.GetLevel("futureAdapterUpgrade"), "unknown ID survives save round trip");
    }

    private static void CloneAndCaseBehavior()
    {
        var levels = new KRnDUpgrade();
        levels.SetLevel("TransmissionRate", 2);
        Equal(2, levels.GetLevel("transmissionrate"), "level lookup is case-insensitive");
        KRnDUpgrade clone = levels.clone();
        clone.SetLevel("TransmissionRate", 3);
        Equal(2, levels.GetLevel("TransmissionRate"), "clone is independent");
        Equal(3, clone.GetLevel("TransmissionRate"), "clone receives update");
    }

    private static ConfigNode DefinitionNode(string id, string adapter)
    {
        ConfigNode node = new ConfigNode("KRND_UPGRADE");
        node.AddValue("id", id);
        node.AddValue("displayName", "Test Upgrade");
        node.AddValue("adapter", adapter);
        node.AddValue("improvement", "0.1");
        return node;
    }

    private static void True(bool value, string name)
    {
        if (value) return;
        Console.Error.WriteLine(name + ": expected true");
        failures++;
    }

    private static void False(bool value, string name) { True(!value, name); }

    private static void Equal(int expected, int actual, string name)
    {
        if (expected == actual) return;
        Console.Error.WriteLine(name + ": expected " + expected + ", got " + actual);
        failures++;
    }

    private static void Equal(double expected, double actual, string name)
    {
        if (Math.Abs(expected - actual) <= 0.000001d) return;
        Console.Error.WriteLine(name + ": expected " + expected + ", got " + actual);
        failures++;
    }

    private static void Equal(UpgradeDirection expected, UpgradeDirection actual, string name)
    {
        if (expected == actual) return;
        Console.Error.WriteLine(name + ": expected " + expected + ", got " + actual);
        failures++;
    }
}
