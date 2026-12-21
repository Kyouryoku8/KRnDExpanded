using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace KRnD
{
    internal sealed class PartValueAdapter : UpgradeAdapterBase
    {
        private readonly string[] labels;
        private readonly Func<Part, double>[] getters;
        private readonly Action<Part, double>[] setters;
        private readonly Func<Part, bool> applicability;
        private readonly Func<Part, double> costBasis;

        public PartValueAdapter(string id, string[] labels, Func<Part, double>[] getters, Action<Part, double>[] setters,
            Func<Part, bool> applicability = null, Func<Part, double> costBasis = null) : base(id)
        {
            this.labels = labels;
            this.getters = getters;
            this.setters = setters;
            this.applicability = applicability;
            this.costBasis = costBasis;
        }

        public override bool IsApplicable(Part part, UpgradeDefinition definition)
        {
            if (part == null || (applicability != null && !applicability(part))) return false;
            for (int i = 0; i < getters.Length; i++) if (getters[i](part) > 0d) return true;
            return false;
        }

        public override UpgradeSnapshot CaptureBaseValues(Part part, UpgradeDefinition definition)
        {
            var snapshot = new UpgradeSnapshot();
            for (int i = 0; i < getters.Length; i++)
            {
                double value = getters[i](part);
                if (value > 0d) snapshot.Scalars[labels[i]] = value;
            }
            if (costBasis != null) snapshot.CostBasis = Math.Max(0.000001d, costBasis(part));
            return snapshot;
        }

        public override bool Apply(Part part, UpgradeDefinition definition, int level, UpgradeSnapshot snapshot)
        {
            if (part == null || snapshot == null) return false;
            bool applied = false;
            for (int i = 0; i < setters.Length; i++)
            {
                double original;
                if (!snapshot.Scalars.TryGetValue(labels[i], out original)) continue;
                int exponent = labels[i] == "breakingForce" ? 2 : labels[i] == "breakingTorque" ? 3 : 0;
                setters[i](part, definition.CalculateValue(original, level) * KRnDModule.SizeFactor(part, exponent));
                applied = true;
            }
            return applied;
        }
    }

    internal sealed class DryMassAdapter : UpgradeAdapterBase
    {
        public DryMassAdapter(string id) : base(id) { }

        public override bool IsApplicable(Part part, UpgradeDefinition definition) { return part != null && part.mass > 0f; }

        public override UpgradeSnapshot CaptureBaseValues(Part part, UpgradeDefinition definition)
        {
            var snapshot = new UpgradeSnapshot();
            snapshot.Scalars["mass"] = part.mass;
            snapshot.CostBasis = part.mass;
            if (part.partInfo != null && part.partInfo.partPrefab == part && part.partInfo.Variants != null)
            {
                for (int i = 0; i < part.partInfo.Variants.Count; i++)
                {
                    PartVariant variant = part.partInfo.Variants[i];
                    snapshot.Scalars["variant/" + i] = variant.Mass;
                    snapshot.Metadata["variant/" + i] = variant.Name;
                }
            }
            for (int moduleIndex = 0; part.Modules != null && moduleIndex < part.Modules.Count; moduleIndex++)
            {
                ModuleProceduralFairing fairing = part.Modules[moduleIndex] as ModuleProceduralFairing;
                if (fairing == null) continue;
                snapshot.Scalars["fairing/" + moduleIndex] = fairing.UnitAreaMass;
                snapshot.Metadata["fairing/" + moduleIndex] = fairing.moduleName;
            }
            return snapshot;
        }

        public override bool Apply(Part part, UpgradeDefinition definition, int level, UpgradeSnapshot snapshot)
        {
            if (part == null || snapshot == null || !snapshot.Scalars.ContainsKey("mass")) return false;
            KRnDModule module = KRnD.getKRnDModule(part);
            double multiplier = module != null && module.legacyDryMass
                ? definition.GetLegacyMultiplier(level) : definition.GetMultiplier(level);
            part.mass = (float)(UpgradeMath.CalculateValue(snapshot.Scalars["mass"], multiplier,
                definition.MinimumValue, definition.MaximumValue) * KRnDModule.SizeFactor(part, 3));
            part.prefabMass = part.mass;
            if (part.partInfo != null && part.partInfo.partPrefab == part && part.partInfo.Variants != null)
            {
                for (int i = 0; i < part.partInfo.Variants.Count; i++)
                {
                    string key = "variant/" + i;
                    double original;
                    string name;
                    if (!snapshot.Scalars.TryGetValue(key, out original) || !snapshot.Metadata.TryGetValue(key, out name) ||
                        !String.Equals(name, part.partInfo.Variants[i].Name, StringComparison.Ordinal)) continue;
                    part.partInfo.Variants[i].Mass = (float)Math.Max(0d, original * multiplier);
                }
            }
            for (int moduleIndex = 0; part.Modules != null && moduleIndex < part.Modules.Count; moduleIndex++)
            {
                ModuleProceduralFairing fairing = part.Modules[moduleIndex] as ModuleProceduralFairing;
                if (fairing == null) continue;
                string key = "fairing/" + moduleIndex;
                double original;
                if (snapshot.Scalars.TryGetValue(key, out original) &&
                    SnapshotModuleMatches(part, definition, fairing, snapshot, key))
                    fairing.UnitAreaMass = (float)Math.Max(0d, original * multiplier);
            }
            return true;
        }

        public override UpgradePreview CreatePreview(Part part, UpgradeDefinition definition, int currentLevel, int nextLevel, UpgradeSnapshot snapshot)
        {
            if (snapshot == null || !snapshot.Scalars.ContainsKey("mass")) return base.CreatePreview(part, definition, currentLevel, nextLevel, snapshot);
            double scale = KRnDModule.SizeFactor(part, 3);
            double current = definition.CalculateValue(snapshot.Scalars["mass"], currentLevel) * scale;
            double next = definition.CalculateValue(snapshot.Scalars["mass"], nextLevel) * scale;
            return new UpgradePreview(definition.FormatValue(current), definition.FormatValue(next), FormatImprovement(definition, nextLevel), !NearlyEqual(current, next));
        }
    }

    internal sealed class PartResourceCapacityAdapter : UpgradeAdapterBase
    {
        private readonly bool electricChargeOnly;

        public PartResourceCapacityAdapter(string id, bool electricChargeOnly) : base(id)
        {
            this.electricChargeOnly = electricChargeOnly;
        }

        private bool Accepts(PartResource resource)
        {
            bool isElectric = String.Equals(resource.resourceName, "ElectricCharge", StringComparison.OrdinalIgnoreCase);
            if (electricChargeOnly) return isElectric && resource.maxAmount > 0d;
            return !isElectric && !String.Equals(resource.resourceName, "IntakeAir", StringComparison.OrdinalIgnoreCase) && resource.maxAmount > 0d;
        }

        public override bool IsApplicable(Part part, UpgradeDefinition definition)
        {
            if (part == null || part.Resources == null) return false;
            for (int i = 0; i < part.Resources.Count; i++) if (Accepts(part.Resources[i])) return true;
            return false;
        }

        public override UpgradeSnapshot CaptureBaseValues(Part part, UpgradeDefinition definition)
        {
            var snapshot = new UpgradeSnapshot();
            double total = 0d;
            for (int i = 0; part != null && part.Resources != null && i < part.Resources.Count; i++)
            {
                PartResource resource = part.Resources[i];
                if (!Accepts(resource) || KRnDModule.IsB9ManagedResource(part, resource.resourceName)) continue;
                string key = "partResource/" + i + "/" + resource.resourceName;
                snapshot.Scalars[key] = resource.maxAmount;
                snapshot.Metadata[key] = resource.resourceName;
                total += resource.maxAmount;
            }
            snapshot.CostBasis = Math.Max(1d, total);
            return snapshot;
        }

        public override bool Apply(Part part, UpgradeDefinition definition, int level, UpgradeSnapshot snapshot)
        {
            if (part == null || part.Resources == null || snapshot == null) return false;
            bool applied = false;
            for (int i = 0; i < part.Resources.Count; i++)
            {
                PartResource resource = part.Resources[i];
                if (KRnDModule.IsB9ManagedResource(part, resource.resourceName)) continue;
                string key = "partResource/" + i + "/" + resource.resourceName;
                double original;
                string expected;
                if (!snapshot.Scalars.TryGetValue(key, out original) || !snapshot.Metadata.TryGetValue(key, out expected) ||
                    !String.Equals(expected, resource.resourceName, StringComparison.OrdinalIgnoreCase)) continue;
                bool wasFull = Math.Abs(resource.amount - resource.maxAmount) < 0.000001d;
                double size = KRnDModule.SizeFactor(part, 3);
                resource.maxAmount = definition.CalculateValue(original, level) * size;
                if (wasFull && (!HighLogic.LoadedSceneIsFlight || size == 1d)) resource.amount = resource.maxAmount;
                else resource.amount = Math.Min(resource.amount, resource.maxAmount);
                applied = true;
            }
            return applied;
        }
    }

    internal sealed class SolarOutputAdapter : UpgradeAdapterBase
    {
        public SolarOutputAdapter(string id) : base(id) { }

        public override bool IsApplicable(Part part, UpgradeDefinition definition)
        {
            if (part == null || part.Modules == null) return false;
            for (int i = 0; i < part.Modules.Count; i++)
            {
                ModuleDeployableSolarPanel panel = part.Modules[i] as ModuleDeployableSolarPanel;
                if (panel != null && panel.chargeRate > 0f && panel.efficiencyMult > 0f) return true;
            }
            return false;
        }

        public override UpgradeSnapshot CaptureBaseValues(Part part, UpgradeDefinition definition)
        {
            var snapshot = new UpgradeSnapshot();
            if (part == null || part.Modules == null) return snapshot;
            for (int moduleIndex = 0; moduleIndex < part.Modules.Count; moduleIndex++)
            {
                ModuleDeployableSolarPanel panel = part.Modules[moduleIndex] as ModuleDeployableSolarPanel;
                if (panel == null || panel.chargeRate <= 0f || panel.efficiencyMult <= 0f) continue;
                string key = "solar/" + moduleIndex;
                snapshot.Scalars[key + "/rate"] = panel.chargeRate;
                snapshot.Scalars[key + "/efficiency"] = panel.efficiencyMult;
                snapshot.Metadata[key] = panel.moduleName;
            }
            return snapshot;
        }

        public override bool Apply(Part part, UpgradeDefinition definition, int level, UpgradeSnapshot snapshot)
        {
            if (snapshot == null) return false;
            bool applied = false;
            if (part == null || part.Modules == null) return false;
            for (int moduleIndex = 0; moduleIndex < part.Modules.Count; moduleIndex++)
            {
                ModuleDeployableSolarPanel panel = part.Modules[moduleIndex] as ModuleDeployableSolarPanel;
                if (panel == null) continue;
                string key = "solar/" + moduleIndex;
                double original;
                if (!snapshot.Scalars.TryGetValue(key + "/efficiency", out original) ||
                    !SnapshotModuleMatches(part, definition, panel, snapshot, key)) continue;
                panel.efficiencyMult = (float)(definition.CalculateValue(original, level) * KRnDModule.SizeFactor(part, 2));
                applied = true;
            }
            return applied;
        }

        public override UpgradePreview CreatePreview(Part part, UpgradeDefinition definition, int currentLevel, int nextLevel, UpgradeSnapshot snapshot)
        {
            if (snapshot == null) return base.CreatePreview(part, definition, currentLevel, nextLevel, snapshot);
            var originalOutputs = snapshot.Scalars.Where(v => v.Key.EndsWith("/rate", StringComparison.Ordinal))
                .Select(v => v.Value * snapshot.Scalars[v.Key.Replace("/rate", "/efficiency")]).ToArray();
            if (originalOutputs.Length == 0) return base.CreatePreview(part, definition, currentLevel, nextLevel, snapshot);
            double current = originalOutputs.Average() * definition.GetMultiplier(currentLevel);
            double next = originalOutputs.Average() * definition.GetMultiplier(nextLevel);
            return new UpgradePreview(definition.FormatValue(current), definition.FormatValue(next), FormatImprovement(definition, nextLevel), !NearlyEqual(current, next));
        }
    }

    internal sealed class TypedFloatCurveAdapter<TModule> : UpgradeAdapterBase where TModule : PartModule
    {
        private readonly string fieldName;
        private readonly Func<TModule, FloatCurve> get;
        private readonly Action<TModule, FloatCurve> set;

        public TypedFloatCurveAdapter(string id, string fieldName, Func<TModule, FloatCurve> get,
            Action<TModule, FloatCurve> set) : base(id)
        {
            this.fieldName = fieldName;
            this.get = get;
            this.set = set;
        }

        public override bool IsApplicable(Part part, UpgradeDefinition definition)
        {
            if (part == null || part.Modules == null) return false;
            for (int i = 0; i < part.Modules.Count; i++)
            {
                TModule module = part.Modules[i] as TModule;
                FloatCurve curve = module == null ? null : get(module);
                if (curve != null && curve.Curve != null && curve.Curve.length > 0) return true;
            }
            return false;
        }

        public override UpgradeSnapshot CaptureBaseValues(Part part, UpgradeDefinition definition)
        {
            var snapshot = new UpgradeSnapshot();
            if (part == null || part.Modules == null) return snapshot;
            for (int moduleIndex = 0; moduleIndex < part.Modules.Count; moduleIndex++)
            {
                TModule module = part.Modules[moduleIndex] as TModule;
                FloatCurve curve = module == null ? null : get(module);
                if (curve == null || curve.Curve == null || curve.Curve.length == 0) continue;
                string key = Key(moduleIndex);
                snapshot.Curves[key] = UpgradeSnapshot.CloneCurve(curve);
                snapshot.Metadata[key] = module.moduleName;
                for (int i = 0; i < curve.Curve.length; i++) snapshot.Scalars[key + "/" + i] = curve.Curve[i].value;
            }
            return snapshot;
        }

        public override bool Apply(Part part, UpgradeDefinition definition, int level, UpgradeSnapshot snapshot)
        {
            if (part == null || part.Modules == null || snapshot == null) return false;
            bool applied = false;
            for (int moduleIndex = 0; moduleIndex < part.Modules.Count; moduleIndex++)
            {
                TModule module = part.Modules[moduleIndex] as TModule;
                if (module == null) continue;
                string key = Key(moduleIndex);
                FloatCurve original;
                if (!snapshot.Curves.TryGetValue(key, out original) ||
                    !SnapshotModuleMatches(part, definition, module, snapshot, key)) continue;
                var updated = new FloatCurve();
                for (int i = 0; i < original.Curve.length; i++)
                {
                    Keyframe frame = original.Curve[i];
                    double value = definition.CalculateValue(frame.value, level);
                    double tangentMultiplier = Math.Abs(frame.value) <= 0.000001f ? definition.GetMultiplier(level) : value / frame.value;
                    updated.Add(frame.time, (float)value, (float)(frame.inTangent * tangentMultiplier),
                        (float)(frame.outTangent * tangentMultiplier));
                }
                set(module, updated);
                applied = true;
            }
            return applied;
        }

        private string Key(int moduleIndex) { return "curve/" + moduleIndex + "/" + fieldName; }
    }

    internal sealed class EngineIspAdapter : UpgradeAdapterBase
    {
        public EngineIspAdapter(string id) : base(id) { }

        public override bool IsApplicable(Part part, UpgradeDefinition definition)
        {
            if (part == null || part.Modules == null) return false;
            for (int i = 0; i < part.Modules.Count; i++)
            {
                FloatCurve curve;
                bool airBreather;
                if (!TryGetCurve(part.Modules[i], out curve, out airBreather) || curve == null || curve.Curve == null ||
                    curve.Curve.length == 0) continue;
                if (definition.Id != KRnDUpgrade.ISP_VAC || !airBreather || curve.Curve.length != 1) return true;
            }
            return false;
        }

        public override UpgradeSnapshot CaptureBaseValues(Part part, UpgradeDefinition definition)
        {
            var snapshot = new UpgradeSnapshot();
            if (part == null || part.Modules == null) return snapshot;
            for (int moduleIndex = 0; moduleIndex < part.Modules.Count; moduleIndex++)
            {
                PartModule module = part.Modules[moduleIndex];
                FloatCurve curve;
                bool airBreather;
                if (!TryGetCurve(module, out curve, out airBreather)) continue;
                if (curve == null || curve.Curve == null) continue;
                string key = "isp/" + moduleIndex;
                snapshot.Curves[key] = UpgradeSnapshot.CloneCurve(curve);
                snapshot.Metadata[key] = module.moduleName;
                snapshot.Metadata[key + "/airBreather"] = airBreather.ToString();
                for (int i = 0; i < curve.Curve.length; i++) snapshot.Scalars[key + "/" + i] = curve.Curve[i].value;
            }
            return snapshot;
        }

        public override bool Apply(Part part, UpgradeDefinition definition, int level, UpgradeSnapshot snapshot)
        {
            if (snapshot == null) return false;
            KRnDModule module = KRnD.getKRnDModule(part);
            int vacuumLevel = module == null ? (definition.Id == KRnDUpgrade.ISP_VAC ? level : 0) : module.GetUpgradeLevel(KRnDUpgrade.ISP_VAC);
            int atmosphereLevel = module == null ? (definition.Id == KRnDUpgrade.ISP_ATM ? level : 0) : module.GetUpgradeLevel(KRnDUpgrade.ISP_ATM);
            UpgradeDefinition vacuumDefinition;
            UpgradeDefinition atmosphereDefinition;
            UpgradeRegistry.Instance.TryGetDefinition(KRnDUpgrade.ISP_VAC, out vacuumDefinition);
            UpgradeRegistry.Instance.TryGetDefinition(KRnDUpgrade.ISP_ATM, out atmosphereDefinition);
            if (vacuumDefinition != null) vacuumDefinition = UpgradeRegistry.Instance.ResolveDefinition(part, vacuumDefinition);
            if (atmosphereDefinition != null) atmosphereDefinition = UpgradeRegistry.Instance.ResolveDefinition(part, atmosphereDefinition);
            double vacuumMultiplier = vacuumDefinition == null ? 1d : vacuumDefinition.GetMultiplier(vacuumLevel);
            double atmosphereMultiplier = atmosphereDefinition == null ? 1d : atmosphereDefinition.GetMultiplier(atmosphereLevel);
            bool applied = false;

            if (part == null || part.Modules == null) return false;
            for (int moduleIndex = 0; moduleIndex < part.Modules.Count; moduleIndex++)
            {
                PartModule partModule = part.Modules[moduleIndex];
                FloatCurve currentCurve;
                bool airBreather;
                if (!TryGetCurve(partModule, out currentCurve, out airBreather)) continue;
                string key = "isp/" + moduleIndex;
                FloatCurve original;
                if (!snapshot.Curves.TryGetValue(key, out original) ||
                    !SnapshotModuleMatches(part, definition, partModule, snapshot, key)) continue;
                var updated = new FloatCurve();
                for (int i = 0; i < original.Curve.length; i++)
                {
                    Keyframe frame = original.Curve[i];
                    double pressure = frame.time;
                    double multiplier;
                    if (airBreather && original.Curve.length == 1) multiplier = atmosphereMultiplier;
                    else if (pressure <= 0d) multiplier = vacuumMultiplier;
                    else if (pressure >= 1d) multiplier = atmosphereMultiplier;
                    else multiplier = (1d - pressure) * vacuumMultiplier + pressure * atmosphereMultiplier;
                    updated.Add(frame.time, (float)Math.Max(0d, frame.value * multiplier),
                        (float)(frame.inTangent * multiplier), (float)(frame.outTangent * multiplier));
                }
                SetCurve(partModule, updated);
                applied = true;
            }
            return applied;
        }

        public override UpgradePreview CreatePreview(Part part, UpgradeDefinition definition, int currentLevel, int nextLevel, UpgradeSnapshot snapshot)
        {
            if (snapshot == null || snapshot.Curves.Count == 0) return base.CreatePreview(part, definition, currentLevel, nextLevel, snapshot);
            var values = new List<double>();
            foreach (KeyValuePair<string, FloatCurve> item in snapshot.Curves)
            {
                FloatCurve curve = item.Value;
                if (curve.Curve.length == 0) continue;
                string airText;
                bool airBreather;
                if (!snapshot.Metadata.TryGetValue(item.Key + "/airBreather", out airText) ||
                    !Boolean.TryParse(airText, out airBreather)) airBreather = false;
                if (definition.Id == KRnDUpgrade.ISP_VAC && airBreather && curve.Curve.length == 1) continue;
                values.Add(definition.Id == KRnDUpgrade.ISP_ATM && airBreather && curve.Curve.length == 1
                    ? curve.Curve[0].value
                    : curve.Evaluate(definition.Id == KRnDUpgrade.ISP_ATM ? 1f : 0f));
            }
            if (values.Count == 0) return base.CreatePreview(part, definition, currentLevel, nextLevel, snapshot);
            double original = values.Average();
            double current = definition.CalculateValue(original, currentLevel);
            double next = definition.CalculateValue(original, nextLevel);
            return new UpgradePreview(definition.FormatValue(current), definition.FormatValue(next), FormatImprovement(definition, nextLevel), !NearlyEqual(current, next));
        }

        private static bool TryGetCurve(PartModule module, out FloatCurve curve, out bool airBreather)
        {
            ModuleEngines engine = module as ModuleEngines;
            if (engine != null)
            {
                curve = engine.atmosphereCurve;
                airBreather = engine.engineType == EngineType.Turbine || engine.engineType == EngineType.Piston ||
                    engine.engineType == EngineType.ScramJet;
                return true;
            }
            ModuleRCS rcs = module as ModuleRCS;
            if (rcs != null)
            {
                curve = rcs.atmosphereCurve;
                airBreather = false;
                return true;
            }
            curve = null;
            airBreather = false;
            return false;
        }

        private static void SetCurve(PartModule module, FloatCurve curve)
        {
            ModuleEngines engine = module as ModuleEngines;
            if (engine != null) engine.atmosphereCurve = curve;
            else
            {
                ModuleRCS rcs = module as ModuleRCS;
                if (rcs != null) rcs.atmosphereCurve = curve;
            }
        }
    }

    internal sealed class ManufacturingCostAdapter : UpgradeAdapterBase
    {
        public ManufacturingCostAdapter(string id) : base(id) { }

        public override bool IsApplicable(Part part, UpgradeDefinition definition)
        {
            return part != null && part.partInfo != null && part.partInfo.cost > 0;
        }

        public override UpgradeSnapshot CaptureBaseValues(Part part, UpgradeDefinition definition)
        {
            var snapshot = new UpgradeSnapshot();
            if (part != null && part.partInfo != null)
            {
                snapshot.Scalars["cost"] = part.partInfo.cost;
                if (part.partInfo.partPrefab == part && part.partInfo.Variants != null)
                {
                    for (int i = 0; i < part.partInfo.Variants.Count; i++)
                    {
                        PartVariant variant = part.partInfo.Variants[i];
                        snapshot.Scalars["variant/" + i] = variant.Cost;
                        snapshot.Metadata["variant/" + i] = variant.Name;
                    }
                }
            }
            return snapshot;
        }

        public override bool Apply(Part part, UpgradeDefinition definition, int level, UpgradeSnapshot snapshot)
        {
            if (part == null || part.partInfo == null || snapshot == null || !snapshot.Scalars.ContainsKey("cost")) return false;
            // AvailablePart is shared by loaded vessels. Flight instances do not have a purchase
            // price, so never let a historic vessel overwrite the catalog/editor price.
            if (part.partInfo.partPrefab != part) return true;
            double multiplier = definition.GetMultiplier(level);
            part.partInfo.cost = (int)Math.Round(definition.CalculateValue(snapshot.Scalars["cost"], level));
            if (part.partInfo.Variants != null)
            {
                for (int i = 0; i < part.partInfo.Variants.Count; i++)
                {
                    string key = "variant/" + i;
                    double original;
                    string name;
                    if (!snapshot.Scalars.TryGetValue(key, out original) || !snapshot.Metadata.TryGetValue(key, out name) ||
                        !String.Equals(name, part.partInfo.Variants[i].Name, StringComparison.Ordinal)) continue;
                    part.partInfo.Variants[i].Cost = (float)(original * multiplier);
                }
            }
            return true;
        }

        public override UpgradePreview CreatePreview(Part part, UpgradeDefinition definition, int currentLevel, int nextLevel, UpgradeSnapshot snapshot)
        {
            if (snapshot == null || !snapshot.Scalars.ContainsKey("cost"))
                return base.CreatePreview(part, definition, currentLevel, nextLevel, snapshot);
            double current = Math.Round(definition.CalculateValue(snapshot.Scalars["cost"], currentLevel));
            double next = Math.Round(definition.CalculateValue(snapshot.Scalars["cost"], nextLevel));
            return new UpgradePreview(definition.FormatValue(current), definition.FormatValue(next),
                FormatImprovement(definition, nextLevel), !NearlyEqual(current, next));
        }
    }
}
