using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace KRnD
{
    internal abstract class UpgradeAdapterBase : IUpgradeAdapter
    {
        private static readonly HashSet<string> snapshotWarnings = new HashSet<string>(StringComparer.Ordinal);
        public string Id { get; private set; }

        protected UpgradeAdapterBase(string id)
        {
            Id = id;
        }

        public abstract bool IsApplicable(Part part, UpgradeDefinition definition);
        public abstract UpgradeSnapshot CaptureBaseValues(Part part, UpgradeDefinition definition);
        public abstract bool Apply(Part part, UpgradeDefinition definition, int level, UpgradeSnapshot baseValues);

        public virtual UpgradePreview CreatePreview(Part part, UpgradeDefinition definition, int currentLevel, int nextLevel, UpgradeSnapshot snapshot)
        {
            if (snapshot == null || snapshot.Scalars.Count == 0)
                return new UpgradePreview("n/a", "n/a", "", false, "Original values were not captured.");
            double[] current = snapshot.Scalars.Values.Select(v => definition.CalculateValue(v, currentLevel)).ToArray();
            double[] next = snapshot.Scalars.Values.Select(v => definition.CalculateValue(v, nextLevel)).ToArray();
            bool changed = false;
            for (int i = 0; i < current.Length; i++) changed |= !NearlyEqual(current[i], next[i]);
            return new UpgradePreview(FormatValues(definition, current), FormatValues(definition, next),
                FormatImprovement(definition, nextLevel), changed);
        }

        protected static string FormatImprovement(UpgradeDefinition definition, int level)
        {
            double delta = definition.GetMultiplier(level) - 1d;
            return delta.ToString("+0.##%;-0.##%;0%") + " from base";
        }

        protected static bool NearlyEqual(double left, double right)
        {
            return Math.Abs(left - right) <= Math.Max(0.000001d, Math.Max(Math.Abs(left), Math.Abs(right)) * 0.000001d);
        }

        protected static bool SnapshotModuleMatches(Part part, UpgradeDefinition definition, PartModule module,
            UpgradeSnapshot snapshot, string key)
        {
            string expected = null;
            if (module != null && snapshot.Metadata.TryGetValue(key, out expected) &&
                String.Equals(expected, module.moduleName, StringComparison.OrdinalIgnoreCase)) return true;
            string actual = module == null ? "<missing>" : module.moduleName;
            string warningKey = (part == null ? "<null>" : part.name) + "|" + definition.Id + "|" + key + "|" + actual;
            lock (snapshotWarnings)
            {
                if (snapshotWarnings.Add(warningKey))
                    Log.Warning("[KRnD] Snapshot mismatch for part '" + (part == null ? "<null>" : part.name) +
                        "', upgrade '" + definition.Id + "', key '" + key + "': expected module '" +
                        (expected ?? "<missing>") + "', found '" + actual + "'.");
            }
            return false;
        }

        private static string FormatValues(UpgradeDefinition definition, double[] values)
        {
            if (values == null || values.Length == 0) return "n/a";
            double minimum = values.Min();
            double maximum = values.Max();
            if (NearlyEqual(minimum, maximum)) return definition.FormatValue(minimum);
            return definition.FormatValue(minimum) + " - " + definition.FormatValue(maximum) + " (" + values.Length + " values)";
        }
    }

    internal sealed class TypedScalarBinding<TModule> where TModule : PartModule
    {
        public readonly string Name;
        public readonly Func<TModule, double> Get;
        public readonly Action<TModule, double> Set;
        public readonly Func<double, double> Normalize;
        public readonly int SizeExponent;

        public TypedScalarBinding(string name, Func<TModule, double> get, Action<TModule, double> set,
            Func<double, double> normalize = null, int sizeExponent = 0)
        {
            Name = name;
            Get = get;
            Set = set;
            Normalize = normalize ?? (value => value);
            SizeExponent = sizeExponent;
        }
    }

    internal sealed class TypedModuleScalarAdapter<TModule> : UpgradeAdapterBase where TModule : PartModule
    {
        private readonly TypedScalarBinding<TModule>[] bindings;
        private readonly Func<TModule, bool> predicate;

        public TypedModuleScalarAdapter(string id, TypedScalarBinding<TModule>[] bindings, Func<TModule, bool> predicate = null)
            : base(id)
        {
            this.bindings = bindings;
            this.predicate = predicate;
        }

        public override bool IsApplicable(Part part, UpgradeDefinition definition)
        {
            foreach (ModuleSlot<TModule> slot in GetModules(part))
            {
                if (predicate != null && !predicate(slot.Module)) continue;
                for (int i = 0; i < bindings.Length; i++)
                    if (bindings[i].Get(slot.Module) > 0d) return true;
            }
            return false;
        }

        public override UpgradeSnapshot CaptureBaseValues(Part part, UpgradeDefinition definition)
        {
            var snapshot = new UpgradeSnapshot();
            foreach (ModuleSlot<TModule> slot in GetModules(part))
            {
                if (predicate != null && !predicate(slot.Module)) continue;
                for (int i = 0; i < bindings.Length; i++)
                {
                    double value = bindings[i].Get(slot.Module);
                    if (value <= 0d || Double.IsNaN(value) || Double.IsInfinity(value)) continue;
                    string key = Key(slot.Index, bindings[i].Name);
                    snapshot.Scalars[key] = value;
                    snapshot.Metadata[key] = slot.Module.moduleName;
                }
            }
            return snapshot;
        }

        public override bool Apply(Part part, UpgradeDefinition definition, int level, UpgradeSnapshot snapshot)
        {
            if (snapshot == null) return false;
            bool applied = false;
            foreach (ModuleSlot<TModule> slot in GetModules(part))
            {
                for (int i = 0; i < bindings.Length; i++)
                {
                    string key = Key(slot.Index, bindings[i].Name);
                    double original;
                    if (!snapshot.Scalars.TryGetValue(key, out original) ||
                        !SnapshotModuleMatches(part, definition, slot.Module, snapshot, key)) continue;
                    bindings[i].Set(slot.Module, CalculateBoundValue(part, definition, bindings[i], original, level));
                    applied = true;
                }
            }
            return applied;
        }

        public override UpgradePreview CreatePreview(Part part, UpgradeDefinition definition, int currentLevel,
            int nextLevel, UpgradeSnapshot snapshot)
        {
            if (snapshot == null || snapshot.Scalars.Count == 0)
                return base.CreatePreview(part, definition, currentLevel, nextLevel, snapshot);
            var current = new List<double>();
            var next = new List<double>();
            foreach (KeyValuePair<string, double> item in snapshot.Scalars)
            {
                for (int i = 0; i < bindings.Length; i++)
                {
                    if (!item.Key.EndsWith("/" + bindings[i].Name, StringComparison.Ordinal)) continue;
                    current.Add(CalculateBoundValue(part, definition, bindings[i], item.Value, currentLevel));
                    next.Add(CalculateBoundValue(part, definition, bindings[i], item.Value, nextLevel));
                    break;
                }
            }
            if (current.Count == 0) return base.CreatePreview(part, definition, currentLevel, nextLevel, snapshot);
            bool changed = false;
            for (int i = 0; i < current.Count; i++) changed |= !NearlyEqual(current[i], next[i]);
            return new UpgradePreview(FormatRange(definition, current), FormatRange(definition, next),
                FormatImprovement(definition, nextLevel), changed);
        }

        private static double CalculateBoundValue(Part part, UpgradeDefinition definition,
            TypedScalarBinding<TModule> binding, double original, int level)
        {
            int exponent = binding.SizeExponent;
            double scale = KRnDModule.SizeFactor(part, Math.Abs(exponent));
            // Interval is the inverse of throughput. Keep the configured minimum
            // interval effective even on the largest parts.
            double value = exponent < 0 ? definition.CalculateValue(original / scale, level)
                : definition.CalculateValue(original, level) * scale;
            return binding.Normalize(value);
        }

        private static string Key(int moduleIndex, string field) { return "module/" + moduleIndex + "/" + field; }

        private static string FormatRange(UpgradeDefinition definition, List<double> values)
        {
            double minimum = values.Min();
            double maximum = values.Max();
            return NearlyEqual(minimum, maximum) ? definition.FormatValue(minimum) :
                definition.FormatValue(minimum) + " - " + definition.FormatValue(maximum) + " (" + values.Count + " values)";
        }

        private static IEnumerable<ModuleSlot<TModule>> GetModules(Part part)
        {
            if (part == null || part.Modules == null) yield break;
            for (int i = 0; i < part.Modules.Count; i++)
            {
                TModule module = part.Modules[i] as TModule;
                if (module != null) yield return new ModuleSlot<TModule> { Index = i, Module = module };
            }
        }

    }

    internal sealed class ModuleSlot<TModule> where TModule : PartModule
    {
        public int Index;
        public TModule Module;
    }

    internal sealed class ModuleResourceListBinding<TModule> where TModule : PartModule
    {
        public readonly string Name;
        public readonly Func<TModule, IList<ModuleResource>> Get;

        public ModuleResourceListBinding(string name, Func<TModule, IList<ModuleResource>> get)
        {
            Name = name;
            Get = get;
        }
    }

    internal sealed class TypedModuleResourceAdapter<TModule> : UpgradeAdapterBase where TModule : PartModule
    {
        private readonly ModuleResourceListBinding<TModule>[] lists;
        private readonly string resourceName;

        public TypedModuleResourceAdapter(string id, ModuleResourceListBinding<TModule>[] lists, string resourceName = null)
            : base(id)
        {
            this.lists = lists;
            this.resourceName = resourceName;
        }

        public override bool IsApplicable(Part part, UpgradeDefinition definition)
        {
            return CaptureBaseValues(part, definition).Scalars.Count > 0;
        }

        public override UpgradeSnapshot CaptureBaseValues(Part part, UpgradeDefinition definition)
        {
            var snapshot = new UpgradeSnapshot();
            foreach (ModuleSlot<TModule> slot in GetModules(part))
            {
                for (int listIndex = 0; listIndex < lists.Length; listIndex++)
                {
                    IList<ModuleResource> resources = lists[listIndex].Get(slot.Module);
                    if (resources == null) continue;
                    for (int resourceIndex = 0; resourceIndex < resources.Count; resourceIndex++)
                    {
                        ModuleResource resource = resources[resourceIndex];
                        if (resource == null || resource.rate <= 0f ||
                            (resourceName != null && !String.Equals(resourceName, resource.name, StringComparison.OrdinalIgnoreCase))) continue;
                        string key = Key(slot.Index, listIndex, resourceIndex, resource.name);
                        snapshot.Scalars[key] = resource.rate;
                        snapshot.Metadata[key] = slot.Module.moduleName;
                    }
                }
            }
            return snapshot;
        }

        public override bool Apply(Part part, UpgradeDefinition definition, int level, UpgradeSnapshot snapshot)
        {
            if (snapshot == null) return false;
            bool applied = false;
            foreach (ModuleSlot<TModule> slot in GetModules(part))
            {
                for (int listIndex = 0; listIndex < lists.Length; listIndex++)
                {
                    IList<ModuleResource> resources = lists[listIndex].Get(slot.Module);
                    if (resources == null) continue;
                    for (int resourceIndex = 0; resourceIndex < resources.Count; resourceIndex++)
                    {
                        ModuleResource resource = resources[resourceIndex];
                        if (resource == null) continue;
                        string key = Key(slot.Index, listIndex, resourceIndex, resource.name);
                        double original;
                        if (!snapshot.Scalars.TryGetValue(key, out original) ||
                            !SnapshotModuleMatches(part, definition, slot.Module, snapshot, key)) continue;
                        int exponent = slot.Module is ModuleActiveRadiator ? 2 : 3;
                        resource.rate = (float)(definition.CalculateValue(original, level) *
                            KRnDModule.SizeFactor(part, exponent));
                        applied = true;
                    }
                }
            }
            return applied;
        }

        private static IEnumerable<ModuleSlot<TModule>> GetModules(Part part)
        {
            if (part == null || part.Modules == null) yield break;
            for (int i = 0; i < part.Modules.Count; i++)
            {
                TModule module = part.Modules[i] as TModule;
                if (module != null) yield return new ModuleSlot<TModule> { Index = i, Module = module };
            }
        }

        private static string Key(int moduleIndex, int listIndex, int resourceIndex, string name)
        {
            return "moduleResource/" + moduleIndex + "/" + listIndex + "/" + resourceIndex + "/" + name;
        }
    }

    internal sealed class ResourceRatioListBinding<TModule> where TModule : PartModule
    {
        public readonly string Name;
        public readonly Func<TModule, IList<ResourceRatio>> Get;

        public ResourceRatioListBinding(string name, Func<TModule, IList<ResourceRatio>> get)
        {
            Name = name;
            Get = get;
        }
    }

    internal sealed class TypedResourceRatioAdapter<TModule> : UpgradeAdapterBase where TModule : PartModule
    {
        private readonly ResourceRatioListBinding<TModule>[] lists;
        private readonly string resourceName;

        public TypedResourceRatioAdapter(string id, ResourceRatioListBinding<TModule>[] lists, string resourceName = null)
            : base(id)
        {
            this.lists = lists;
            this.resourceName = resourceName;
        }

        public override bool IsApplicable(Part part, UpgradeDefinition definition)
        {
            return CaptureBaseValues(part, definition).Scalars.Count > 0;
        }

        public override UpgradeSnapshot CaptureBaseValues(Part part, UpgradeDefinition definition)
        {
            var snapshot = new UpgradeSnapshot();
            foreach (ModuleSlot<TModule> slot in GetModules(part))
            {
                for (int listIndex = 0; listIndex < lists.Length; listIndex++)
                {
                    IList<ResourceRatio> resources = lists[listIndex].Get(slot.Module);
                    if (resources == null) continue;
                    for (int resourceIndex = 0; resourceIndex < resources.Count; resourceIndex++)
                    {
                        ResourceRatio resource = resources[resourceIndex];
                        if (resource.Ratio <= 0d ||
                            (resourceName != null && !String.Equals(resourceName, resource.ResourceName, StringComparison.OrdinalIgnoreCase))) continue;
                        string key = Key(slot.Index, listIndex, resourceIndex, resource.ResourceName);
                        snapshot.Scalars[key] = resource.Ratio;
                        snapshot.Metadata[key] = slot.Module.moduleName;
                    }
                }
            }
            return snapshot;
        }

        public override bool Apply(Part part, UpgradeDefinition definition, int level, UpgradeSnapshot snapshot)
        {
            if (snapshot == null) return false;
            bool applied = false;
            foreach (ModuleSlot<TModule> slot in GetModules(part))
            {
                for (int listIndex = 0; listIndex < lists.Length; listIndex++)
                {
                    IList<ResourceRatio> resources = lists[listIndex].Get(slot.Module);
                    if (resources == null) continue;
                    for (int resourceIndex = 0; resourceIndex < resources.Count; resourceIndex++)
                    {
                        ResourceRatio resource = resources[resourceIndex];
                        string key = Key(slot.Index, listIndex, resourceIndex, resource.ResourceName);
                        double original;
                        if (!snapshot.Scalars.TryGetValue(key, out original) ||
                            !SnapshotModuleMatches(part, definition, slot.Module, snapshot, key)) continue;
                        resource.Ratio = definition.CalculateValue(original, level) * KRnDModule.SizeFactor(part, 3);
                        resources[resourceIndex] = resource;
                        applied = true;
                    }
                }
            }
            return applied;
        }

        private static IEnumerable<ModuleSlot<TModule>> GetModules(Part part)
        {
            if (part == null || part.Modules == null) yield break;
            for (int i = 0; i < part.Modules.Count; i++)
            {
                TModule module = part.Modules[i] as TModule;
                if (module != null) yield return new ModuleSlot<TModule> { Index = i, Module = module };
            }
        }

        private static string Key(int moduleIndex, int listIndex, int resourceIndex, string name)
        {
            return "ratio/" + moduleIndex + "/" + listIndex + "/" + resourceIndex + "/" + name;
        }
    }

    internal enum ConverterRatioMode
    {
        Yield,
        Throughput,
        Power
    }

    internal sealed class ConverterRatioAdapter : UpgradeAdapterBase
    {
        private readonly ConverterRatioMode mode;

        public ConverterRatioAdapter(string id, ConverterRatioMode mode) : base(id)
        {
            this.mode = mode;
        }

        public override bool IsApplicable(Part part, UpgradeDefinition definition)
        {
            return CaptureBaseValues(part, definition).Scalars.Count > 0;
        }

        public override UpgradeSnapshot CaptureBaseValues(Part part, UpgradeDefinition definition)
        {
            var snapshot = new UpgradeSnapshot();
            if (part == null || part.Modules == null) return snapshot;
            for (int moduleIndex = 0; moduleIndex < part.Modules.Count; moduleIndex++)
            {
                ModuleResourceConverter converter = part.Modules[moduleIndex] as ModuleResourceConverter;
                if (converter == null) continue;
                CaptureList(snapshot, converter, moduleIndex, false, converter.inputList);
                CaptureList(snapshot, converter, moduleIndex, true, converter.outputList);
            }
            return snapshot;
        }

        public override bool Apply(Part part, UpgradeDefinition definition, int level, UpgradeSnapshot snapshot)
        {
            if (part == null || part.Modules == null || snapshot == null) return false;
            bool applied = false;
            for (int moduleIndex = 0; moduleIndex < part.Modules.Count; moduleIndex++)
            {
                ModuleResourceConverter converter = part.Modules[moduleIndex] as ModuleResourceConverter;
                if (converter == null) continue;
                applied |= ApplyList(part, definition, level, snapshot, converter, moduleIndex, false, converter.inputList);
                applied |= ApplyList(part, definition, level, snapshot, converter, moduleIndex, true, converter.outputList);
            }
            return applied;
        }

        public override UpgradePreview CreatePreview(Part part, UpgradeDefinition definition, int currentLevel,
            int nextLevel, UpgradeSnapshot snapshot)
        {
            if (snapshot == null || snapshot.Scalars.Count == 0)
                return base.CreatePreview(part, definition, currentLevel, nextLevel, snapshot);
            var current = new List<double>();
            var next = new List<double>();
            foreach (KeyValuePair<string, double> item in snapshot.Scalars)
            {
                bool output;
                bool electricInput;
                if (!ReadFlags(item.Key, out output, out electricInput)) continue;
                double companion = GetCompanionMultiplier(part, output, electricInput);
                current.Add(definition.CalculateValue(item.Value, currentLevel) * companion);
                next.Add(definition.CalculateValue(item.Value, nextLevel) * companion);
            }
            if (current.Count == 0) return base.CreatePreview(part, definition, currentLevel, nextLevel, snapshot);
            bool changed = false;
            for (int i = 0; i < current.Count; i++) changed |= !NearlyEqual(current[i], next[i]);
            return new UpgradePreview(FormatRange(definition, current), FormatRange(definition, next),
                FormatImprovement(definition, nextLevel), changed);
        }

        private void CaptureList(UpgradeSnapshot snapshot, ModuleResourceConverter converter, int moduleIndex,
            bool output, IList<ResourceRatio> resources)
        {
            if (resources == null || (mode == ConverterRatioMode.Yield && !output)) return;
            for (int resourceIndex = 0; resourceIndex < resources.Count; resourceIndex++)
            {
                ResourceRatio resource = resources[resourceIndex];
                bool electricInput = !output && String.Equals(resource.ResourceName, "ElectricCharge", StringComparison.OrdinalIgnoreCase);
                if (resource.Ratio <= 0d || (mode == ConverterRatioMode.Power && !electricInput)) continue;
                string key = Key(moduleIndex, output, resourceIndex, resource.ResourceName);
                snapshot.Scalars[key] = resource.Ratio;
                snapshot.Metadata[key] = converter.moduleName;
            }
        }

        private bool ApplyList(Part part, UpgradeDefinition definition, int level, UpgradeSnapshot snapshot,
            ModuleResourceConverter converter, int moduleIndex, bool output, IList<ResourceRatio> resources)
        {
            if (resources == null || (mode == ConverterRatioMode.Yield && !output)) return false;
            bool applied = false;
            for (int resourceIndex = 0; resourceIndex < resources.Count; resourceIndex++)
            {
                ResourceRatio resource = resources[resourceIndex];
                bool electricInput = !output && String.Equals(resource.ResourceName, "ElectricCharge", StringComparison.OrdinalIgnoreCase);
                if (mode == ConverterRatioMode.Power && !electricInput) continue;
                string key = Key(moduleIndex, output, resourceIndex, resource.ResourceName);
                double original;
                if (!snapshot.Scalars.TryGetValue(key, out original) ||
                    !SnapshotModuleMatches(part, definition, converter, snapshot, key)) continue;
                resource.Ratio = definition.CalculateValue(original, level) * GetCompanionMultiplier(part, output, electricInput);
                resources[resourceIndex] = resource;
                applied = true;
            }
            return applied;
        }

        private double GetCompanionMultiplier(Part part, bool output, bool electricInput)
        {
            double multiplier = KRnDModule.SizeFactor(part, 3);
            if (mode != ConverterRatioMode.Throughput) multiplier *= LevelMultiplier(part, "converterThroughput");
            if (output && mode != ConverterRatioMode.Yield) multiplier *= LevelMultiplier(part, KRnDUpgrade.CONVERTER_EFFICIENCY);
            if (electricInput && mode != ConverterRatioMode.Power) multiplier *= LevelMultiplier(part, "converterPowerEfficiency");
            return multiplier;
        }

        private static double LevelMultiplier(Part part, string upgradeId)
        {
            UpgradeDefinition definition;
            if (!UpgradeRegistry.Instance.TryGetDefinition(upgradeId, out definition)) return 1d;
            definition = UpgradeRegistry.Instance.ResolveDefinition(part, definition);
            KRnDModule module = KRnD.getKRnDModule(part);
            return module == null ? 1d : definition.GetMultiplier(module.GetUpgradeLevel(upgradeId));
        }

        private static string FormatRange(UpgradeDefinition definition, List<double> values)
        {
            double minimum = values.Min();
            double maximum = values.Max();
            return NearlyEqual(minimum, maximum) ? definition.FormatValue(minimum) :
                definition.FormatValue(minimum) + " - " + definition.FormatValue(maximum) + " (" + values.Count + " values)";
        }

        private static bool ReadFlags(string key, out bool output, out bool electricInput)
        {
            output = false;
            electricInput = false;
            string[] pieces = key.Split('/');
            if (pieces.Length < 5) return false;
            output = pieces[2] == "output";
            electricInput = !output && String.Equals(pieces[4], "ElectricCharge", StringComparison.OrdinalIgnoreCase);
            return true;
        }

        private static string Key(int moduleIndex, bool output, int resourceIndex, string name)
        {
            return "converter/" + moduleIndex + "/" + (output ? "output" : "input") + "/" + resourceIndex + "/" + name;
        }
    }

    // Retained solely for the pre-existing FissionGenerator compatibility path, whose type is
    // supplied by another assembly and therefore cannot be referenced safely at compile time.
    internal sealed class LegacyReflectionScalarAdapter : UpgradeAdapterBase
    {
        private readonly string[] moduleNames;
        private readonly string[] fieldNames;

        public LegacyReflectionScalarAdapter(string id, string[] moduleNames, string[] fieldNames)
            : base(id)
        {
            this.moduleNames = moduleNames;
            this.fieldNames = fieldNames;
        }

        public override bool IsApplicable(Part part, UpgradeDefinition definition)
        {
            foreach (ModuleSlot slot in StockReflection.GetModules(part, moduleNames))
            {
                foreach (string field in fieldNames)
                {
                    double value;
                    if (StockReflection.TryGetNumber(slot.Module, field, out value) && value > 0d) return true;
                }
            }
            return false;
        }

        public override UpgradeSnapshot CaptureBaseValues(Part part, UpgradeDefinition definition)
        {
            var snapshot = new UpgradeSnapshot();
            foreach (ModuleSlot slot in StockReflection.GetModules(part, moduleNames))
            {
                foreach (string field in fieldNames)
                {
                    double value;
                    if (!StockReflection.TryGetNumber(slot.Module, field, out value) || value <= 0d) continue;
                    string key = Key(slot.Index, field);
                    snapshot.Scalars[key] = value;
                    snapshot.Metadata[key] = slot.Module.moduleName;
                }
            }
            return snapshot;
        }

        public override bool Apply(Part part, UpgradeDefinition definition, int level, UpgradeSnapshot snapshot)
        {
            if (snapshot == null) return false;
            bool applied = false;
            foreach (ModuleSlot slot in StockReflection.GetModules(part, moduleNames))
            {
                foreach (string field in fieldNames)
                {
                    string key = Key(slot.Index, field);
                    double original;
                    if (!snapshot.Scalars.TryGetValue(key, out original) ||
                        !SnapshotModuleMatches(part, definition, slot.Module, snapshot, key)) continue;
                    double value = definition.CalculateValue(original, level) * KRnDModule.SizeFactor(part, 3);
                    if (StockReflection.TrySetNumber(slot.Module, field, value)) applied = true;
                    else Log.Error("[KRnD] Could not set part '" + part.name + "', upgrade '" + definition.Id + "', module '" + slot.Module.moduleName + "', field '" + field + "'.");
                }
            }
            return applied;
        }

        private static string Key(int moduleIndex, string field)
        {
            return "module/" + moduleIndex + "/" + field;
        }
    }

    internal sealed class CompositeAdapter : UpgradeAdapterBase
    {
        private readonly IUpgradeAdapter[] children;

        public CompositeAdapter(string id, params IUpgradeAdapter[] children) : base(id)
        {
            this.children = children;
        }

        public override bool IsApplicable(Part part, UpgradeDefinition definition)
        {
            return children.Any(c => c.IsApplicable(part, definition));
        }

        public override UpgradeSnapshot CaptureBaseValues(Part part, UpgradeDefinition definition)
        {
            var combined = new UpgradeSnapshot();
            for (int childIndex = 0; childIndex < children.Length; childIndex++)
            {
                UpgradeSnapshot child = children[childIndex].CaptureBaseValues(part, definition);
                foreach (KeyValuePair<string, double> item in child.Scalars) combined.Scalars[childIndex + ":" + item.Key] = item.Value;
                foreach (KeyValuePair<string, string> item in child.Metadata) combined.Metadata[childIndex + ":" + item.Key] = item.Value;
                foreach (KeyValuePair<string, FloatCurve> item in child.Curves) combined.Curves[childIndex + ":" + item.Key] = item.Value;
                combined.CostBasis = Math.Max(combined.CostBasis, child.CostBasis);
            }
            return combined;
        }

        public override bool Apply(Part part, UpgradeDefinition definition, int level, UpgradeSnapshot combined)
        {
            if (combined == null) return false;
            bool applied = false;
            for (int childIndex = 0; childIndex < children.Length; childIndex++)
            {
                UpgradeSnapshot child = Extract(combined, childIndex);
                applied |= children[childIndex].Apply(part, definition, level, child);
            }
            return applied;
        }

        public override UpgradePreview CreatePreview(Part part, UpgradeDefinition definition, int currentLevel, int nextLevel, UpgradeSnapshot combined)
        {
            if (combined == null) return base.CreatePreview(part, definition, currentLevel, nextLevel, combined);
            var current = new List<string>();
            var next = new List<string>();
            bool changed = false;
            for (int i = 0; i < children.Length; i++)
            {
                UpgradePreview preview = children[i].CreatePreview(part, definition, currentLevel, nextLevel, Extract(combined, i));
                if (preview.CurrentValue != "n/a") current.Add(preview.CurrentValue);
                if (preview.NextValue != "n/a") next.Add(preview.NextValue);
                changed |= preview.ChangesValue;
            }
            return new UpgradePreview(String.Join("; ", current.ToArray()), String.Join("; ", next.ToArray()), FormatImprovement(definition, nextLevel), changed);
        }

        private static UpgradeSnapshot Extract(UpgradeSnapshot combined, int index)
        {
            var child = new UpgradeSnapshot();
            string prefix = index + ":";
            foreach (KeyValuePair<string, double> item in combined.Scalars)
                if (item.Key.StartsWith(prefix, StringComparison.Ordinal)) child.Scalars[item.Key.Substring(prefix.Length)] = item.Value;
            foreach (KeyValuePair<string, string> item in combined.Metadata)
                if (item.Key.StartsWith(prefix, StringComparison.Ordinal)) child.Metadata[item.Key.Substring(prefix.Length)] = item.Value;
            foreach (KeyValuePair<string, FloatCurve> item in combined.Curves)
                if (item.Key.StartsWith(prefix, StringComparison.Ordinal)) child.Curves[item.Key.Substring(prefix.Length)] = item.Value;
            child.CostBasis = combined.CostBasis;
            return child;
        }
    }

    internal sealed class UnsupportedStockAdapter : UpgradeAdapterBase
    {
        private readonly string reason;
        public UnsupportedStockAdapter(string id, string reason) : base(id) { this.reason = reason; }
        public override bool IsApplicable(Part part, UpgradeDefinition definition) { return false; }
        public override UpgradeSnapshot CaptureBaseValues(Part part, UpgradeDefinition definition) { return new UpgradeSnapshot(); }
        public override bool Apply(Part part, UpgradeDefinition definition, int level, UpgradeSnapshot baseValues) { return false; }
        public override UpgradePreview CreatePreview(Part part, UpgradeDefinition definition, int currentLevel, int nextLevel, UpgradeSnapshot baseValues)
        {
            return new UpgradePreview("n/a", "n/a", "", false, reason);
        }
    }
}
