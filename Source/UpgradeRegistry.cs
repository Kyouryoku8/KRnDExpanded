using System;
using System.Collections.Generic;
using System.Linq;

namespace KRnD
{
    /// <summary>Central catalog for validated definitions, adapters, ordering, and legacy IDs.</summary>
    public sealed class UpgradeRegistry
    {
        private static readonly UpgradeRegistry instance = new UpgradeRegistry();
        private readonly Dictionary<string, IUpgradeAdapter> adapters = new Dictionary<string, IUpgradeAdapter>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, UpgradeDefinition> definitions = new Dictionary<string, UpgradeDefinition>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, string> legacyIds = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, Action<UpgradeDefinition, KRnDModule>> legacyOverrides = new Dictionary<string, Action<UpgradeDefinition, KRnDModule>>(StringComparer.OrdinalIgnoreCase);
        private List<UpgradeDefinition> orderedDefinitions = new List<UpgradeDefinition>();
        private bool initialized;

        public static UpgradeRegistry Instance { get { return instance; } }

        private UpgradeRegistry()
        {
            legacyIds["fuelPressure"] = KRnDUpgrade.FUEL_CAPACITY;
            legacyIds["drillEfficiency"] = KRnDUpgrade.DRILL_EFFICIENCY;
            legacyIds["antennaPower"] = "antennaRange";
            RegisterLegacyOverrides();
        }

        /// <summary>Registers an adapter before definitions are loaded.</summary>
        public bool RegisterAdapter(IUpgradeAdapter adapter)
        {
            if (adapter == null || String.IsNullOrEmpty(adapter.Id))
            {
                Log.Error("[KRnD] Refused to register an adapter with no ID.");
                return false;
            }
            if (adapters.ContainsKey(adapter.Id))
            {
                Log.Error("[KRnD] Duplicate adapter ID '" + adapter.Id + "'.");
                return false;
            }
            adapters.Add(adapter.Id, adapter);
            return true;
        }

        public void Initialize()
        {
            if (initialized) return;
            if (GameDatabase.Instance == null)
            {
                Log.Error("[KRnD] Upgrade registry initialization deferred because GameDatabase is not ready.");
                return;
            }
            StockAdapterCatalog.RegisterAll(this);
            LoadDefinitions();
            initialized = true;
        }

        public IEnumerable<UpgradeDefinition> Definitions
        {
            get { return orderedDefinitions; }
        }

        public bool TryGetDefinition(string id, out UpgradeDefinition definition)
        {
            if (String.IsNullOrEmpty(id))
            {
                definition = null;
                return false;
            }
            return definitions.TryGetValue(CanonicalizeId(id), out definition);
        }

        public bool TryGetAdapter(string id, out IUpgradeAdapter adapter)
        {
            return adapters.TryGetValue(id ?? "", out adapter);
        }

        public string CanonicalizeId(string id)
        {
            if (String.IsNullOrEmpty(id)) return id;
            string trimmed = id.Trim();
            string migrated;
            if (legacyIds.TryGetValue(trimmed, out migrated)) trimmed = migrated;
            UpgradeDefinition definition;
            return definitions.TryGetValue(trimmed, out definition) ? definition.Id : trimmed;
        }

        public UpgradeDefinition ResolveDefinition(Part part, UpgradeDefinition definition)
        {
            if (part == null || definition == null) return definition;
            Action<UpgradeDefinition, KRnDModule> apply;
            if (!legacyOverrides.TryGetValue(definition.Id, out apply)) return definition;
            KRnDModule module = KRnD.getKRnDModule(part);
            if (module == null) return definition;
            UpgradeDefinition resolved = definition.Clone();
            apply(resolved, module);
            return resolved;
        }

        public List<UpgradeDefinition> GetApplicableDefinitions(Part part)
        {
            var result = new List<UpgradeDefinition>();
            if (part == null) return result;
            foreach (UpgradeDefinition stored in orderedDefinitions)
            {
                if (!stored.Enabled) continue;
                UpgradeDefinition definition = ResolveDefinition(part, stored);
                IUpgradeAdapter adapter;
                if (!adapters.TryGetValue(definition.AdapterId, out adapter)) continue;
                try
                {
                    if (adapter.IsApplicable(part, definition)) result.Add(definition);
                }
                catch (Exception ex)
                {
                    Log.Error("[KRnD] Applicability failed for part '" + part.name + "', upgrade '" + definition.Id + "', adapter '" + adapter.Id + "': " + ex);
                }
            }
            return result;
        }

        public Dictionary<string, UpgradeSnapshot> CaptureSnapshots(Part part)
        {
            var snapshots = new Dictionary<string, UpgradeSnapshot>(StringComparer.OrdinalIgnoreCase);
            if (part == null) return snapshots;
            foreach (UpgradeDefinition definition in orderedDefinitions)
            {
                IUpgradeAdapter adapter;
                if (!adapters.TryGetValue(definition.AdapterId, out adapter)) continue;
                try
                {
                    if (!adapter.IsApplicable(part, definition)) continue;
                    UpgradeSnapshot snapshot = adapter.CaptureBaseValues(part, definition);
                    if (snapshot == null) continue;
                    SetStockCostBasis(definition.Id, snapshot);
                    snapshots[definition.Id] = snapshot;
                }
                catch (Exception ex)
                {
                    Log.Error("[KRnD] Snapshot capture failed for part '" + part.name + "', upgrade '" + definition.Id + "', adapter '" + adapter.Id + "': " + ex);
                }
            }
            return snapshots;
        }

        private static void SetStockCostBasis(string id, UpgradeSnapshot snapshot)
        {
            switch (id)
            {
                case "transmissionRate":
                    snapshot.CostBasis = snapshot.Scalars.Values.Where(v => v > 0d).Select(v => 1d / v)
                        .DefaultIfEmpty(1d).Max();
                    break;
                case "labDataCapacity":
                case "labScienceCapacity":
                case "labProcessingRate":
                case "labPowerEfficiency":
                case "radiatorEfficiency":
                case "alternatorOutput":
                case "antennaRange":
                    snapshot.CostBasis = snapshot.Scalars.Values.DefaultIfEmpty(1d).Max();
                    break;
                case "jointStrength":
                    double force;
                    if (snapshot.Scalars.TryGetValue("breakingForce", out force)) snapshot.CostBasis = force;
                    break;
            }
        }

        public int GetScienceCost(Part part, UpgradeDefinition definition, int nextLevel, UpgradeSnapshot snapshot)
        {
            definition = ResolveDefinition(part, definition);
            double ratio = definition.CostReference > 0d && snapshot != null
                ? snapshot.CostBasis / definition.CostReference : 1d;
            int exponent = definition.Id == KRnDUpgrade.PART_SIZE ? 0 : definition.CostSizeExponent;
            int baseCost = UpgradeMath.ScaleScienceBaseCost(definition.BaseScienceCost,
                KRnDModule.SizeFactor(part, exponent), ratio);
            return UpgradeMath.CalculateScienceCost(baseCost, definition.CostScale, nextLevel);
        }

        private void LoadDefinitions()
        {
            definitions.Clear();
            ConfigNode[] nodes = GameDatabase.Instance == null ? new ConfigNode[0] : GameDatabase.Instance.GetConfigNodes("KRND_UPGRADE");
            foreach (ConfigNode node in nodes)
            {
                UpgradeDefinition definition;
                string error;
                if (!UpgradeDefinition.TryParse(node, out definition, out error))
                {
                    Log.Error("[KRnD] Skipping invalid KRND_UPGRADE: " + error + ".");
                    continue;
                }

                IUpgradeAdapter adapter;
                if (!adapters.TryGetValue(definition.AdapterId, out adapter))
                {
                    Log.Error("[KRnD] Skipping upgrade '" + definition.Id + "': unknown adapter '" + definition.AdapterId + "'.");
                    continue;
                }

                if (definitions.ContainsKey(definition.Id))
                {
                    if (!definition.IsOverride)
                    {
                        Log.Error("[KRnD] Duplicate upgrade ID '" + definition.Id + "'; add override = true to replace it.");
                        continue;
                    }
                    Log.Detail("[KRnD] Overriding upgrade definition '" + definition.Id + "'.");
                }
                definitions[definition.Id] = definition;
            }

            orderedDefinitions = definitions.Values
                .OrderBy(d => d.Category, StringComparer.OrdinalIgnoreCase)
                .ThenBy(d => d.DisplayOrder)
                .ThenBy(d => d.DisplayName, StringComparer.OrdinalIgnoreCase)
                .ToList();
            Log.Detail("[KRnD] Loaded " + orderedDefinitions.Count + " validated upgrade definitions and " + adapters.Count + " adapters.");
        }

        private static void SetLegacy(UpgradeDefinition definition, int baseCost, float costScale, float costReference,
            float improvement, float improvementScale)
        {
            definition.SetBalance(baseCost, costScale, costReference, Math.Abs(improvement), improvementScale,
                improvement < 0f ? UpgradeDirection.Decrease : UpgradeDirection.Increase);
        }

        private void RegisterLegacyOverrides()
        {
            legacyOverrides[KRnDUpgrade.JOINT_STIFFNESS] = (d, m) => SetLegacy(d, m.jointStiffness_scienceCost, m.jointStiffness_costScale, (float)d.CostReference, m.jointStiffness_improvement, m.jointStiffness_improvementScale);
            legacyOverrides[KRnDUpgrade.PART_SIZE] = (d, m) => SetLegacy(d, m.partSize_scienceCost, m.partSize_costScale, 0f, 1f, 1f);
            legacyOverrides[KRnDUpgrade.ISP_VAC] = (d, m) => SetLegacy(d, m.ispVac_scienceCost, m.ispVac_costScale, 0f, m.ispVac_improvement, m.ispVac_improvementScale);
            legacyOverrides[KRnDUpgrade.ISP_ATM] = (d, m) => SetLegacy(d, m.ispAtm_scienceCost, m.ispAtm_costScale, 0f, m.ispAtm_improvement, m.ispAtm_improvementScale);
            legacyOverrides[KRnDUpgrade.DRY_MASS] = (d, m) => SetLegacy(d, m.dryMass_scienceCost, m.dryMass_costScale, m.dryMass_costScaleReference, m.dryMass_improvement, m.dryMass_improvementScale);
            legacyOverrides[KRnDUpgrade.FUEL_FLOW] = (d, m) => SetLegacy(d, m.fuelFlow_scienceCost, m.fuelFlow_costScale, 0f, m.fuelFlow_improvement, m.fuelFlow_improvementScale);
            legacyOverrides[KRnDUpgrade.TORQUE] = (d, m) => SetLegacy(d, m.torque_scienceCost, m.torque_costScale, 0f, m.torque_improvement, m.torque_improvementScale);
            legacyOverrides[KRnDUpgrade.CHARGE_RATE] = (d, m) => SetLegacy(d, m.chargeRate_scienceCost, m.chargeRate_costScale, 0f, m.chargeRate_improvement, m.chargeRate_improvementScale);
            legacyOverrides[KRnDUpgrade.CRASH_TOLERANCE] = (d, m) => SetLegacy(d, m.crashTolerance_scienceCost, m.crashTolerance_costScale, 0f, m.crashTolerance_improvement, m.crashTolerance_improvementScale);
            legacyOverrides[KRnDUpgrade.BATTERY_CHARGE] = (d, m) => SetLegacy(d, m.batteryCharge_scienceCost, m.batteryCharge_costScale, m.batteryCharge_costScaleReference, m.batteryCharge_improvement, m.batteryCharge_improvementScale);
            legacyOverrides[KRnDUpgrade.GENERATOR_EFFICIENCY] = (d, m) => SetLegacy(d, m.generatorEfficiency_scienceCost, m.generatorEfficiency_costScale, 0f, m.generatorEfficiency_improvement, m.generatorEfficiency_improvementScale);
            legacyOverrides[KRnDUpgrade.CONVERTER_EFFICIENCY] = (d, m) => SetLegacy(d, m.converterEfficiency_scienceCost, m.converterEfficiency_costScale, 0f, m.converterEfficiency_improvement, m.converterEfficiency_improvementScale);
            legacyOverrides[KRnDUpgrade.PARACHUTE_STRENGTH] = (d, m) => SetLegacy(d, m.parachuteStrength_scienceCost, m.parachuteStrength_costScale, 0f, m.parachuteStrength_improvement, m.parachuteStrength_improvementScale);
            legacyOverrides[KRnDUpgrade.MAX_TEMPERATURE] = (d, m) => SetLegacy(d, m.maxTemperature_scienceCost, m.maxTemperature_costScale, 0f, m.maxTemperature_improvement, m.maxTemperature_improvementScale);
            legacyOverrides[KRnDUpgrade.FUEL_CAPACITY] = (d, m) => SetLegacy(d, m.fuelCapacity_scienceCost, m.fuelCapacity_costScale, m.fuelCapacity_costScaleReference, m.fuelCapacity_improvement, m.fuelCapacity_improvementScale);
            legacyOverrides[KRnDUpgrade.DRILL_EFFICIENCY] = (d, m) => SetLegacy(d, m.harvester_scienceCost, m.harvester_costScale, 0f, m.harvester_improvement, m.harvester_improvementScale);
            legacyOverrides[KRnDUpgrade.RADIATOR_EFFICIENCY] = (d, m) => SetLegacy(d, m.radiatorEfficiency_scienceCost, m.radiatorEfficiency_costScale, (float)d.CostReference, m.radiatorEfficiency_improvement, m.radiatorEfficiency_improvementScale);
        }
    }
}
