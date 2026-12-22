using System;
using System.Collections;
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
        private bool restoringEditorNodes;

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
            if (size == partSize) return;

            var fill = new Dictionary<string, double>(StringComparer.Ordinal);
            foreach (PartResource resource in part.Resources)
                if (resource.maxAmount > 0)
                    fill[resource.resourceName] = resource.amount / resource.maxAmount;

            partSize = size;
            ApplyPartSize(true);
            KRnD.updatePart(part, true);
            bool refreshedTankSwitch = UpdateB9TankScale(true);

            foreach (PartResource resource in part.Resources)
            {
                double fraction;
                if (fill.TryGetValue(resource.resourceName, out fraction))
                    resource.amount = resource.maxAmount * fraction;
            }
            if (refreshedTankSwitch) GameEvents.onPartResourceListChange.Fire(part);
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

            RefreshAttachmentNodes(part.variants == null ? null : part.variants.SelectedVariant,
                partSize, linear, moveAttachedParts);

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
            if (!moveAttachedParts) UpdateB9TankScale(false);
        }

        private const string B9SwitchType = "B9PartSwitch.ModuleB9PartSwitch";

        internal static bool IsB9ManagedResource(Part part, string resourceName)
        {
            foreach (PartModule module in part.Modules)
            {
                Type type = module.GetType();
                if (type.FullName != B9SwitchType) continue;

                var names = type.GetProperty("ManagedResourceNames")?.GetValue(module, null) as IEnumerable<string>;
                if (names == null) continue;
                foreach (string name in names)
                    if (String.Equals(name, resourceName, StringComparison.Ordinal)) return true;
            }
            return false;
        }

        private bool UpdateB9TankScale(bool refreshVolumes)
        {
            List<PartModule> tankSwitches = null;
            foreach (PartModule module in part.Modules)
            {
                Type type = module.GetType();
                if (type.FullName != B9SwitchType ||
                    !(type.GetProperty("ManagesResources")?.GetValue(module, null) is true)) continue;

                // B9 uses this compatibility field to scale subtype and child tank volumes.
                FieldInfo scale = type.GetField("scale", BindingFlags.Instance | BindingFlags.NonPublic);
                if (scale == null || scale.FieldType != typeof(float) ||
                    type.GetMethod("UpdateVolume", Type.EmptyTypes) == null) continue;

                scale.SetValue(module, (float)appliedSize);
                if (!refreshVolumes) continue;
                if (tankSwitches == null) tankSwitches = new List<PartModule>();
                tankSwitches.Add(module);
            }

            // At load, B9 applies the scale during its own startup and preserves saved amounts.
            if (tankSwitches == null) return false;
            foreach (PartModule module in tankSwitches)
                module.GetType().GetMethod("UpdateVolume", Type.EmptyTypes).Invoke(module, null);
            return true;
        }

        private IEnumerator RestoreEditorNodesAfterLoad()
        {
            // Stock and variant modules can restore node geometry after OnStart.
            yield return null;
            if (part != null && appliedSize > 1 && part.partInfo != null && part.partInfo.partPrefab != part)
            {
                PartVariant variant = part.variants == null ? null : part.variants.SelectedVariant;
                RefreshAttachmentNodes(variant, appliedSize, 1f, false);
            }
            restoringEditorNodes = false;
        }

        internal void RefreshVariantAttachmentNodes(PartVariant variant)
        {
            if (appliedSize > 1 && part.partInfo != null && part.partInfo.partPrefab != part)
                RefreshAttachmentNodes(variant, appliedSize, 1f, HighLogic.LoadedSceneIsEditor && !restoringEditorNodes);
        }

        private void RefreshAttachmentNodes(PartVariant variant, int size, float relative, bool moveAttachedParts)
        {
            Part prefab = part.partInfo.partPrefab;
            if (prefab == null || prefab == part) return;

            // Capture parent and child positions before moving either side. KSP's
            // editor hierarchy can move the child automatically with its parent.
            Vector3 partPosition = part.transform.position;
            Vector3 parentShift = Vector3.zero;
            var childPositions = moveAttachedParts ? new Dictionary<Part, Vector3>() : null;
            if (moveAttachedParts)
            {
                foreach (Part child in part.children)
                {
                    Vector3 target = child.transform.position;
                    AttachNode surface = child.srfAttachNode;
                    if (relative != 1f && surface != null && surface.attachedPart == part)
                    {
                        Vector3 contact = part.transform.InverseTransformPoint(
                            child.transform.TransformPoint(surface.position));
                        target += part.transform.TransformVector(contact * (relative - 1f));
                    }
                    childPositions.Add(child, target);
                }
            }

            var variantNodes = variant == null ? null : variant.AttachNodes;
            var nodeOccurrences = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (AttachNode node in part.attachNodes)
            {
                if (node == part.srfAttachNode) continue;
                string id = node.id ?? "";
                int index;
                nodeOccurrences.TryGetValue(id, out index);
                nodeOccurrences[id] = index + 1;
                AttachNode original = FindNode(prefab.attachNodes, id, index);
                AttachNode variantNode = FindNode(variantNodes, id, index);
                UpdateAttachmentNode(node, original, variantNode, size, relative, childPositions, ref parentShift);
            }
            if (part.srfAttachNode != null)
            {
                AttachNode variantNode = variant == null ? null : variant.SrfAttachNode;
                UpdateAttachmentNode(part.srfAttachNode, prefab.srfAttachNode, variantNode,
                    size, relative, childPositions, ref parentShift);
            }

            if (!moveAttachedParts) return;
            part.transform.position = partPosition + parentShift;
            foreach (var child in childPositions)
                child.Key.transform.position = child.Value + parentShift;
        }

        private static AttachNode FindNode(IEnumerable<AttachNode> nodes, string id, int index)
        {
            if (nodes == null) return null;
            foreach (AttachNode node in nodes)
            {
                if (!String.Equals(node.id ?? "", id, StringComparison.Ordinal)) continue;
                if (index-- == 0) return node;
            }
            return null;
        }

        private void UpdateAttachmentNode(AttachNode node, AttachNode original, AttachNode variantNode, int size, float relative,
            Dictionary<Part, Vector3> childPositions, ref Vector3 parentShift)
        {
            Vector3 previousPosition = node.position;
            AttachNode geometry = variantNode ?? original;
            if (geometry != null)
            {
                node.position = geometry.position * size;
                node.originalPosition = (variantNode != null ? variantNode.position : original.originalPosition) * size;
            }
            else
            {
                // Some modules create their own nodes in flight or in the editor.
                node.position *= relative;
                node.originalPosition *= relative;
            }

            // Variant definitions may specify coordinates without strength or
            // offset values. Use the original hardware for those properties.
            if (original != null)
            {
                node.offset = original.offset * size;
                node.breakingForce = original.breakingForce * size * size;
                node.breakingTorque = original.breakingTorque * size * size * size;
            }
            else
            {
                node.offset *= relative;
                node.breakingForce *= relative * relative;
                node.breakingTorque *= relative * relative * relative;
            }
            if (childPositions == null || node.attachedPart == null) return;

            Vector3 shift = part.transform.TransformVector(node.position - previousPosition);
            Part attached = node.attachedPart;
            if (attached == part.parent)
            {
                // A part can expose both a stack node and a surface node. Its
                // active attachment mode determines which one anchors the part.
                if ((node == part.srfAttachNode) == (part.attachMode == AttachModes.SRF_ATTACH))
                    parentShift = -shift;
            }
            else if (childPositions.ContainsKey(attached) &&
                (attached.srfAttachNode == null || attached.srfAttachNode.attachedPart != part))
            {
                childPositions[attached] = attached.transform.position + shift;
            }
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
                if (!IsB9ManagedResource(part, resource.resourceName))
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
