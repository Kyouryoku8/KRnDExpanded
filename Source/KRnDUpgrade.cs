using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace KRnD
{
    /// <summary>Case-insensitive, forward-compatible upgrade-level storage for one part type.</summary>
    public class KRnDUpgrade
    {
        public const string JOINT_STIFFNESS = "jointStiffness";
        public const string PART_SIZE = "partSize";
        public const string ISP_VAC = "ispVac";
        public const string ISP_ATM = "ispAtm";
        public const string DRY_MASS = "dryMass";
        public const string FUEL_FLOW = "fuelFlow";
        public const string TORQUE = "torque";
        public const string CHARGE_RATE = "chargeRate";
        public const string CRASH_TOLERANCE = "crashTolerance";
        public const string BATTERY_CHARGE = "batteryCharge";
        public const string GENERATOR_EFFICIENCY = "generatorEfficiency";
        public const string CONVERTER_EFFICIENCY = "converterEfficiency";
        public const string PARACHUTE_STRENGTH = "parachuteStrength";
        public const string MAX_TEMPERATURE = "maxTemperature";
        public const string FUEL_CAPACITY = "fuelCapacity";
        public const string DRILL_EFFICIENCY = "harvester";
        public const string RADIATOR_EFFICIENCY = "radiatorEfficiency";

        private static readonly string[] LegacyIds =
        {
            ISP_VAC, ISP_ATM, DRY_MASS, FUEL_FLOW, TORQUE, CHARGE_RATE,
            CRASH_TOLERANCE, BATTERY_CHARGE, GENERATOR_EFFICIENCY,
            CONVERTER_EFFICIENCY, PARACHUTE_STRENGTH, MAX_TEMPERATURE,
            FUEL_CAPACITY, DRILL_EFFICIENCY, RADIATOR_EFFICIENCY, JOINT_STIFFNESS
        };

        private readonly Dictionary<string, int> upgradeLevels = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        private readonly Dictionary<int, KRnDUpgrade> sizeResearch = new Dictionary<int, KRnDUpgrade>();

        public KRnDUpgrade ForSize(int size)
        {
            if (size <= 1) return this;
            KRnDUpgrade research;
            return sizeResearch.TryGetValue(size, out research) ? research : new KRnDUpgrade();
        }

        public int GetResearchLevel(string id, int size)
        {
            return ForSize(String.Equals(id, PART_SIZE, StringComparison.OrdinalIgnoreCase) ? 1 : size).GetLevel(id);
        }

        public void SetResearchLevel(string id, int size, int level)
        {
            if (String.Equals(id, PART_SIZE, StringComparison.OrdinalIgnoreCase) || size <= 1)
            {
                SetLevel(id, level);
                return;
            }
            KRnDUpgrade research;
            if (!sizeResearch.TryGetValue(size, out research))
                sizeResearch[size] = research = new KRnDUpgrade();
            research.SetLevel(id, level);
        }

        public IDictionary<string, int> UpgradeLevels { get { return upgradeLevels; } }

        // Source-compatible accessors for integrations compiled against the legacy model.
        public int ispVac { get { return GetLevel(ISP_VAC); } set { SetLevel(ISP_VAC, value); } }
        public int ispAtm { get { return GetLevel(ISP_ATM); } set { SetLevel(ISP_ATM, value); } }
        public int dryMass { get { return GetLevel(DRY_MASS); } set { SetLevel(DRY_MASS, value); } }
        public int fuelFlow { get { return GetLevel(FUEL_FLOW); } set { SetLevel(FUEL_FLOW, value); } }
        public int torque { get { return GetLevel(TORQUE); } set { SetLevel(TORQUE, value); } }
        public int chargeRate { get { return GetLevel(CHARGE_RATE); } set { SetLevel(CHARGE_RATE, value); } }
        public int crashTolerance { get { return GetLevel(CRASH_TOLERANCE); } set { SetLevel(CRASH_TOLERANCE, value); } }
        public int batteryCharge { get { return GetLevel(BATTERY_CHARGE); } set { SetLevel(BATTERY_CHARGE, value); } }
        public int generatorEfficiency { get { return GetLevel(GENERATOR_EFFICIENCY); } set { SetLevel(GENERATOR_EFFICIENCY, value); } }
        public int converterEfficiency { get { return GetLevel(CONVERTER_EFFICIENCY); } set { SetLevel(CONVERTER_EFFICIENCY, value); } }
        public int parachuteStrength { get { return GetLevel(PARACHUTE_STRENGTH); } set { SetLevel(PARACHUTE_STRENGTH, value); } }
        public int maxTemperature { get { return GetLevel(MAX_TEMPERATURE); } set { SetLevel(MAX_TEMPERATURE, value); } }
        public int fuelCapacity { get { return GetLevel(FUEL_CAPACITY); } set { SetLevel(FUEL_CAPACITY, value); } }
        public int harvester { get { return GetLevel(DRILL_EFFICIENCY); } set { SetLevel(DRILL_EFFICIENCY, value); } }
        public int radiatorEfficiency { get { return GetLevel(RADIATOR_EFFICIENCY); } set { SetLevel(RADIATOR_EFFICIENCY, value); } }

        public int GetLevel(string id)
        {
            if (String.IsNullOrEmpty(id)) return 0;
            int value;
            return upgradeLevels.TryGetValue(id, out value) ? Math.Max(0, value) : 0;
        }

        public void SetLevel(string id, int level)
        {
            if (String.IsNullOrEmpty(id)) return;
            string canonical = UpgradeRegistry.Instance.CanonicalizeId(id);
            upgradeLevels[canonical] = Math.Max(0, level);
        }

        public int Increment(string id)
        {
            int next = GetLevel(id) + 1;
            SetLevel(id, next);
            return next;
        }

        public void MergeFrom(KRnDUpgrade other)
        {
            if (other == null) return;
            foreach (KeyValuePair<string, int> item in other.upgradeLevels) SetLevel(item.Key, item.Value);
            foreach (var track in other.sizeResearch)
                foreach (var item in track.Value.upgradeLevels)
                    SetResearchLevel(item.Key, track.Key, item.Value);
        }

        public override string ToString()
        {
            return "KRnDUpgrade(" + String.Join(",", upgradeLevels.OrderBy(v => v.Key, StringComparer.OrdinalIgnoreCase)
                .Select(v => v.Key + ":" + v.Value).ToArray()) + ")";
        }

        public ConfigNode createConfigNode(string name)
        {
            ConfigNode node = new ConfigNode(name);
            AddUpgradeNodes(node);
            foreach (var track in sizeResearch.OrderBy(track => track.Key))
            {
                ConfigNode sizeNode = node.AddNode("SIZE_RESEARCH");
                sizeNode.AddValue("size", track.Key.ToString(CultureInfo.InvariantCulture));
                track.Value.AddUpgradeNodes(sizeNode);
            }
            return node;
        }

        public void AddUpgradeNodes(ConfigNode node)
        {
            if (node == null) return;
            foreach (KeyValuePair<string, int> item in upgradeLevels.OrderBy(v => v.Key, StringComparer.OrdinalIgnoreCase))
            {
                if (item.Value <= 0) continue;
                ConfigNode levelNode = node.AddNode("UPGRADE");
                levelNode.AddValue("id", UpgradeRegistry.Instance.CanonicalizeId(item.Key));
                levelNode.AddValue("level", item.Value.ToString(CultureInfo.InvariantCulture));
            }
        }

        public static KRnDUpgrade createFromConfigNode(ConfigNode node)
        {
            var upgrade = new KRnDUpgrade();
            if (node == null) return upgrade;

            // Old scenario saves used one value per category directly on the part node.
            foreach (string legacyId in LegacyIds)
            {
                int level;
                if (node.HasValue(legacyId) && Int32.TryParse(node.GetValue(legacyId), NumberStyles.Integer,
                    CultureInfo.InvariantCulture, out level)) upgrade.SetLevel(legacyId, level);
            }

            int unlockedSize;
            if (Int32.TryParse(node.GetValue("unlockedSize"), out unlockedSize) && unlockedSize > 1)
                upgrade.SetLevel(PART_SIZE, Math.Min(KRnDModule.MaxPartSize, unlockedSize) - 1);

            // New nodes win if a migrated save temporarily contains both formats.
            foreach (ConfigNode levelNode in node.GetNodes("UPGRADE"))
            {
                string id = levelNode.GetValue("id");
                int level;
                if (String.IsNullOrEmpty(id) || !Int32.TryParse(levelNode.GetValue("level"), NumberStyles.Integer,
                    CultureInfo.InvariantCulture, out level))
                {
                    Log.Error("[KRnD] Ignoring malformed UPGRADE node under '" + node.name + "'.");
                    continue;
                }
                upgrade.SetLevel(id, level);
                UpgradeDefinition definition;
                if (!UpgradeRegistry.Instance.TryGetDefinition(id, out definition))
                    Log.Warning("[KRnD] Retaining unknown saved upgrade ID '" + id + "' for part '" + node.name + "'.");
            }
            return upgrade;
        }

        public static KRnDUpgrade LoadResearch(ConfigNode node)
        {
            KRnDUpgrade research = createFromConfigNode(node);
            foreach (ConfigNode track in node.GetNodes("SIZE_RESEARCH"))
            {
                int size;
                if (!Int32.TryParse(track.GetValue("size"), out size) || size < 2 || size > KRnDModule.MaxPartSize)
                    continue;
                foreach (var item in createFromConfigNode(track).upgradeLevels)
                    if (!String.Equals(item.Key, PART_SIZE, StringComparison.OrdinalIgnoreCase)) research.SetResearchLevel(item.Key, size, item.Value);
            }
            return research;
        }

        public KRnDUpgrade clone()
        {
            var copy = new KRnDUpgrade();
            copy.MergeFrom(this);
            return copy;
        }
    }
}
