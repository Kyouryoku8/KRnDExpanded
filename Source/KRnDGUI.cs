using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using KSP.UI.Screens;
using ClickThroughFix;
using ToolbarControl_NS;

namespace KRnD
{
    [KSPAddon(KSPAddon.Startup.EditorAny, false)]
    public class KRnDGUI : MonoBehaviour
    {
        public static Rect windowPosition = new Rect(300, 60, 650, 500);
        public static Part selectedPart;

        private static GUIStyle windowStyle;
        private static GUIStyle labelStyle;
        private static GUIStyle smallLabelStyle;
        private static GUIStyle buttonStyle;
        private static Vector2 optionScroll = Vector2.zero;
        private static Vector2 detailScroll = Vector2.zero;
        private static bool showGui;
        private static ToolbarControl toolbarControl;
        private string selectedUpgradeId;
        private string statusMessage;

        internal const string MODID = "KRnD_NS";
        internal const string MODNAME = "Kerbal R & D";

        public void Awake()
        {
            windowStyle = new GUIStyle(HighLogic.Skin.window) { fixedWidth = 650f, fixedHeight = 500f };
            labelStyle = new GUIStyle(HighLogic.Skin.label) { richText = true, wordWrap = true };
            smallLabelStyle = new GUIStyle(labelStyle) { fontSize = 11 };
            buttonStyle = new GUIStyle(HighLogic.Skin.button) { wordWrap = true };
            GameEvents.onPartActionUIShown.Add(SelectPartFromActionWindow);
            ReadyEvent();
        }

        private void SelectPartFromActionWindow(UIPartActionWindow window, Part part)
        {
            if (!HighLogic.LoadedSceneIsEditor || part == null) return;
            selectedPart = part;
            statusMessage = null;
        }

        public void ReadyEvent()
        {
            if (toolbarControl != null) return;
            toolbarControl = gameObject.AddComponent<ToolbarControl>();
            toolbarControl.AddToAllToolbars(() => showGui = true, () => showGui = false,
                ApplicationLauncher.AppScenes.SPH | ApplicationLauncher.AppScenes.VAB,
                MODID, "KRnD", "KRnD/PluginData/R&D_icon-38", "KRnD/PluginData/R&D_icon-24", MODNAME);
        }

        public void OnDestroy()
        {
            GameEvents.onPartActionUIShown.Remove(SelectPartFromActionWindow);
            if (toolbarControl != null)
            {
                toolbarControl.OnDestroy();
                Destroy(toolbarControl);
            }
            toolbarControl = null;
            selectedPart = null;
            showGui = false;
        }

        public void OnGUI()
        {
            if (showGui) windowPosition = ClickThruBlocker.GUILayoutWindow(100, windowPosition, OnWindow, "", windowStyle);
        }

        private bool showMissions;
        private Vector2 missionScroll;

        private void DrawMissionBoard()
        {
            GUILayout.Label("<b>KR&D Flight Research Office</b>", labelStyle);
            int cap = ResearchProgression.CareerLevel;
            GUILayout.Label(cap >= 10 ? "Career Level 10 · all mission locks cleared"
                : "Career Level " + cap + " · " + ResearchProgression.CareerRequirement(cap + 1), labelStyle);
            missionScroll = GUILayout.BeginScrollView(missionScroll, GUILayout.Height(418));
            foreach (ResearchProgression.Mission mission in ResearchProgression.Missions)
            {
                GUILayout.Space(6);
                string status = ResearchProgression.Claimed(mission) ? "Reward claimed" :
                    ResearchProgression.Complete(mission) ? "Complete" : "Available to fly";
                if (!ResearchProgression.Complete(mission) && mission.ContractOffer)
                {
                    if (FlightResearchContract.Find(mission.Id, true) != null) status = "Contract active";
                    else if (FlightResearchContract.Find(mission.Id, false) != null) status = "Offered in Mission Control";
                    else if (mission.Kind == ResearchProgression.Reward.Challenge)
                        status = cap < mission.MinimumOfferLevel ? "Contract offers from career Level " + mission.MinimumOfferLevel
                            : "Awaiting Mission Control offer";
                }

                GUILayout.Label("<b>" + mission.Title + "</b> · " + status, labelStyle);
                GUILayout.Label(mission.Description, smallLabelStyle);
                string reward = mission.Kind == ResearchProgression.Reward.Challenge
                    ? "Accept at Mission Control · One free next level, up to career cap +" + mission.Level
                    : "Research through Level " + mission.Level;
                string namedPart = ResearchProgression.PartName(mission);
                if (namedPart != null) reward += " on " + namedPart;
                GUILayout.Label(reward + " · " + ResearchProgression.UpgradeNames(mission), smallLabelStyle);
            }
            GUILayout.EndScrollView();
        }

        private void OnWindow(int windowId)
        {
            try
            {
                GUILayout.BeginVertical();
                if (ResearchProgression.Active)
                {
                    if (GUILayout.Button(showMissions ? "Back to research" : "Flight Research missions", buttonStyle))
                        showMissions = !showMissions;
                    if (showMissions)
                    {
                        DrawMissionBoard();
                        GUILayout.EndVertical();
                        GUI.DragWindow();
                        return;
                    }
                }
                Part part = selectedPart;
                if (part == null && EditorLogic.fetch != null) part = EditorLogic.RootPart;
                if (part == null || part.partInfo == null)
                {
                    DrawSelectionMessage("Place a part, then right-click it to view its research.");
                    return;
                }
                KRnDModule selectedModule = KRnD.getKRnDModule(part);
                if (selectedModule == null)
                {
                    DrawSelectionMessage(part.partInfo.title + " is unavailable for KR&D research. Right-click another part.");
                    return;
                }

                Part prefab = part.partInfo.partPrefab;
                List<UpgradeDefinition> definitions = UpgradeRegistry.Instance.GetApplicableDefinitions(
                    prefab == null ? part : prefab);
                int size = selectedModule.ResearchSize;
                KRnDUpgrade levels = KRnD.GetResearch(part);
                if (definitions.Count == 0)
                {
                    GUILayout.Label("<b>" + part.partInfo.title + "</b>\nNo registered stock upgrades apply to this part.", labelStyle);
                    GUILayout.FlexibleSpace();
                    GUI.DragWindow();
                    GUILayout.EndVertical();
                    return;
                }
                if (String.IsNullOrEmpty(selectedUpgradeId) || definitions.All(d => !String.Equals(d.Id, selectedUpgradeId, StringComparison.OrdinalIgnoreCase)))
                    selectedUpgradeId = definitions[0].Id;

                string version = selectedModule.getVersion();
                GUILayout.Label("<b>" + part.partInfo.title + " (" + size + "×)" + (String.IsNullOrEmpty(version) ? "" : " - " + version) + "</b>", labelStyle);
                GUILayout.BeginHorizontal();
                DrawOptions(definitions, levels, size);
                DrawDetails(part, definitions.First(d => String.Equals(d.Id, selectedUpgradeId, StringComparison.OrdinalIgnoreCase)), levels);
                GUILayout.EndHorizontal();
                GUILayout.EndVertical();
                GUI.DragWindow();
            }
            catch (Exception ex)
            {
                Log.Error("[KRnD] GUI generation failed: " + ex);
            }
        }

        private void DrawOptions(List<UpgradeDefinition> definitions, KRnDUpgrade levels, int size)
        {
            GUILayout.BeginVertical(GUILayout.Width(205), GUILayout.Height(445));
            optionScroll = GUILayout.BeginScrollView(optionScroll, GUILayout.Width(205), GUILayout.Height(445));
            string category = null;
            foreach (UpgradeDefinition definition in definitions)
            {
                if (!String.Equals(category, definition.Category, StringComparison.Ordinal))
                {
                    category = definition.Category;
                    GUILayout.Space(4);
                    GUILayout.Label("<b>" + category + "</b>", smallLabelStyle);
                }
                string caption = definition.DisplayName + "  L" + levels.GetResearchLevel(definition.Id, size);
                GUIStyle style = buttonStyle;
                if (GUILayout.Button(caption, style))
                {
                    selectedUpgradeId = definition.Id;
                    statusMessage = null;
                }
            }
            GUILayout.EndScrollView();
            GUILayout.EndVertical();
        }

        private void DrawDetails(Part part, UpgradeDefinition stored, KRnDUpgrade levels)
        {
            UpgradeDefinition definition = UpgradeRegistry.Instance.ResolveDefinition(part, stored);
            IUpgradeAdapter adapter;
            UpgradeSnapshot snapshot;
            GUILayout.BeginVertical(GUILayout.Width(425), GUILayout.Height(445));
            detailScroll = GUILayout.BeginScrollView(detailScroll, GUILayout.Width(425), GUILayout.Height(330));
            GUILayout.Label("<size=16><b>" + definition.DisplayName + "</b></size>", labelStyle);
            GUILayout.Label(definition.Description, labelStyle);
            int currentLevel = levels.GetResearchLevel(definition.Id, KRnD.getKRnDModule(part).ResearchSize);
            int nextLevel = currentLevel + 1;
            if (!UpgradeRegistry.Instance.TryGetAdapter(definition.AdapterId, out adapter) || !KRnD.TryGetSnapshot(part, definition.Id, out snapshot))
            {
                GUILayout.Label("<color=#FF7777>Original values or adapter unavailable.</color>", labelStyle);
                GUILayout.EndScrollView();
                GUILayout.EndVertical();
                return;
            }

            bool maximumLevel = !definition.IsLevelAllowed(nextLevel);
            UpgradePreview preview = adapter.CreatePreview(part, definition, currentLevel, maximumLevel ? currentLevel : nextLevel, snapshot);
            GUILayout.Space(8);
            GUILayout.Label("<b>Current level:</b> " + currentLevel, labelStyle);
            GUILayout.Label("<b>Current value:</b> " + preview.CurrentValue, labelStyle);
            if (!maximumLevel)
            {
                GUILayout.Label("<b>Next level:</b> " + nextLevel, labelStyle);
                GUILayout.Label("<b>Next value:</b> <color=#66FF66>" + preview.NextValue + "</color>", labelStyle);
                GUILayout.Label("<b>Effect:</b> " + preview.ImprovementText, labelStyle);
            }
            else GUILayout.Label("<color=#FFCC66><b>Maximum configured level reached.</b></color>", labelStyle);
            if (!String.IsNullOrEmpty(preview.UnavailableReason)) GUILayout.Label("<color=#FFCC66>" + preview.UnavailableReason + "</color>", labelStyle);
            string locked = maximumLevel ? null : ResearchProgression.LockReason(part, definition.Id, nextLevel);
            if (locked != null) GUILayout.Label("<color=#FFCC66><b>Locked</b> · " + locked + "</color>", labelStyle);
            if (!String.IsNullOrEmpty(statusMessage)) GUILayout.Label("<color=#FFCC66>" + statusMessage + "</color>", labelStyle);
            GUILayout.EndScrollView();

            int cost = UpgradeRegistry.Instance.GetScienceCost(part, definition, nextLevel, snapshot);
            float science = ResearchAndDevelopment.Instance == null ? 0f : ResearchAndDevelopment.Instance.Science;
            bool canPurchase = locked == null && !maximumLevel && preview.ChangesValue && ResearchAndDevelopment.Instance != null && science >= cost;
            GUILayout.Label("<b>Science:</b> " + cost + " / " + Math.Floor(science), labelStyle);
            bool previousEnabled = GUI.enabled;
            GUI.enabled = canPurchase;
            if (GUILayout.Button(maximumLevel || !preview.ChangesValue ? "Upgrade unavailable" : locked != null ? "Research locked" : "Research", buttonStyle, GUILayout.Height(32)))
            {
                string error;
                if (KRnD.PurchaseUpgrade(part, definition.Id, out error)) statusMessage = "Upgrade researched successfully.";
                else statusMessage = error;
            }
            GUI.enabled = previousEnabled;
            var reward = maximumLevel || !preview.ChangesValue ? null :
                ResearchProgression.AvailableReward(part, definition.Id, nextLevel);
            if (reward != null && GUILayout.Button("Claim " + reward.Title + " · Free Level " + nextLevel, buttonStyle))
            {
                string error;
                statusMessage = KRnD.ClaimUpgrade(part, definition.Id, reward.Id, out error)
                    ? "Mission reward claimed." : error;
            }
            if (!canPurchase && locked == null && !maximumLevel && preview.ChangesValue && science < cost)
                GUILayout.Label("<color=#FF7777>Not enough science.</color>", smallLabelStyle);
            GUILayout.EndVertical();
        }

        private static void DrawSelectionMessage(string message)
        {
            GUILayout.Label(message, labelStyle);
            GUILayout.FlexibleSpace();
            GUI.DragWindow();
            GUILayout.EndVertical();
        }
    }
}
