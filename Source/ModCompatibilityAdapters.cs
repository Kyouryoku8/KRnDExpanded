using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;

namespace KRnD
{
    internal static class ModCompatibilityAdapterCatalog
    {
        internal static readonly string[] RemoteTechAntennaTypes =
        {
            "RemoteTech.Modules.ModuleRTAntenna",
            "RemoteTech.Modules.ModuleRTAntennaPassive"
        };

        internal static readonly string[] ScanSatTypes =
        {
            "SCANsat.SCAN_PartModules.SCANsat"
        };

        public static IUpgradeAdapter RemoteTechRange()
        {
            return new OptionalModuleScalarAdapter("remoteTechAntennaRange", RemoteTechAntennaTypes,
                new[] { "Mode0OmniRange", "Mode1OmniRange", "Mode0DishRange", "Mode1DishRange", "OmniRange" });
        }

        public static IUpgradeAdapter RemoteTechPacketInterval()
        {
            return new RemoteTechPacketAdapter("remoteTechPacketInterval", "RTPacketInterval", "PacketInterval");
        }

        public static IUpgradeAdapter RemoteTechPacketCost()
        {
            return new RemoteTechPacketAdapter("remoteTechPacketCost", "RTPacketResourceCost", "PacketResourceCost");
        }

        public static IUpgradeAdapter RealChutePressure()
        {
            return new RealChuteParachuteAdapter("realChutePressure", RealChuteUpgradeMode.MinimumPressure);
        }

        public static IUpgradeAdapter RealChuteDeploymentTime()
        {
            return new RealChuteParachuteAdapter("realChuteDeploymentTime", RealChuteUpgradeMode.DeploymentTime);
        }

        public static void RegisterAll(UpgradeRegistry registry)
        {
            registry.RegisterAdapter(new RemoteTechEnergyAdapter("remoteTechOperatingEfficiency"));
            registry.RegisterAdapter(new OptionalModuleScalarAdapter("remoteTechDishBeamWidth", RemoteTechAntennaTypes,
                new[] { "DishAngle" }, true, true));
            registry.RegisterAdapter(new OptionalModuleScalarAdapter("remoteTechDeploymentStrength", RemoteTechAntennaTypes,
                new[] { "MaxQ" }));

            registry.RegisterAdapter(new OptionalModuleScalarAdapter("scanSatFieldOfView", ScanSatTypes,
                new[] { "fov" }));
            registry.RegisterAdapter(new ScanSatPowerAdapter("scanSatPowerEfficiency"));
            registry.RegisterAdapter(new ScanSatAltitudeAdapter("scanSatAltitudeEnvelope"));
        }
    }

    internal static class OptionalModReflection
    {
        private const BindingFlags InstanceFlags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        public static bool ModuleMatches(PartModule module, string[] typeNames)
        {
            if (module == null || typeNames == null) return false;
            for (Type type = module.GetType(); type != null; type = type.BaseType)
            {
                for (int i = 0; i < typeNames.Length; i++)
                    if (String.Equals(type.FullName, typeNames[i], StringComparison.Ordinal)) return true;
            }
            return false;
        }

        public static IEnumerable<KeyValuePair<int, PartModule>> Modules(Part part, string[] typeNames)
        {
            if (part == null || part.Modules == null) yield break;
            for (int i = 0; i < part.Modules.Count; i++)
            {
                PartModule module = part.Modules[i];
                if (ModuleMatches(module, typeNames)) yield return new KeyValuePair<int, PartModule>(i, module);
            }
        }

        public static bool TryGetDouble(object target, string name, out double value)
        {
            value = 0d;
            object raw;
            if (!TryGetValue(target, name, out raw) || raw == null) return false;
            try
            {
                value = Convert.ToDouble(raw, CultureInfo.InvariantCulture);
                return IsFinite(value);
            }
            catch (Exception)
            {
                return false;
            }
        }

        public static bool TrySetDouble(object target, string name, double value)
        {
            if (target == null || !IsFinite(value)) return false;
            FieldInfo field = FindField(target.GetType(), name);
            if (field != null)
            {
                try
                {
                    field.SetValue(target, Convert.ChangeType(value, field.FieldType, CultureInfo.InvariantCulture));
                    return true;
                }
                catch (Exception exception)
                {
                    Log.Warning("[KRnD] Could not set optional-mod field '" + target.GetType().FullName + "." + name +
                        "' to " + value.ToString("R", CultureInfo.InvariantCulture) + ": " + exception.Message);
                    return false;
                }
            }

            PropertyInfo property = FindProperty(target.GetType(), name);
            if (property == null || !property.CanWrite) return false;
            try
            {
                property.SetValue(target, Convert.ChangeType(value, property.PropertyType, CultureInfo.InvariantCulture), null);
                return true;
            }
            catch (Exception exception)
            {
                Log.Warning("[KRnD] Could not set optional-mod property '" + target.GetType().FullName + "." + name +
                    "' to " + value.ToString("R", CultureInfo.InvariantCulture) + ": " + exception.Message);
                return false;
            }
        }

        public static bool TryGetValue(object target, string name, out object value)
        {
            value = null;
            if (target == null) return false;
            FieldInfo field = FindField(target.GetType(), name);
            if (field != null)
            {
                try
                {
                    value = field.GetValue(target);
                    return true;
                }
                catch (Exception)
                {
                    return false;
                }
            }

            PropertyInfo property = FindProperty(target.GetType(), name);
            if (property == null || !property.CanRead) return false;
            try
            {
                value = property.GetValue(target, null);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        public static IList GetList(object target, string name)
        {
            object value;
            return TryGetValue(target, name, out value) ? value as IList : null;
        }

        public static bool PositiveFinite(double value)
        {
            return value > 0d && IsFinite(value);
        }

        private static bool IsFinite(double value)
        {
            return !Double.IsNaN(value) && !Double.IsInfinity(value);
        }

        private static FieldInfo FindField(Type type, string name)
        {
            for (Type current = type; current != null; current = current.BaseType)
            {
                FieldInfo field = current.GetField(name, InstanceFlags | BindingFlags.DeclaredOnly);
                if (field != null) return field;
            }
            return null;
        }

        private static PropertyInfo FindProperty(Type type, string name)
        {
            for (Type current = type; current != null; current = current.BaseType)
            {
                PropertyInfo property = current.GetProperty(name, InstanceFlags | BindingFlags.DeclaredOnly);
                if (property != null) return property;
            }
            return null;
        }
    }

    internal sealed class OptionalModuleScalarAdapter : UpgradeAdapterBase
    {
        private readonly string[] moduleTypes;
        private readonly string[] fields;
        private readonly bool requireDish;
        private readonly bool synchronizeDishAngle;

        public OptionalModuleScalarAdapter(string id, string[] moduleTypes, string[] fields,
            bool requireDish = false, bool synchronizeDishAngle = false) : base(id)
        {
            this.moduleTypes = moduleTypes;
            this.fields = fields;
            this.requireDish = requireDish;
            this.synchronizeDishAngle = synchronizeDishAngle;
        }

        public override bool IsApplicable(Part part, UpgradeDefinition definition)
        {
            foreach (KeyValuePair<int, PartModule> slot in OptionalModReflection.Modules(part, moduleTypes))
            {
                if (requireDish && !HasDishRange(slot.Value)) continue;
                for (int i = 0; i < fields.Length; i++)
                {
                    double value;
                    if (OptionalModReflection.TryGetDouble(slot.Value, fields[i], out value) &&
                        OptionalModReflection.PositiveFinite(value)) return true;
                }
            }
            return false;
        }

        public override UpgradeSnapshot CaptureBaseValues(Part part, UpgradeDefinition definition)
        {
            var snapshot = new UpgradeSnapshot();
            foreach (KeyValuePair<int, PartModule> slot in OptionalModReflection.Modules(part, moduleTypes))
            {
                if (requireDish && !HasDishRange(slot.Value)) continue;
                for (int i = 0; i < fields.Length; i++)
                {
                    double value;
                    if (!OptionalModReflection.TryGetDouble(slot.Value, fields[i], out value) ||
                        !OptionalModReflection.PositiveFinite(value)) continue;
                    string key = Key(slot.Key, fields[i]);
                    snapshot.Scalars[key] = value;
                    snapshot.Metadata[key] = slot.Value.moduleName;
                }
            }
            return snapshot;
        }

        public override bool Apply(Part part, UpgradeDefinition definition, int level, UpgradeSnapshot snapshot)
        {
            if (snapshot == null) return false;
            bool applied = false;
            foreach (KeyValuePair<int, PartModule> slot in OptionalModReflection.Modules(part, moduleTypes))
            {
                for (int i = 0; i < fields.Length; i++)
                {
                    string key = Key(slot.Key, fields[i]);
                    double original;
                    if (!snapshot.Scalars.TryGetValue(key, out original) ||
                        !SnapshotModuleMatches(part, definition, slot.Value, snapshot, key)) continue;
                    double target = definition.CalculateValue(original, level);
                    if (!OptionalModReflection.TrySetDouble(slot.Value, fields[i], target)) continue;
                    if (synchronizeDishAngle && String.Equals(fields[i], "DishAngle", StringComparison.Ordinal))
                        OptionalModReflection.TrySetDouble(slot.Value, "RTDishCosAngle", ModCompatibilityMath.DishAngleCosine(target));
                    applied = true;
                }
            }
            return applied;
        }

        private static bool HasDishRange(PartModule module)
        {
            foreach (string field in new[] { "Mode0DishRange", "Mode1DishRange" })
            {
                double value;
                if (OptionalModReflection.TryGetDouble(module, field, out value) &&
                    OptionalModReflection.PositiveFinite(value)) return true;
            }
            return false;
        }

        private static string Key(int moduleIndex, string field)
        {
            return "module/" + moduleIndex + "/" + field;
        }
    }

    internal sealed class RemoteTechPacketAdapter : UpgradeAdapterBase
    {
        private readonly string sourceField;
        private readonly string transmitterField;

        public RemoteTechPacketAdapter(string id, string sourceField, string transmitterField) : base(id)
        {
            this.sourceField = sourceField;
            this.transmitterField = transmitterField;
        }

        public override bool IsApplicable(Part part, UpgradeDefinition definition)
        {
            foreach (KeyValuePair<int, PartModule> slot in OptionalModReflection.Modules(part,
                ModCompatibilityAdapterCatalog.RemoteTechAntennaTypes))
            {
                double value;
                if (OptionalModReflection.TryGetDouble(slot.Value, sourceField, out value) &&
                    OptionalModReflection.PositiveFinite(value)) return true;
            }
            return false;
        }

        public override UpgradeSnapshot CaptureBaseValues(Part part, UpgradeDefinition definition)
        {
            var snapshot = new UpgradeSnapshot();
            foreach (KeyValuePair<int, PartModule> slot in OptionalModReflection.Modules(part,
                ModCompatibilityAdapterCatalog.RemoteTechAntennaTypes))
            {
                double value;
                if (!OptionalModReflection.TryGetDouble(slot.Value, sourceField, out value) ||
                    !OptionalModReflection.PositiveFinite(value)) continue;
                string key = Key(slot.Key);
                snapshot.Scalars[key] = value;
                snapshot.Metadata[key] = slot.Value.moduleName;
            }
            return snapshot;
        }

        public override bool Apply(Part part, UpgradeDefinition definition, int level, UpgradeSnapshot snapshot)
        {
            if (snapshot == null) return false;
            bool applied = false;
            foreach (KeyValuePair<int, PartModule> slot in OptionalModReflection.Modules(part,
                ModCompatibilityAdapterCatalog.RemoteTechAntennaTypes))
            {
                string key = Key(slot.Key);
                double original;
                if (!snapshot.Scalars.TryGetValue(key, out original) ||
                    !SnapshotModuleMatches(part, definition, slot.Value, snapshot, key)) continue;
                double scale = sourceField == "RTPacketInterval" ? KRnDModule.SizeFactor(part, 2) : 1d;
                double target = definition.CalculateValue(original / scale, level);
                if (!OptionalModReflection.TrySetDouble(slot.Value, sourceField, target)) continue;
                SynchronizeTransmitter(slot.Value, target);
                applied = true;
            }
            return applied;
        }

        public override UpgradePreview CreatePreview(Part part, UpgradeDefinition definition, int currentLevel,
            int nextLevel, UpgradeSnapshot snapshot)
        {
            double scale = sourceField == "RTPacketInterval" ? KRnDModule.SizeFactor(part, 2) : 1d;
            if (scale == 1d || snapshot == null)
                return base.CreatePreview(part, definition, currentLevel, nextLevel, snapshot);
            var scaled = new UpgradeSnapshot();
            foreach (var value in snapshot.Scalars) scaled.Scalars[value.Key] = value.Value / scale;
            return base.CreatePreview(part, definition, currentLevel, nextLevel, scaled);
        }

        private void SynchronizeTransmitter(PartModule module, double target)
        {
            object transmitter;
            if (OptionalModReflection.TryGetValue(module, "mTransmitter", out transmitter) && transmitter != null)
                OptionalModReflection.TrySetDouble(transmitter, transmitterField, target);

            object rawConfig;
            ConfigNode config = OptionalModReflection.TryGetValue(module, "mTransmitterConfig", out rawConfig)
                ? rawConfig as ConfigNode : null;
            if (config != null)
                config.SetValue(transmitterField, target.ToString("R", CultureInfo.InvariantCulture), true);
        }

        private string Key(int moduleIndex)
        {
            return "module/" + moduleIndex + "/" + sourceField;
        }
    }

    internal sealed class RemoteTechEnergyAdapter : UpgradeAdapterBase
    {
        private static readonly string[] ActiveAntennaType = { "RemoteTech.Modules.ModuleRTAntenna" };

        public RemoteTechEnergyAdapter(string id) : base(id) { }

        public override bool IsApplicable(Part part, UpgradeDefinition definition)
        {
            foreach (KeyValuePair<int, PartModule> slot in OptionalModReflection.Modules(part, ActiveAntennaType))
            {
                double value;
                if (OptionalModReflection.TryGetDouble(slot.Value, "EnergyCost", out value) &&
                    OptionalModReflection.PositiveFinite(value)) return true;
            }
            return false;
        }

        public override UpgradeSnapshot CaptureBaseValues(Part part, UpgradeDefinition definition)
        {
            var snapshot = new UpgradeSnapshot();
            foreach (KeyValuePair<int, PartModule> slot in OptionalModReflection.Modules(part, ActiveAntennaType))
            {
                double energy;
                if (!OptionalModReflection.TryGetDouble(slot.Value, "EnergyCost", out energy) ||
                    !OptionalModReflection.PositiveFinite(energy)) continue;
                string fieldKey = EnergyKey(slot.Key);
                snapshot.Scalars[fieldKey] = energy;
                snapshot.Metadata[fieldKey] = slot.Value.moduleName;
                CaptureInputRates(slot.Key, slot.Value, snapshot);
            }
            return snapshot;
        }

        public override bool Apply(Part part, UpgradeDefinition definition, int level, UpgradeSnapshot snapshot)
        {
            if (snapshot == null) return false;
            bool applied = false;
            foreach (KeyValuePair<int, PartModule> slot in OptionalModReflection.Modules(part, ActiveAntennaType))
            {
                string fieldKey = EnergyKey(slot.Key);
                double original;
                if (!snapshot.Scalars.TryGetValue(fieldKey, out original) ||
                    !SnapshotModuleMatches(part, definition, slot.Value, snapshot, fieldKey)) continue;
                double target = definition.CalculateValue(original, level);
                if (!OptionalModReflection.TrySetDouble(slot.Value, "EnergyCost", target)) continue;
                ApplyInputRates(slot.Key, slot.Value, target / original, snapshot);
                applied = true;
            }
            return applied;
        }

        public override UpgradePreview CreatePreview(Part part, UpgradeDefinition definition, int currentLevel,
            int nextLevel, UpgradeSnapshot snapshot)
        {
            var energyOnly = new UpgradeSnapshot();
            if (snapshot != null)
            {
                foreach (KeyValuePair<string, double> item in snapshot.Scalars)
                    if (item.Key.EndsWith("/EnergyCost", StringComparison.Ordinal)) energyOnly.Scalars[item.Key] = item.Value;
            }
            return base.CreatePreview(part, definition, currentLevel, nextLevel, energyOnly);
        }

        private static void CaptureInputRates(int moduleIndex, PartModule module, UpgradeSnapshot snapshot)
        {
            if (module.resHandler == null || module.resHandler.inputResources == null) return;
            string resourceName = "ElectricCharge";
            object configuredName;
            if (OptionalModReflection.TryGetValue(module, "resourceName", out configuredName) && configuredName is string &&
                !String.IsNullOrEmpty((string)configuredName)) resourceName = (string)configuredName;
            for (int i = 0; i < module.resHandler.inputResources.Count; i++)
            {
                ModuleResource resource = module.resHandler.inputResources[i];
                if (resource == null || !String.Equals(resource.name, resourceName, StringComparison.OrdinalIgnoreCase) ||
                    !OptionalModReflection.PositiveFinite(resource.rate)) continue;
                snapshot.Scalars[ResourceKey(moduleIndex, i)] = resource.rate;
            }
        }

        private static void ApplyInputRates(int moduleIndex, PartModule module, double multiplier, UpgradeSnapshot snapshot)
        {
            if (module.resHandler == null || module.resHandler.inputResources == null) return;
            for (int i = 0; i < module.resHandler.inputResources.Count; i++)
            {
                double original;
                if (!snapshot.Scalars.TryGetValue(ResourceKey(moduleIndex, i), out original)) continue;
                ModuleResource resource = module.resHandler.inputResources[i];
                if (resource != null) resource.rate = original * multiplier;
            }
        }

        private static string EnergyKey(int moduleIndex) { return "module/" + moduleIndex + "/EnergyCost"; }
        private static string ResourceKey(int moduleIndex, int resourceIndex)
        {
            return "module/" + moduleIndex + "/input/" + resourceIndex + "/rate";
        }
    }

    internal sealed class ScanSatPowerAdapter : UpgradeAdapterBase
    {
        public ScanSatPowerAdapter(string id) : base(id) { }

        public override bool IsApplicable(Part part, UpgradeDefinition definition)
        {
            foreach (KeyValuePair<int, PartModule> slot in OptionalModReflection.Modules(part,
                ModCompatibilityAdapterCatalog.ScanSatTypes))
                if (HasElectricCharge(slot.Value)) return true;
            return false;
        }

        public override UpgradeSnapshot CaptureBaseValues(Part part, UpgradeDefinition definition)
        {
            var snapshot = new UpgradeSnapshot();
            foreach (KeyValuePair<int, PartModule> slot in OptionalModReflection.Modules(part,
                ModCompatibilityAdapterCatalog.ScanSatTypes))
            {
                if (slot.Value.resHandler == null || slot.Value.resHandler.inputResources == null) continue;
                for (int i = 0; i < slot.Value.resHandler.inputResources.Count; i++)
                {
                    ModuleResource resource = slot.Value.resHandler.inputResources[i];
                    if (!IsElectricCharge(resource)) continue;
                    string key = Key(slot.Key, i);
                    snapshot.Scalars[key] = resource.rate;
                    snapshot.Metadata[key] = slot.Value.moduleName;
                }
            }
            return snapshot;
        }

        public override bool Apply(Part part, UpgradeDefinition definition, int level, UpgradeSnapshot snapshot)
        {
            if (snapshot == null) return false;
            bool applied = false;
            foreach (KeyValuePair<int, PartModule> slot in OptionalModReflection.Modules(part,
                ModCompatibilityAdapterCatalog.ScanSatTypes))
            {
                if (slot.Value.resHandler == null || slot.Value.resHandler.inputResources == null) continue;
                for (int i = 0; i < slot.Value.resHandler.inputResources.Count; i++)
                {
                    string key = Key(slot.Key, i);
                    double original;
                    if (!snapshot.Scalars.TryGetValue(key, out original) ||
                        !SnapshotModuleMatches(part, definition, slot.Value, snapshot, key)) continue;
                    ModuleResource resource = slot.Value.resHandler.inputResources[i];
                    if (!IsElectricCharge(resource)) continue;
                    resource.rate = definition.CalculateValue(original, level);
                    applied = true;
                }
            }
            return applied;
        }

        private static bool HasElectricCharge(PartModule module)
        {
            if (module.resHandler == null || module.resHandler.inputResources == null) return false;
            for (int i = 0; i < module.resHandler.inputResources.Count; i++)
                if (IsElectricCharge(module.resHandler.inputResources[i])) return true;
            return false;
        }

        private static bool IsElectricCharge(ModuleResource resource)
        {
            return resource != null && String.Equals(resource.name, "ElectricCharge", StringComparison.OrdinalIgnoreCase) &&
                OptionalModReflection.PositiveFinite(resource.rate);
        }

        private static string Key(int moduleIndex, int resourceIndex)
        {
            return "module/" + moduleIndex + "/input/" + resourceIndex + "/rate";
        }
    }

    internal sealed class ScanSatAltitudeAdapter : UpgradeAdapterBase
    {
        public ScanSatAltitudeAdapter(string id) : base(id) { }

        public override bool IsApplicable(Part part, UpgradeDefinition definition)
        {
            foreach (KeyValuePair<int, PartModule> slot in OptionalModReflection.Modules(part,
                ModCompatibilityAdapterCatalog.ScanSatTypes))
            {
                double minimum, best, maximum;
                if (TryGetEnvelope(slot.Value, out minimum, out best, out maximum) && maximum > minimum) return true;
            }
            return false;
        }

        public override UpgradeSnapshot CaptureBaseValues(Part part, UpgradeDefinition definition)
        {
            var snapshot = new UpgradeSnapshot();
            foreach (KeyValuePair<int, PartModule> slot in OptionalModReflection.Modules(part,
                ModCompatibilityAdapterCatalog.ScanSatTypes))
            {
                double minimum, best, maximum;
                if (!TryGetEnvelope(slot.Value, out minimum, out best, out maximum) || maximum <= minimum) continue;
                foreach (KeyValuePair<string, double> item in new Dictionary<string, double>
                {
                    { "min_alt", minimum }, { "best_alt", best }, { "max_alt", maximum }
                })
                {
                    string key = Key(slot.Key, item.Key);
                    snapshot.Scalars[key] = item.Value;
                    snapshot.Metadata[key] = slot.Value.moduleName;
                }
            }
            return snapshot;
        }

        public override bool Apply(Part part, UpgradeDefinition definition, int level, UpgradeSnapshot snapshot)
        {
            if (snapshot == null) return false;
            bool applied = false;
            foreach (KeyValuePair<int, PartModule> slot in OptionalModReflection.Modules(part,
                ModCompatibilityAdapterCatalog.ScanSatTypes))
            {
                string minKey = Key(slot.Key, "min_alt");
                string bestKey = Key(slot.Key, "best_alt");
                string maxKey = Key(slot.Key, "max_alt");
                double minimum, best, maximum;
                if (!snapshot.Scalars.TryGetValue(minKey, out minimum) ||
                    !snapshot.Scalars.TryGetValue(bestKey, out best) ||
                    !snapshot.Scalars.TryGetValue(maxKey, out maximum) ||
                    !SnapshotModuleMatches(part, definition, slot.Value, snapshot, minKey)) continue;
                double targetMinimum, targetMaximum;
                ModCompatibilityMath.ExpandScanAltitudeEnvelope(minimum, best, maximum,
                    definition.GetMultiplier(level), out targetMinimum, out targetMaximum);
                bool minSet = OptionalModReflection.TrySetDouble(slot.Value, "min_alt", targetMinimum);
                bool maxSet = OptionalModReflection.TrySetDouble(slot.Value, "max_alt", targetMaximum);
                applied |= minSet && maxSet;
            }
            return applied;
        }

        public override UpgradePreview CreatePreview(Part part, UpgradeDefinition definition, int currentLevel,
            int nextLevel, UpgradeSnapshot snapshot)
        {
            if (snapshot == null) return base.CreatePreview(part, definition, currentLevel, nextLevel, snapshot);
            string current = FormatEnvelopes(definition, snapshot, currentLevel);
            string next = FormatEnvelopes(definition, snapshot, nextLevel);
            double gain = Math.Max(0d, definition.GetMultiplier(nextLevel) - 1d);
            string effect = "minimum " + (-Math.Min(0.5d, gain * 0.5d)).ToString("+0.##%;-0.##%;0%") +
                ", maximum " + gain.ToString("+0.##%;-0.##%;0%") + " from base";
            return new UpgradePreview(current, next, effect,
                !String.Equals(current, next, StringComparison.Ordinal));
        }

        private static bool TryGetEnvelope(PartModule module, out double minimum, out double best, out double maximum)
        {
            minimum = 0d;
            best = 0d;
            maximum = 0d;
            return OptionalModReflection.TryGetDouble(module, "min_alt", out minimum) && minimum >= 0d &&
                OptionalModReflection.TryGetDouble(module, "best_alt", out best) && best >= minimum &&
                OptionalModReflection.TryGetDouble(module, "max_alt", out maximum) && maximum >= best;
        }

        private static string FormatEnvelopes(UpgradeDefinition definition, UpgradeSnapshot snapshot, int level)
        {
            var values = new List<string>();
            foreach (KeyValuePair<string, double> item in snapshot.Scalars)
            {
                if (!item.Key.EndsWith("/best_alt", StringComparison.Ordinal)) continue;
                string prefix = item.Key.Substring(0, item.Key.Length - "best_alt".Length);
                double minimum, maximum;
                if (!snapshot.Scalars.TryGetValue(prefix + "min_alt", out minimum) ||
                    !snapshot.Scalars.TryGetValue(prefix + "max_alt", out maximum)) continue;
                double targetMinimum, targetMaximum;
                ModCompatibilityMath.ExpandScanAltitudeEnvelope(minimum, item.Value, maximum,
                    definition.GetMultiplier(level), out targetMinimum, out targetMaximum);
                values.Add(definition.FormatValue(targetMinimum) + " / " + definition.FormatValue(item.Value) +
                    " / " + definition.FormatValue(targetMaximum));
            }
            return values.Count == 0 ? "n/a" : String.Join("; ", values.ToArray());
        }

        private static string Key(int moduleIndex, string field)
        {
            return "module/" + moduleIndex + "/" + field;
        }
    }

    internal enum RealChuteUpgradeMode
    {
        MinimumPressure,
        DeploymentTime
    }

    internal sealed class RealChuteParachuteAdapter : UpgradeAdapterBase
    {
        private static readonly string[] ModuleTypes = { "RealChute.RealChuteModule" };
        private readonly RealChuteUpgradeMode mode;

        public RealChuteParachuteAdapter(string id, RealChuteUpgradeMode mode) : base(id)
        {
            this.mode = mode;
        }

        public override bool IsApplicable(Part part, UpgradeDefinition definition)
        {
            foreach (KeyValuePair<int, PartModule> slot in OptionalModReflection.Modules(part, ModuleTypes))
            {
                IList parachutes = OptionalModReflection.GetList(slot.Value, "parachutes");
                if (parachutes == null) continue;
                for (int i = 0; i < parachutes.Count; i++)
                    if (HasPositiveTarget(parachutes[i])) return true;
            }
            return false;
        }

        public override UpgradeSnapshot CaptureBaseValues(Part part, UpgradeDefinition definition)
        {
            var snapshot = new UpgradeSnapshot();
            foreach (KeyValuePair<int, PartModule> slot in OptionalModReflection.Modules(part, ModuleTypes))
            {
                IList parachutes = OptionalModReflection.GetList(slot.Value, "parachutes");
                if (parachutes == null) continue;
                for (int chuteIndex = 0; chuteIndex < parachutes.Count; chuteIndex++)
                {
                    foreach (string field in TargetFields())
                    {
                        double value;
                        if (!OptionalModReflection.TryGetDouble(parachutes[chuteIndex], field, out value) ||
                            !OptionalModReflection.PositiveFinite(value)) continue;
                        string key = Key(slot.Key, chuteIndex, field);
                        snapshot.Scalars[key] = value;
                        snapshot.Metadata[key] = slot.Value.moduleName;
                    }
                }
            }
            return snapshot;
        }

        public override bool Apply(Part part, UpgradeDefinition definition, int level, UpgradeSnapshot snapshot)
        {
            if (snapshot == null) return false;
            bool applied = false;
            foreach (KeyValuePair<int, PartModule> slot in OptionalModReflection.Modules(part, ModuleTypes))
            {
                IList parachutes = OptionalModReflection.GetList(slot.Value, "parachutes");
                if (parachutes == null) continue;
                for (int chuteIndex = 0; chuteIndex < parachutes.Count; chuteIndex++)
                {
                    foreach (string field in TargetFields())
                    {
                        string key = Key(slot.Key, chuteIndex, field);
                        double original;
                        if (!snapshot.Scalars.TryGetValue(key, out original) ||
                            !SnapshotModuleMatches(part, definition, slot.Value, snapshot, key)) continue;
                        double minimumDuration = definition.MinimumValue.HasValue ? definition.MinimumValue.Value : 0.1d;
                        double target = mode == RealChuteUpgradeMode.MinimumPressure
                            ? definition.CalculateValue(original, level)
                            : ModCompatibilityMath.InverseDuration(original, definition.GetMultiplier(level), minimumDuration);
                        applied |= OptionalModReflection.TrySetDouble(parachutes[chuteIndex], field, target);
                    }
                }
            }
            return applied;
        }

        public override UpgradePreview CreatePreview(Part part, UpgradeDefinition definition, int currentLevel,
            int nextLevel, UpgradeSnapshot snapshot)
        {
            if (mode == RealChuteUpgradeMode.MinimumPressure)
                return base.CreatePreview(part, definition, currentLevel, nextLevel, snapshot);
            if (snapshot == null || snapshot.Scalars.Count == 0)
                return base.CreatePreview(part, definition, currentLevel, nextLevel, snapshot);
            double currentMin = Double.MaxValue, currentMax = Double.MinValue;
            double nextMin = Double.MaxValue, nextMax = Double.MinValue;
            double minimumDuration = definition.MinimumValue.HasValue ? definition.MinimumValue.Value : 0.1d;
            foreach (double original in snapshot.Scalars.Values)
            {
                double current = ModCompatibilityMath.InverseDuration(original, definition.GetMultiplier(currentLevel), minimumDuration);
                double next = ModCompatibilityMath.InverseDuration(original, definition.GetMultiplier(nextLevel), minimumDuration);
                currentMin = Math.Min(currentMin, current); currentMax = Math.Max(currentMax, current);
                nextMin = Math.Min(nextMin, next); nextMax = Math.Max(nextMax, next);
            }
            string currentText = FormatSeconds(currentMin, currentMax);
            string nextText = FormatSeconds(nextMin, nextMax);
            double durationDelta = (1d / definition.GetMultiplier(nextLevel)) - 1d;
            return new UpgradePreview(currentText, nextText,
                "duration " + durationDelta.ToString("+0.##%;-0.##%;0%") + " from base",
                !String.Equals(currentText, nextText, StringComparison.Ordinal));
        }

        private bool HasPositiveTarget(object parachute)
        {
            foreach (string field in TargetFields())
            {
                double value;
                if (OptionalModReflection.TryGetDouble(parachute, field, out value) &&
                    OptionalModReflection.PositiveFinite(value)) return true;
            }
            return false;
        }

        private string[] TargetFields()
        {
            return mode == RealChuteUpgradeMode.MinimumPressure
                ? new[] { "minPressure" }
                : new[] { "preDeploymentSpeed", "deploymentSpeed" };
        }

        private static string FormatSeconds(double minimum, double maximum)
        {
            if (NearlyEqual(minimum, maximum)) return minimum.ToString("0.###", CultureInfo.InvariantCulture) + " s";
            return minimum.ToString("0.###", CultureInfo.InvariantCulture) + " - " +
                maximum.ToString("0.###", CultureInfo.InvariantCulture) + " s";
        }

        private static string Key(int moduleIndex, int chuteIndex, string field)
        {
            return "module/" + moduleIndex + "/chute/" + chuteIndex + "/" + field;
        }
    }
}
