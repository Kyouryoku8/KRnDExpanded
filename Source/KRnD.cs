using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using UnityEngine;

namespace KRnD
{
    [KSPAddon(KSPAddon.Startup.SpaceCentre, true)]
    public class KRnD : MonoBehaviour
    {
        private static bool initialized;
        private static readonly HashSet<string> levelClampWarnings = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public static Dictionary<string, PartStats> originalStats;
        public static Dictionary<string, KRnDUpgrade> upgrades = new Dictionary<string, KRnDUpgrade>(StringComparer.OrdinalIgnoreCase);
        public static List<string> fuelResources = new List<string>(); // Retained for source compatibility.
        public static List<string> blacklistedParts;

        private static string BlacklistFile { get { return Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location) + "/../PluginData/blacklist.cfg"; } }

        public static KRnDModule getKRnDModule(Part part)
        {
            if (part == null || part.Modules == null) return null;
            string name = sanatizePartName(part.name);
            if (blacklistedParts != null && blacklistedParts.Contains(name)) return null;
            for (int i = 0; i < part.Modules.Count; i++)
            {
                KRnDModule module = part.Modules[i] as KRnDModule;
                if (module != null) return module;
            }
            return null;
        }

        public static string sanatizePartName(string partName)
        {
            return String.IsNullOrEmpty(partName) ? partName : Regex.Replace(partName, @" \(.*\)$", "");
        }

        // Public wrappers preserve the progression API used by existing integrations.
        public static float calculateImprovementFactor(float baseImprovement, float improvementScale, int level)
        {
            double value = UpgradeMath.CalculateImprovement(Math.Abs(baseImprovement), improvementScale, level);
            if (baseImprovement < 0f) value = -value;
            if (value < -0.9d) value = -0.9d;
            return (float)Math.Round(value, 4);
        }

        public static int calculateScienceCost(int baseCost, float costScale, int level)
        {
            return UpgradeMath.CalculateScienceCost(baseCost, costScale, level);
        }

        public static KRnDUpgrade GetResearch(Part part)
        {
            KRnDUpgrade research;
            return part != null && upgrades.TryGetValue(sanatizePartName(part.name), out research)
                ? research : new KRnDUpgrade();
        }

        public static bool updatePart(Part part, bool updateToLatestModel)
        {
            KRnDUpgrade levels = null;
            if (updateToLatestModel)
            {
                KRnDModule module = getKRnDModule(part);
                if (module != null)
                {
                    module.legacyDryMass = false;
                    levels = GetResearch(part).ForSize(module.ResearchSize);
                }
            }
            else
            {
                KRnDModule module = getKRnDModule(part);
                if (module != null) levels = module.getCurrentUpgrades();
            }
            return updatePart(part, levels ?? new KRnDUpgrade());
        }

        /// <summary>Idempotently applies every registered definition from pristine prefab snapshots.</summary>
        public static bool updatePart(Part part, KRnDUpgrade levels)
        {
            if (part == null) return false;
            try
            {
                KRnDModule module = getKRnDModule(part);
                if (module == null) return false;
                if (originalStats == null) return false;
                string partName = sanatizePartName(part.name);
                PartStats stats;
                if (!originalStats.TryGetValue(partName, out stats))
                {
                    Log.Error("[KRnD] No original snapshots for part '" + partName + "'.");
                    return false;
                }

                levels = levels ?? new KRnDUpgrade();
                module.SetUpgradeLevels(levels);
                bool applied = false;
                foreach (UpgradeDefinition stored in UpgradeRegistry.Instance.Definitions)
                {
                    if (!stored.Enabled) continue;
                    IUpgradeAdapter adapter;
                    UpgradeSnapshot snapshot;
                    if (!UpgradeRegistry.Instance.TryGetAdapter(stored.AdapterId, out adapter) || !stats.TryGetSnapshot(stored.Id, out snapshot)) continue;
                    UpgradeDefinition definition = UpgradeRegistry.Instance.ResolveDefinition(part, stored);
                    int requestedLevel = levels.GetLevel(definition.Id);
                    int appliedLevel = definition.MaximumLevel.HasValue ? Math.Min(requestedLevel, definition.MaximumLevel.Value) : requestedLevel;
                    if (appliedLevel != requestedLevel)
                    {
                        string warningKey = partName + "|" + definition.Id + "|" + requestedLevel;
                        if (levelClampWarnings.Add(warningKey))
                            Log.Warning("[KRnD] Clamped saved level " + requestedLevel + " to " + appliedLevel +
                                " for part '" + partName + "', upgrade '" + definition.Id + "'. The saved level is retained.");
                    }
                    try
                    {
                        applied |= adapter.Apply(part, definition, appliedLevel, snapshot);
                    }
                    catch (Exception ex)
                    {
                        Log.Error("[KRnD] Apply failed for part '" + partName + "', upgrade '" + definition.Id + "', adapter '" + adapter.Id + "': " + ex);
                    }
                }
                module.RefreshPartSizeMenu();
                return applied;
            }
            catch (Exception ex)
            {
                Log.Error("[KRnD] updatePart(" + part.name + ") failed: " + ex);
                return false;
            }
        }

        public static int updateGlobalParts()
        {
            int updated = 0;
            if (PartLoader.LoadedPartsList == null) return updated;
            for (int i = 0; i < PartLoader.LoadedPartsList.Count; i++)
            {
                AvailablePart availablePart = PartLoader.LoadedPartsList[i];
                if (RefreshCatalogPart(availablePart)) updated++;
            }
            return updated;
        }

        private static bool RefreshCatalogPart(AvailablePart availablePart)
        {
            try
            {
                bool applied = updatePart(availablePart.partPrefab, true);
                RefreshAvailablePartInfo(availablePart);
                return applied;
            }
            catch (Exception ex)
            {
                Log.Error("[KRnD] Catalog refresh failed for part '" + availablePart.name + "': " + ex);
                return false;
            }
        }

        private static void RefreshResearchedEditorParts(string partName, int size, bool sizeUnlock)
        {
            if (EditorLogic.fetch == null || EditorLogic.fetch.ship == null) return;
            foreach (Part candidate in EditorLogic.fetch.ship.parts)
            {
                if (!String.Equals(sanatizePartName(candidate.name), partName, StringComparison.OrdinalIgnoreCase))
                    continue;
                KRnDModule module = getKRnDModule(candidate);
                if (module == null) continue;
                if (sizeUnlock) module.RefreshPartSizeMenu();
                else if (module.ResearchSize == size) updatePart(candidate, true);
            }
        }

        public static void updateEditorVessel(Part rootPart = null)
        {
            if (rootPart == null && EditorLogic.fetch != null) rootPart = EditorLogic.RootPart;
            if (rootPart == null) return;
            updatePart(rootPart, true);
            for (int i = 0; i < rootPart.children.Count; i++) updateEditorVessel(rootPart.children[i]);
        }

        public static void updateVessel(Vessel vessel)
        {
            if (vessel == null || !vessel.isActiveVessel) return;
            for (int i = 0; i < vessel.parts.Count; i++)
            {
                Part part = vessel.parts[i];
                KRnDModule module = getKRnDModule(part);
                if (module == null) continue;
                if (vessel.situation == Vessel.Situations.PRELAUNCH)
                {
                    updatePart(part, true);
                }
                else if (module.upgradeToLatest > 0)
                {
                    module.upgradeToLatest = 0;
                    updatePart(part, true);
                }
                else updatePart(part, false);
            }
        }

        /// <summary>Validates, purchases, applies, refreshes, and only then deducts science.</summary>
        public static bool PurchaseUpgrade(Part part, string upgradeId, out string error)
        {
            return ResearchUpgrade(part, upgradeId, null, out error);
        }

        internal static bool ClaimUpgrade(Part part, string upgradeId, string missionId, out string error)
        {
            if (String.IsNullOrEmpty(missionId)) { error = "Select a challenge reward."; return false; }
            return ResearchUpgrade(part, upgradeId, missionId, out error);
        }

        private static bool ResearchUpgrade(Part part, string upgradeId, string missionId, out string error)
        {
            error = null;
            if (part == null) { error = "No part is selected."; return false; }
            var timer = System.Diagnostics.Stopwatch.StartNew();
            UpgradeDefinition stored;
            if (!UpgradeRegistry.Instance.TryGetDefinition(upgradeId, out stored) || !stored.Enabled)
            {
                error = "The upgrade definition is unavailable.";
                return false;
            }
            UpgradeDefinition definition = UpgradeRegistry.Instance.ResolveDefinition(part, stored);
            IUpgradeAdapter adapter;
            if (!UpgradeRegistry.Instance.TryGetAdapter(definition.AdapterId, out adapter) || !adapter.IsApplicable(part, definition))
            {
                error = "This upgrade does not apply to the selected part.";
                return false;
            }
            string partName = sanatizePartName(part.name);
            PartStats stats;
            UpgradeSnapshot snapshot;
            if (originalStats == null || !originalStats.TryGetValue(partName, out stats) || !stats.TryGetSnapshot(definition.Id, out snapshot))
            {
                error = "Original part values are unavailable.";
                return false;
            }

            KRnDUpgrade current = GetResearch(part);
            KRnDModule moduleForPart = getKRnDModule(part);
            if (moduleForPart == null) { error = "This part is unavailable."; return false; }
            int size = moduleForPart.ResearchSize;
            if (size > 1 + current.GetLevel(KRnDUpgrade.PART_SIZE))
            {
                error = "Research this part size first.";
                return false;
            }
            int nextLevel = current.GetResearchLevel(definition.Id, size) + 1;
            if (!definition.IsLevelAllowed(nextLevel))
            {
                error = "Maximum level reached.";
                return false;
            }
            UpgradePreview preview = adapter.CreatePreview(part, definition, nextLevel - 1, nextLevel, snapshot);
            if (!preview.ChangesValue)
            {
                error = String.IsNullOrEmpty(preview.UnavailableReason) ? "The configured cap has been reached." : preview.UnavailableReason;
                Log.Detail("[KRnD] Upgrade '" + definition.Id + "' on part '" + partName + "' is clamped at level " +
                    (nextLevel - 1) + "; purchase was not performed.");
                return false;
            }
            ResearchProgression.Mission reward = null;
            if (missionId == null)
            {
                error = ResearchProgression.LockReason(part, definition.Id, nextLevel);
                if (error != null) return false;
            }
            else
            {
                reward = ResearchProgression.AvailableReward(part, definition.Id, nextLevel, missionId);
                if (reward == null) { error = "This reward cannot grant the selected level."; return false; }
            }
            int cost = reward == null ? UpgradeRegistry.Instance.GetScienceCost(part, definition, nextLevel, snapshot) : 0;
            if (reward == null && (ResearchAndDevelopment.Instance == null || ResearchAndDevelopment.Instance.Science < cost))
            {
                error = "Not enough science.";
                return false;
            }

            KRnDUpgrade updated = current.clone();
            updated.SetResearchLevel(definition.Id, size, nextLevel);
            KRnDUpgrade previousLevels = moduleForPart.getCurrentUpgrades();
            moduleForPart.SetUpgradeLevels(updated.ForSize(size));
            if (!adapter.Apply(part, definition, nextLevel, snapshot))
            {
                moduleForPart.SetUpgradeLevels(previousLevels);
                error = "The stock field could not be updated; no science was spent.";
                return false;
            }

            upgrades[partName] = updated;
            if (reward != null) ResearchProgression.Claim(reward);
            bool sizeUnlock = definition.Id == KRnDUpgrade.PART_SIZE;
            double purchaseMs = timer.Elapsed.TotalMilliseconds;
            timer.Restart();
            if (size == 1 || sizeUnlock) RefreshCatalogPart(part.partInfo);
            double catalogMs = timer.Elapsed.TotalMilliseconds;
            timer.Restart();
            if (HighLogic.LoadedSceneIsEditor)
                RefreshResearchedEditorParts(partName, size, sizeUnlock);
            else if (HighLogic.LoadedSceneIsFlight && !sizeUnlock)
                updateVessel(FlightGlobals.ActiveVessel);
            double partsMs = timer.Elapsed.TotalMilliseconds;
            timer.Restart();
            if (HighLogic.LoadedSceneIsEditor && !sizeUnlock && EditorLogic.fetch != null && EditorLogic.fetch.ship != null)
            {
                try { GameEvents.onEditorShipModified.Fire(EditorLogic.fetch.ship); }
                catch (Exception ex) { Log.Warning("[KRnD] Editor cost refresh event failed: " + ex); }
            }
            double eventMs = timer.Elapsed.TotalMilliseconds;
            timer.Restart();
            if (reward == null) ResearchAndDevelopment.Instance.AddScience(-cost, TransactionReasons.RnDTechResearch);
            Log.Info(String.Format(CultureInfo.InvariantCulture,
                "[KRnD] Research {0} on {1} ({2}x): purchase {3:F1} ms, catalog {4:F1} ms, parts {5:F1} ms, editor event {6:F1} ms, science event {7:F1} ms.",
                definition.Id, partName, size, purchaseMs, catalogMs, partsMs, eventMs, timer.Elapsed.TotalMilliseconds));
            return true;
        }

        public static bool TryGetSnapshot(Part part, string upgradeId, out UpgradeSnapshot snapshot)
        {
            snapshot = null;
            PartStats stats;
            return part != null && originalStats != null && originalStats.TryGetValue(sanatizePartName(part.name), out stats) &&
                stats.TryGetSnapshot(upgradeId, out snapshot);
        }

        private static void RefreshAvailablePartInfo(AvailablePart availablePart)
        {
            if (availablePart == null || availablePart.partPrefab == null) return;
            Part prefab = availablePart.partPrefab;
            var used = new HashSet<int>();
            for (int infoIndex = 0; infoIndex < availablePart.moduleInfos.Count; infoIndex++)
            {
                AvailablePart.ModuleInfo info = availablePart.moduleInfos[infoIndex];
                for (int moduleIndex = 0; moduleIndex < prefab.Modules.Count; moduleIndex++)
                {
                    if (used.Contains(moduleIndex)) continue;
                    PartModule module = prefab.Modules[moduleIndex];
                    string displayName;
                    try { displayName = module.GetModuleDisplayName(); }
                    catch (Exception ex)
                    {
                        displayName = module.moduleName;
                        Log.Warning("[KRnD] Module display-name lookup failed for part '" + prefab.name +
                            "', module '" + module.moduleName + "': " + ex.Message);
                    }
                    bool krndInfo = module is KRnDModule && String.Equals(info.moduleName, "R&D", StringComparison.OrdinalIgnoreCase);
                    if (!krndInfo && !String.Equals(displayName, info.moduleName, StringComparison.OrdinalIgnoreCase) &&
                        !String.Equals(module.moduleName, info.moduleName, StringComparison.OrdinalIgnoreCase)) continue;
                    try
                    {
                        info.info = module is KRnDModule ? KRnDModule.GetInfo(prefab) : module.GetInfo();
                        string primaryInfo;
                        if (StockReflection.TryGetPrimaryField(module, out primaryInfo)) info.primaryInfo = primaryInfo;
                    }
                    catch (Exception ex)
                    {
                        Log.Warning("[KRnD] Catalog tooltip refresh failed for part '" + prefab.name +
                            "', module '" + module.moduleName + "': " + ex.Message);
                    }
                    used.Add(moduleIndex);
                    break;
                }
            }
            for (int infoIndex = 0; infoIndex < availablePart.resourceInfos.Count; infoIndex++)
            {
                AvailablePart.ResourceInfo info = availablePart.resourceInfos[infoIndex];
                for (int resourceIndex = 0; resourceIndex < prefab.Resources.Count; resourceIndex++)
                {
                    PartResource resource = prefab.Resources[resourceIndex];
                    if (!String.Equals(info.resourceName.Replace(" ", ""), resource.resourceName.Replace(" ", ""), StringComparison.OrdinalIgnoreCase)) continue;
                    info.info = resource.GetInfo();
                    info.primaryInfo = "<b>" + info.resourceName + ":</b> " + resource.maxAmount.ToString("0.##", CultureInfo.InvariantCulture);
                    break;
                }
            }
        }

        private void OnVesselChange(Vessel vessel) { updateVessel(vessel); }

        private void EditorPartEvent(ConstructionEventType eventType, Part part)
        {
            if (part == null) return;
            if (eventType == ConstructionEventType.PartPicked)
            {
                KRnDGUI.selectedPart = part;
                return;
            }
            if (eventType == ConstructionEventType.PartCreated || eventType == ConstructionEventType.PartAttached ||
                eventType == ConstructionEventType.PartDetached || eventType == ConstructionEventType.PartDragging)
            {
                KRnDGUI.selectedPart = part;
                updatePart(part, true);
                if (part.symmetryCounterparts != null)
                {
                    for (int i = 0; i < part.symmetryCounterparts.Count; i++)
                        updatePart(part.symmetryCounterparts[i], true);
                }
            }
        }

        private void OnVariantApplied(Part part, PartVariant variant)
        {
            if (part == null) return;
            KRnDModule module = getKRnDModule(part);
            if (module != null) module.RefreshVariantAttachmentNodes(variant);
            updatePart(part, HighLogic.LoadedSceneIsEditor);
            if (HighLogic.LoadedSceneIsEditor) updateEditorVessel();
        }

        public void Awake()
        {
            try
            {
                UpgradeRegistry.Instance.Initialize();
                InitializeBlacklist();
                EnsureOriginalStats();
                if (initialized) return;
                DontDestroyOnLoad(this);
                GameEvents.onVesselChange.Add(OnVesselChange);
                GameEvents.onPartCouple.Add(ResearchProgression.OnDock);
                GameEvents.onVesselRecovered.Add(ResearchProgression.OnRecovered);
                GameEvents.onEditorPartEvent.Add(EditorPartEvent);
                GameEvents.onVariantApplied.Add(OnVariantApplied);
                GameEvents.OnExperimentDeployed.Add(ExperimentYieldAdapter.OnExperimentDeployed);
                initialized = true;
            }
            catch (Exception ex)
            {
                Log.Error("[KRnD] Awake failed: " + ex);
            }
        }

        public void Update() { if (initialized) ResearchProgression.Tick(); }

        public void OnDestroy()
        {
            if (!initialized) return;
            GameEvents.onVesselChange.Remove(OnVesselChange);
            GameEvents.onPartCouple.Remove(ResearchProgression.OnDock);
            GameEvents.onVesselRecovered.Remove(ResearchProgression.OnRecovered);
            GameEvents.onEditorPartEvent.Remove(EditorPartEvent);
            GameEvents.onVariantApplied.Remove(OnVariantApplied);
            GameEvents.OnExperimentDeployed.Remove(ExperimentYieldAdapter.OnExperimentDeployed);
            initialized = false;
        }

        public static void EnsureOriginalStats()
        {
            InitializeBlacklist();
            if (originalStats != null || PartLoader.LoadedPartsList == null) return;
            originalStats = new Dictionary<string, PartStats>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < PartLoader.LoadedPartsList.Count; i++)
            {
                Part part = PartLoader.LoadedPartsList[i].partPrefab;
                if (getKRnDModule(part) == null) continue;
                string name = sanatizePartName(part.name);
                if (originalStats.ContainsKey(name))
                {
                    Log.Error("[KRnD] Duplicate part name while capturing snapshots: '" + name + "'.");
                    continue;
                }
                originalStats[name] = new PartStats(part);
            }
        }

        private static void InitializeBlacklist()
        {
            if (blacklistedParts != null) return;
            blacklistedParts = new List<string>();
            var blacklistedModules = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                ConfigNode node = ConfigNode.Load(BlacklistFile);
                if (node != null)
                {
                    foreach (string partName in node.GetValues("BLACKLISTED_PART")) if (!blacklistedParts.Contains(partName)) blacklistedParts.Add(partName);
                    foreach (string moduleName in node.GetValues("BLACKLISTED_MODULE")) blacklistedModules.Add(moduleName);
                }
            }
            catch (Exception ex) { Log.Error("[KRnD] Blacklist load failed: " + ex); }

            if (PartLoader.LoadedPartsList == null) return;
            foreach (AvailablePart availablePart in PartLoader.LoadedPartsList)
            {
                Part part = availablePart.partPrefab;
                for (int i = 0; i < part.Modules.Count; i++)
                {
                    if (!blacklistedModules.Contains(part.Modules[i].moduleName)) continue;
                    if (!blacklistedParts.Contains(part.name)) blacklistedParts.Add(part.name);
                    break;
                }
            }
        }
    }

    [KSPScenario(ScenarioCreationOptions.AddToAllGames, GameScenes.EDITOR, GameScenes.FLIGHT, GameScenes.TRACKSTATION, GameScenes.SPACECENTER)]
    class KRnDScenarioModule : ScenarioModule
    {
        public override void OnSave(ConfigNode node)
        {
            try
            {
                ResearchProgression.Save(node.AddNode("researchProgression"));
                ConfigNode upgradeNodes = node.AddNode("upgrades");
                foreach (KeyValuePair<string, KRnDUpgrade> item in KRnD.upgrades.OrderBy(v => v.Key, StringComparer.OrdinalIgnoreCase))
                    upgradeNodes.AddNode(item.Value.createConfigNode(item.Key));
                ConfigNode gui = node.AddNode("gui");
                gui.AddValue("left", KRnDGUI.windowPosition.xMin.ToString(CultureInfo.InvariantCulture));
                gui.AddValue("top", KRnDGUI.windowPosition.yMin.ToString(CultureInfo.InvariantCulture));
            }
            catch (Exception ex) { Log.Error("[KRnD] Save failed: " + ex); }
        }

        public override void OnLoad(ConfigNode node)
        {
            try
            {
                UpgradeRegistry.Instance.Initialize();
                KRnD.EnsureOriginalStats();
                ResearchProgression.Load(node.GetNode("researchProgression"));
                KRnD.upgrades.Clear();
                ConfigNode upgradeNodes = node.GetNode("upgrades");
                if (upgradeNodes != null)
                {
                    foreach (ConfigNode partNode in upgradeNodes.GetNodes())
                    {
                        KRnDUpgrade loaded = KRnDUpgrade.LoadResearch(partNode);
                        string partName = KRnD.sanatizePartName(partNode.name);
                        KRnDUpgrade existing;
                        if (KRnD.upgrades.TryGetValue(partName, out existing)) existing.MergeFrom(loaded);
                        else KRnD.upgrades[partName] = loaded;
                        if (partNode.GetNodes("UPGRADE").Length == 0 && partNode.values.Count > 0)
                            Log.Detail("[KRnD] Migrated legacy upgrade fields for part '" + partName + "'.");
                    }
                }
                KRnD.updateGlobalParts();
                if (FlightGlobals.ActiveVessel != null) KRnD.updateVessel(FlightGlobals.ActiveVessel);

                ConfigNode gui = node.GetNode("gui");
                float parsed;
                if (gui != null && gui.HasValue("left") && Single.TryParse(gui.GetValue("left"), NumberStyles.Float, CultureInfo.InvariantCulture, out parsed)) KRnDGUI.windowPosition.xMin = parsed;
                if (gui != null && gui.HasValue("top") && Single.TryParse(gui.GetValue("top"), NumberStyles.Float, CultureInfo.InvariantCulture, out parsed)) KRnDGUI.windowPosition.yMin = parsed;
            }
            catch (Exception ex) { Log.Error("[KRnD] Load failed: " + ex); }
        }
    }
}
