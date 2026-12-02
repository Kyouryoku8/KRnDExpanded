using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace KRnD
{
    public partial class KRnDModule
    {
        public const int MaxPartSize = 5;

        [KSPField(isPersistant = true)]
        public int partSize = 1;

        [KSPField(guiName = "Part Size", guiUnits = "×", guiFormat = "F0")]
        [UI_FloatRange(minValue = 1f, maxValue = MaxPartSize, stepIncrement = 1f,
            affectSymCounterparts = UI_Scene.None)]
        public float partSizeSlider = 1f;

        [KSPField]
        public int partSize_scienceCost = 50;
        [KSPField]
        public float partSize_costScale = 2f;

        private int appliedSize = 1;

        internal int ResearchSize { get { return appliedSize; } }

        internal bool CanResize
        {
            get { return part != null && part.partTransform.Find("model") != null; }
        }

        internal float PartAreaScale
        {
            get { return appliedSize * appliedSize; }
        }

        internal float PartVolumeScale
        {
            get { return PartAreaScale * appliedSize; }
        }

        private int UnlockedPartSize
        {
            get
            {
                KRnDUpgrade upgrade;
                if (KRnD.upgrades != null &&
                    KRnD.upgrades.TryGetValue(KRnD.sanatizePartName(part.name), out upgrade))
                    return 1 + Math.Min(MaxPartSize - 1, upgrade.GetLevel(KRnDUpgrade.PART_SIZE));
                return 1;
            }
        }

        public override void OnStartBeforePartAttachJoint(StartState state)
        {
            base.OnStartBeforePartAttachJoint(state);
            if (HighLogic.LoadedSceneIsFlight)
                InitializePartSize();
        }

        private void InitializePartSize()
        {
            partSize = Mathf.Clamp(partSize, 1, MaxPartSize);
            if (KRnD.blacklistedParts == null || KRnD.getKRnDModule(part) != this || !CanResize)
            {
                Fields[nameof(partSizeSlider)].guiActiveEditor = false;
                return;
            }

            ApplyPartSize(false);
            if (partSize > 1 && KRnD.originalStats != null)
                KRnD.updatePart(part, false);
            RefreshPartSizeMenu();
        }

        internal void RefreshPartSizeMenu()
        {
            if (!HighLogic.LoadedSceneIsEditor || part == null ||
                (part.partInfo != null && part.partInfo.partPrefab == part))
                return;

            BaseField field = Fields[nameof(partSizeSlider)];
            var slider = field.uiControlEditor as UI_FloatRange;
            if (slider == null) return;

            int unlockedSize = UnlockedPartSize;
            bool visible = CanResize && unlockedSize > 1;
            bool rebuild = field.guiActiveEditor != visible || slider.maxValue != unlockedSize;
            partSizeSlider = partSize;
            slider.maxValue = unlockedSize;
            slider.onFieldChanged = OnPartSizeChanged;
            field.guiActiveEditor = visible;
            if (rebuild) MonoUtilities.RefreshContextWindows(part);
        }

        private void OnPartSizeChanged(BaseField field, object previousValue)
        {
            int requested = Mathf.Clamp(Mathf.RoundToInt(partSizeSlider), 1, UnlockedPartSize);
            ChangePartSize(requested);
            partSizeSlider = partSize;
        }

        private void ChangePartSize(int size)
        {
            if (!HighLogic.LoadedSceneIsEditor || KRnD.getKRnDModule(part) != this ||
                !CanResize || size < 1 || size > UnlockedPartSize || size == partSize)
                return;

            ResizeEditorPart(size);
            KRnDGUI.selectedPart = part;
            foreach (Part counterpart in part.symmetryCounterparts)
            {
                KRnDModule research = KRnD.getKRnDModule(counterpart);
                if (research != null && research.CanResize && research.UnlockedPartSize >= size)
                    research.ResizeEditorPart(size);
            }
            if (EditorLogic.fetch != null && EditorLogic.fetch.ship != null)
                GameEvents.onEditorShipModified.Fire(EditorLogic.fetch.ship);
        }

        private void ResizeEditorPart(int size)
        {
            var fill = new Dictionary<PartResource, double>();
            foreach (PartResource resource in part.Resources)
                if (resource.maxAmount > 0)
                    fill[resource] = resource.amount / resource.maxAmount;

            partSize = size;
            ApplyPartSize(true);
            KRnD.updatePart(part, true);

            foreach (var entry in fill)
                entry.Key.amount = entry.Key.maxAmount * entry.Value;
            RefreshPartSizeMenu();
        }

        private void ApplyPartSize(bool moveAttachedParts)
        {
            if (partSize == appliedSize)
                return;

            Transform model = part.partTransform.Find("model");
            if (model == null)
                return;

            float linear = (float)partSize / appliedSize;
            float area = linear * linear;
            float volume = area * linear;
            Part prefab = part.partInfo.partPrefab;
            Transform baseModel = prefab.partTransform.Find("model");
            if (baseModel != null)
            {
                Vector3 current = model.localScale;
                Vector3 baseline = baseModel.localScale;
                model.localScale = new Vector3(
                    Mathf.Sign(current.x) * Mathf.Abs(baseline.x),
                    Mathf.Sign(current.y) * Mathf.Abs(baseline.y),
                    Mathf.Sign(current.z) * Mathf.Abs(baseline.z)) * partSize;
            }
            part.rescaleFactor = prefab.rescaleFactor * partSize;
            part.CoMOffset *= linear;
            part.CoPOffset *= linear;
            part.CoLOffset *= linear;
            part.explosionPotential *= volume;

            foreach (AttachNode node in part.attachNodes)
                ScaleNode(node, linear, moveAttachedParts);
            if (part.srfAttachNode != null)
                ScaleNode(part.srfAttachNode, linear, moveAttachedParts);

            if (moveAttachedParts)
            {
                foreach (Part child in part.children)
                {
                    AttachNode surface = child.srfAttachNode;
                    if (surface == null || surface.attachedPart != part)
                        continue;
                    Vector3 contact = part.transform.InverseTransformPoint(
                        child.transform.TransformPoint(surface.position));
                    child.transform.position += part.transform.TransformVector(contact * (linear - 1f));
                }
            }

            foreach (DragCube cube in part.DragCubes.Cubes)
            {
                cube.Size *= linear;
                cube.Center *= linear;
                for (int i = 0; i < cube.Area.Length; i++)
                    cube.Area[i] *= area;
                for (int i = 0; i < cube.Depth.Length; i++)
                    cube.Depth[i] *= linear;
            }
            if (part.DragCubes.Cubes.Count > 0)
                part.DragCubes.ForceUpdate(true, true);

            ScaleModuleProperties(linear, area, volume);
            appliedSize = partSize;
        }

        private void ScaleNode(AttachNode node, float scale, bool moveAttachedParts)
        {
            Vector3 previous = node.position;
            node.position *= scale;
            node.originalPosition *= scale;
            node.offset *= scale;
            node.breakingForce *= scale * scale;
            node.breakingTorque *= scale * scale * scale;
            if (!moveAttachedParts || node.attachedPart == null)
                return;

            Vector3 delta = part.transform.TransformVector(node.position - previous);
            if (node.attachedPart == part.parent)
                part.transform.position -= delta;
            else
                node.attachedPart.transform.position += delta;
        }

        private void ScaleModuleProperties(float linear, float area, float volume)
        {
            foreach (PartModule module in part.Modules)
            {
                var generator = module as ModuleGenerator;
                if (generator != null && generator.resHandler != null)
                {
                    foreach (ModuleResource input in generator.resHandler.inputResources)
                        input.rate *= volume;
                }

                var engine = module as ModuleEngines;
                if (engine != null) engine.minFuelFlow *= volume;

                if (module.moduleName == "ModuleScienceLab")
                    ScaleNumber(module, "interactionRange", linear);
                if (module is ModuleControlSurface)
                    ScaleNumber(module, "deflectionLiftCoeff", area);
                if (module.moduleName == "ModuleDockingNode")
                {
                    ScaleNumber(module, "acquireRange", linear);
                    ScaleNumber(module, "captureRange", linear);
                    ScaleNumber(module, "acquireForce", area);
                    ScaleNumber(module, "undockEjectionForce", area);
                }
                if (module.moduleName == "ModuleResourceHarvester")
                    ScaleNumber(module, "ImpactRange", linear);
                if (module.moduleName == "ModuleAlternator")
                    ScaleNumber(module, "outputRate", volume);
            }
        }

        private static void ScaleNumber(PartModule module, string name, float factor)
        {
            FieldInfo field = module.GetType().GetField(name);
            if (field == null)
                return;

            if (field.FieldType == typeof(float))
                field.SetValue(module, (float)field.GetValue(module) * factor);
            else if (field.FieldType == typeof(double))
                field.SetValue(module, (double)field.GetValue(module) * factor);
            else if (field.FieldType == typeof(int))
                field.SetValue(module, Mathf.RoundToInt((int)field.GetValue(module) * factor));
        }

        internal static double SizeFactor(Part part, int exponent)
        {
            if (exponent == 0) return 1d;
            KRnDModule module = KRnD.getKRnDModule(part);
            if (module == null) return 1d;
            if (exponent == 1) return module.appliedSize;
            if (exponent == 2) return module.PartAreaScale;
            return module.PartVolumeScale;
        }

        public float GetModuleCost(float defaultCost, ModifierStagingSituation situation)
        {
            if (appliedSize <= 1 || part == null || part.partInfo == null || part.partInfo.partPrefab == null)
                return 0f;

            PartStats baseline;
            if (KRnD.originalStats == null ||
                !KRnD.originalStats.TryGetValue(KRnD.sanatizePartName(part.name), out baseline))
                return 0f;
            double originalResourceCost = baseline.originalResourceCost;

            double currentResourceCost = 0;
            foreach (PartResource resource in part.Resources)
                currentResourceCost += resource.maxAmount * resource.info.unitCost;

            PartVariant variant = part.variants == null ? null : part.variants.SelectedVariant;
            double variantCost = variant == null ? 0 : variant.Cost;
            double catalogCost = part.partInfo.cost;
            double researchedCost = catalogCost;
            double researchedVariantCost = variantCost;
            UpgradeDefinition definition;
            UpgradeSnapshot snapshot;
            var registry = UpgradeRegistry.Instance;
            if (registry.TryGetDefinition("manufacturingCost", out definition) && definition.Enabled &&
                baseline.TryGetSnapshot(definition.Id, out snapshot))
            {
                int level = AppliedUpgradeLevel(definition);
                researchedCost = Math.Round(definition.CalculateValue(snapshot.Scalars["cost"], level));
                double originalVariantCost;
                if (TryGetVariantValue(snapshot, variant, out originalVariantCost))
                    researchedVariantCost = originalVariantCost * definition.GetMultiplier(level);
            }
            double dryCost = Math.Max(0, researchedCost - originalResourceCost) + researchedVariantCost;
            return (float)(dryCost * PartVolumeScale + currentResourceCost - catalogCost - variantCost);
        }

        public float GetModuleMass(float defaultMass, ModifierStagingSituation situation)
        {
            if (part == null || part.variants == null || part.variants.SelectedVariant == null)
                return 0f;
            PartVariant variant = part.variants.SelectedVariant;
            UpgradeDefinition definition;
            UpgradeSnapshot snapshot;
            double originalMass;
            var registry = UpgradeRegistry.Instance;
            if (!registry.TryGetDefinition(KRnDUpgrade.DRY_MASS, out definition) || !definition.Enabled ||
                !KRnD.TryGetSnapshot(part, definition.Id, out snapshot) ||
                !TryGetVariantValue(snapshot, variant, out originalMass))
                return variant.Mass * (PartVolumeScale - 1f);

            definition = registry.ResolveDefinition(part, definition);
            int level = AppliedUpgradeLevel(definition);
            double multiplier = legacyDryMass ? definition.GetLegacyMultiplier(level) : definition.GetMultiplier(level);
            // KSP already adds the catalog variant mass, which is based on the 1×
            // research. Apply the difference for this instance's own research.
            return (float)(originalMass * multiplier * PartVolumeScale - variant.Mass);
        }

        private int AppliedUpgradeLevel(UpgradeDefinition definition)
        {
            int level = GetUpgradeLevel(definition.Id);
            return definition.MaximumLevel.HasValue ? Math.Min(level, definition.MaximumLevel.Value) : level;
        }

        private static bool TryGetVariantValue(UpgradeSnapshot snapshot, PartVariant variant, out double original)
        {
            original = 0d;
            if (variant == null) return false;
            foreach (var entry in snapshot.Metadata)
                if (entry.Key.StartsWith("variant/", StringComparison.Ordinal) &&
                    String.Equals(entry.Value, variant.Name, StringComparison.Ordinal))
                    return snapshot.Scalars.TryGetValue(entry.Key, out original);
            return false;
        }

        public ModifierChangeWhen GetModuleMassChangeWhen()
        {
            return ModifierChangeWhen.CONSTANTLY;
        }

        public ModifierChangeWhen GetModuleCostChangeWhen()
        {
            return ModifierChangeWhen.CONSTANTLY;
        }
    }
    internal sealed class PartSizeResearchAdapter : UpgradeAdapterBase
    {
        public PartSizeResearchAdapter(string id) : base(id) { }

        public override bool IsApplicable(Part part, UpgradeDefinition definition)
        {
            KRnDModule module = KRnD.getKRnDModule(part);
            return module != null && module.CanResize;
        }

        public override UpgradeSnapshot CaptureBaseValues(Part part, UpgradeDefinition definition)
        {
            return new UpgradeSnapshot();
        }

        public override bool Apply(Part part, UpgradeDefinition definition, int level, UpgradeSnapshot snapshot)
        {
            // Research unlocks a tier. The placed part retains its chosen geometry.
            return IsApplicable(part, definition);
        }

        public override UpgradePreview CreatePreview(Part part, UpgradeDefinition definition, int currentLevel,
            int nextLevel, UpgradeSnapshot snapshot)
        {
            int current = 1 + Math.Min(currentLevel, KRnDModule.MaxPartSize - 1);
            int next = 1 + Math.Min(nextLevel, KRnDModule.MaxPartSize - 1);
            return new UpgradePreview(current + "×", next + "×",
                next * next + "× area, " + next * next * next + "× volume", current != next);
        }
    }

    internal sealed class JointStiffnessAdapter : UpgradeAdapterBase
    {
        public JointStiffnessAdapter(string id) : base(id) { }

        public override bool IsApplicable(Part part, UpgradeDefinition definition)
        {
            return KRnD.getKRnDModule(part) != null;
        }

        public override UpgradeSnapshot CaptureBaseValues(Part part, UpgradeDefinition definition)
        {
            var snapshot = new UpgradeSnapshot();
            snapshot.Scalars["springMultiplier"] = 1d;
            snapshot.CostBasis = Math.Max(1d, part.breakingForce);
            return snapshot;
        }

        public override bool Apply(Part part, UpgradeDefinition definition, int level, UpgradeSnapshot snapshot)
        {
            KRnDModule module = KRnD.getKRnDModule(part);
            if (module == null) return false;
            module.jointStiffnessFactor = (float)definition.GetMultiplier(level);
            return true;
        }
    }
}
