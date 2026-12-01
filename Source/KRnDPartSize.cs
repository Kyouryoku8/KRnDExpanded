using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace KRnD
{
    public partial class KRnDModule
    {
        public const int MaxPartSize = 5;

        [KSPField(isPersistant = true, guiActiveEditor = true, guiName = "Part Size")]
        public int partSize = 1;

        [KSPField]
        public int partSize_scienceCost = 50;
        [KSPField]
        public float partSize_costScale = 2f;

        private int appliedSize = 1;
        internal bool HasResized { get; private set; }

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
                    return upgrade.unlockedSize;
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
                Fields[nameof(partSize)].guiActiveEditor = false;
                return;
            }

            ApplyPartSize(false);
            if (partSize > 1 && KRnD.originalStats != null)
                KRnD.updatePart(part, false);
            RefreshPartSizeMenu();
        }

        internal void RefreshPartSizeMenu()
        {
            if (!HighLogic.LoadedSceneIsEditor)
                return;

            Fields[nameof(partSize)].guiActiveEditor = CanResize && UnlockedPartSize > 1;
            Events[nameof(IncreasePartSize)].guiActiveEditor = CanResize && partSize < UnlockedPartSize;
            Events[nameof(DecreasePartSize)].guiActiveEditor = CanResize && partSize > 1;
        }

        [KSPEvent(guiActiveEditor = false, guiName = "Increase Part Size")]
        public void IncreasePartSize()
        {
            ChangePartSize(partSize + 1);
        }

        [KSPEvent(guiActiveEditor = false, guiName = "Decrease Part Size")]
        public void DecreasePartSize()
        {
            ChangePartSize(partSize - 1);
        }

        private void ChangePartSize(int size)
        {
            if (!HighLogic.LoadedSceneIsEditor || KRnD.getKRnDModule(part) != this ||
                !CanResize || size < 1 || size > UnlockedPartSize || size == partSize)
                return;

            ResizeEditorPart(size);
            foreach (Part counterpart in part.symmetryCounterparts)
            {
                KRnDModule research = KRnD.getKRnDModule(counterpart);
                if (research != null && research.CanResize && research.UnlockedPartSize >= size)
                    research.ResizeEditorPart(size);
            }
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
            part.breakingForce *= area;
            part.breakingTorque *= volume;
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
            HasResized = true;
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
                if (generator != null)
                {
                    foreach (ModuleResource input in generator.resHandler.inputResources)
                        input.rate *= volume;
                }

                var converter = module as ModuleResourceConverter;
                if (converter != null)
                {
                    for (int i = 0; i < converter.inputList.Count; i++)
                    {
                        ResourceRatio input = converter.inputList[i];
                        input.Ratio *= volume;
                        converter.inputList[i] = input;
                    }
                    converter.DirtyFlag = true;
                }

                // KSP's stock lab can process and store more data without multiplying a
                // single experiment's science reward. Scale the running power draw as well.
                if (module.moduleName == "ModuleScienceLab")
                {
                    ScaleNumber(module, "dataStorage", volume);
                    ScaleNumber(module, "interactionRange", linear);
                }
                if (module.moduleName == "ModuleScienceConverter")
                {
                    ScaleNumber(module, "powerRequirement", volume);
                    ScaleNumber(module, "scienceCap", volume);
                    ScaleNumber(module, "dataProcessingMultiplier", volume);
                }
                if (module.moduleName == "ModuleResourceIntake")
                    ScaleNumber(module, "area", area);
                if (module.moduleName == "ModuleDataTransmitter")
                    ScaleNumber(module, "antennaPower", area);
                if (module.moduleName == "ModuleLiftingSurface" || module.moduleName == "ModuleControlSurface")
                    ScaleNumber(module, "deflectionLiftCoeff", area);
                if (module.moduleName == "ModuleDockingNode")
                {
                    ScaleNumber(module, "acquireRange", linear);
                    ScaleNumber(module, "captureRange", linear);
                    ScaleNumber(module, "acquireForce", area);
                    ScaleNumber(module, "undockEjectionForce", area);
                }
                if (module.moduleName == "ModuleDecouple" || module.moduleName == "ModuleAnchoredDecoupler")
                    ScaleNumber(module, "ejectionForce", volume);
                if (module.moduleName == "ModuleAlternator")
                {
                    ScaleNumber(module, "outputRate", volume);
                    if (module.resHandler != null)
                        foreach (ModuleResource output in module.resHandler.outputResources)
                            output.rate *= volume;
                }
                if (module.moduleName == "ModuleResourceHarvester")
                    ScaleNumber(module, "ImpactRange", linear);
                if (module.moduleName == "ModuleActiveRadiator" && module.resHandler != null)
                    foreach (ModuleResource input in module.resHandler.inputResources)
                        input.rate *= area;
                if (module.moduleName == "ModuleReactionWheel")
                {
                    if (module.resHandler != null)
                        foreach (ModuleResource input in module.resHandler.inputResources)
                            input.rate *= volume;
                }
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

        internal void UpdateOtherResourceCapacities(PartStats baseline, PartResource electricCharge,
            List<PartResource> fuelResources)
        {
            foreach (PartResource resource in part.Resources)
            {
                if (resource == electricCharge || (fuelResources != null && fuelResources.Contains(resource)))
                    continue;
                double capacity;
                if (!baseline.resourceCapacities.TryGetValue(resource.resourceName, out capacity))
                    continue;
                // Preserve absolute amounts in flight and respect fill sliders in the editor.
                double previousCapacity = resource.maxAmount;
                capacity *= PartVolumeScale;
                if (!HighLogic.LoadedSceneIsFlight && previousCapacity > 0)
                    resource.amount *= capacity / previousCapacity;
                resource.maxAmount = capacity;
                resource.amount = Math.Min(resource.amount, capacity);
            }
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
            double dryCost = Math.Max(0, part.partInfo.cost - originalResourceCost) + variantCost;
            return (float)(dryCost * (PartVolumeScale - 1f) + currentResourceCost - originalResourceCost);
        }

        public float GetModuleMass(float defaultMass, ModifierStagingSituation situation)
        {
            if (appliedSize <= 1 || part == null || part.variants == null || part.variants.SelectedVariant == null)
                return 0f;
            // The main mass is assigned from the original part stats. KSP adds the
            // selected variant's own mass independently.
            return part.variants.SelectedVariant.Mass * (PartVolumeScale - 1f);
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
}
