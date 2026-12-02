using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace KRnD
{
    internal static class ResearchProgression
    {
        internal enum Objective { Orbit, Land, ChuteLanding, AsteroidCapture, LabProcessing, DockedLab, PoweredOrbit, PoweredLanding, RecoverSurfaceScience }
        internal enum Reward { Specialist, Qualification, Challenge }

        internal sealed class Mission
        {
            internal string Id, Title, Description, Part;
            internal string[] Bodies, Upgrades;
            internal Objective Goal;
            internal Reward Kind;
            internal int Level;
            internal int DistinctBodies;
            internal int MinimumOfferLevel;
            internal bool ContractOffer;
        }

        private static readonly List<Mission> missions = new List<Mission>();
        private static readonly HashSet<string> completed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static readonly HashSet<string> claimed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static readonly HashSet<string> orbits = new HashSet<string>();
        private static readonly HashSet<string> landings = new HashSet<string>();
        private static readonly HashSet<string> chuteDeployments = new HashSet<string>();
        private static readonly HashSet<string> thrust = new HashSet<string>();
        private static readonly HashSet<string> contractEvidence = new HashSet<string>();
        private static readonly HashSet<string> dockedParts = new HashSet<string>();
        private static readonly Dictionary<uint, float> labData = new Dictionary<uint, float>();
        private static bool configured;
        private static bool enabled = true;
        private static int[] caps = { 3, 5, 7, 8, 9, 10 };
        private static float nextScan, nextBackfill;
        private static readonly FieldInfo grappleTarget = typeof(ModuleGrappleNode).GetField("otherPart",
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);

        internal static IEnumerable<Mission> Missions { get { Configure(); return missions; } }

        internal static Mission FindMission(string id)
        {
            return Missions.FirstOrDefault(m => String.Equals(m.Id, id, StringComparison.OrdinalIgnoreCase));
        }

        internal static string UpgradeNames(Mission mission)
        {
            return String.Join(", ", mission.Upgrades.Select(id =>
            {
                UpgradeDefinition definition;
                return UpgradeRegistry.Instance.TryGetDefinition(id, out definition) ? definition.DisplayName : id;
            }).ToArray());
        }

        internal static string PartName(Mission mission)
        {
            if (String.IsNullOrEmpty(mission.Part)) return null;
            var part = PartLoader.LoadedPartsList == null ? null :
                PartLoader.LoadedPartsList.FirstOrDefault(candidate => SamePart(candidate.name, mission.Part));
            return part == null ? mission.Part : part.title;
        }

        internal static void ClearContractEvidence(FlightResearchContract contract)
        {
            string prefix = contract.ContractGuid + "/";
            contractEvidence.RemoveWhere(key => key.StartsWith(prefix, StringComparison.Ordinal));
        }

        private static string EvidenceKey(FlightResearchContract contract, string evidence)
        {
            return contract.ContractGuid + "/" + evidence;
        }

        private static bool Tracks(Mission mission)
        {
            return mission.Kind != Reward.Challenge || FlightResearchContract.Find(mission.Id, true) != null;
        }
        internal static bool Active
        {
            get
            {
                Configure();
                return enabled && HighLogic.CurrentGame != null && HighLogic.CurrentGame.Mode == Game.Modes.CAREER;
            }
        }
        internal static bool Complete(Mission mission) { return completed.Contains(mission.Id); }
        internal static bool Claimed(Mission mission) { return claimed.Contains(mission.Id); }

        internal static void Load(ConfigNode scenario)
        {
            Configure();
            ReadSet(scenario, "completedMission", completed);
            ReadSet(scenario, "claimedMission", claimed);
            ReadSet(scenario, "orbited", orbits);
            ReadSet(scenario, "landed", landings);
            ReadSet(scenario, "deployedChute", chuteDeployments);
            ReadSet(scenario, "dockedPart", dockedParts);
            ReadSet(scenario, "thrust", thrust);
            ReadSet(scenario, "contractEvidence", contractEvidence);
            labData.Clear();
            nextScan = 0;
            nextBackfill = Time.unscaledTime + 2f;
            BackfillStockProgress();
        }

        internal static void Save(ConfigNode scenario)
        {
            WriteSet(scenario, "completedMission", completed);
            WriteSet(scenario, "claimedMission", claimed);
            WriteSet(scenario, "orbited", orbits);
            WriteSet(scenario, "landed", landings);
            WriteSet(scenario, "deployedChute", chuteDeployments);
            WriteSet(scenario, "dockedPart", dockedParts);
            WriteSet(scenario, "thrust", thrust);
            WriteSet(scenario, "contractEvidence", contractEvidence);
        }

        private static void ReadSet(ConfigNode node, string key, HashSet<string> values)
        {
            values.Clear();
            if (node != null) values.UnionWith(node.GetValues(key));
        }

        private static void WriteSet(ConfigNode node, string key, HashSet<string> values)
        {
            foreach (string value in values.OrderBy(value => value, StringComparer.Ordinal))
                node.AddValue(key, value);
        }

        private static void Configure()
        {
            if (configured || GameDatabase.Instance == null) return;
            configured = true;
            foreach (ConfigNode settings in GameDatabase.Instance.GetConfigNodes("KRND_PROGRESSION"))
            {
                bool setting;
                if (Boolean.TryParse(settings.GetValue("enabled"), out setting)) enabled = setting;
                string[] keys = { "startingCap", "localOrbitCap", "localLandingsCap",
                    "distantOrbitCap", "distantLandingCap", "twoDistantLandingsCap" };
                for (int i = 0; i < keys.Length; i++)
                {
                    int value;
                    if (Int32.TryParse(settings.GetValue(keys[i]), out value) && value >= 1 && value <= 10)
                        caps[i] = value;
                }
            }
            foreach (ConfigNode node in GameDatabase.Instance.GetConfigNodes("KRND_MISSION"))
            {
                string id = node.GetValue("id");
                Objective objective;
                Reward reward;
                int level;
                if (String.IsNullOrEmpty(id) || missions.Any(m => String.Equals(m.Id, id, StringComparison.OrdinalIgnoreCase)) ||
                    !Enum.TryParse(node.GetValue("objective"), true, out objective) || !Enum.IsDefined(typeof(Objective), objective) ||
                    !Enum.TryParse(node.GetValue("reward"), true, out reward) || !Enum.IsDefined(typeof(Reward), reward) ||
                    !Int32.TryParse(node.GetValue("level"), out level) || level < 1 ||
                    (reward == Reward.Challenge ? level > 2 : level > 9) ||
                    (reward == Reward.Qualification && String.IsNullOrEmpty(node.GetValue("part"))) ||
                    node.GetValues("upgrade").Length == 0 || String.IsNullOrEmpty(node.GetValue("description")))
                {
                    Log.Warning("[KRnD] Invalid or duplicate research mission " + id);
                    continue;
                }
                int distinctBodies;
                if (!Int32.TryParse(node.GetValue("distinctBodies"), out distinctBodies) || distinctBodies < 1)
                    distinctBodies = 1;
                int minimumOfferLevel;
                if (!Int32.TryParse(node.GetValue("minimumOfferLevel"), out minimumOfferLevel))
                    minimumOfferLevel = caps[0];
                bool offer;
                if (!Boolean.TryParse(node.GetValue("contractOffer"), out offer))
                    offer = reward == Reward.Challenge;
                missions.Add(new Mission { Id = id, Title = node.GetValue("title") ?? id,
                    Description = node.GetValue("description"), Part = node.GetValue("part"),
                    Bodies = node.GetValues("body"), Upgrades = node.GetValues("upgrade"),
                    Goal = objective, Kind = reward, Level = level, DistinctBodies = distinctBodies,
                    ContractOffer = offer && reward != Reward.Qualification,
                    MinimumOfferLevel = Math.Max(1, Math.Min(10, minimumOfferLevel)) });
            }
        }

        private static bool IsDistant(CelestialBody body)
        {
            return body != null && !body.isStar && !body.isHomeWorld &&
                body.bodyName != "Mun" && body.bodyName != "Minmus";
        }

        internal static int CareerLevel
        {
            get
            {
                if (!Active) return 10;
                int cap = caps[0];
                if (orbits.Contains("Mun") || orbits.Contains("Minmus")) cap = Math.Max(cap, caps[1]);
                if (landings.Contains("Mun") && landings.Contains("Minmus")) cap = Math.Max(cap, caps[2]);
                if (FlightGlobals.Bodies == null) return cap;
                int distantLandings = 0;
                foreach (CelestialBody body in FlightGlobals.Bodies)
                {
                    if (!IsDistant(body)) continue;
                    if (orbits.Contains(body.bodyName)) cap = Math.Max(cap, caps[3]);
                    if (landings.Contains(body.bodyName)) distantLandings++;
                }
                if (distantLandings > 0) cap = Math.Max(cap, caps[4]);
                if (distantLandings > 1) cap = Math.Max(cap, caps[5]);
                return cap;
            }
        }

        private static void BackfillStockProgress()
        {
            if (!Active || ProgressTracking.Instance == null || FlightGlobals.Bodies == null) return;
            foreach (CelestialBody body in FlightGlobals.Bodies)
            {
                if (body == null || body.isStar) continue;
                var tree = ProgressTracking.Instance.GetBodyTree(body);
                if (tree == null) continue;
                if (tree.orbit != null && tree.orbit.IsComplete) orbits.Add(body.bodyName);
                if (tree.landing != null && tree.landing.IsComplete) landings.Add(body.bodyName);
            }
        }

        internal static string CareerRequirement(int level)
        {
            if (level <= caps[1]) return "Establish orbit around the Mun or Minmus.";
            if (level <= caps[2]) return "Land on both the Mun and Minmus.";
            if (level <= caps[3]) return "Establish orbit around a world beyond the Kerbin system.";
            if (level <= caps[4]) return "Land on a world beyond the Kerbin system.";
            return "Land on two distinct worlds beyond the Kerbin system.";
        }

        internal static bool SamePart(string left, string right)
        {
            return left != null && right != null && String.Equals(left.Replace('_', '.'),
                right.Replace('_', '.'), StringComparison.OrdinalIgnoreCase);
        }

        private static bool Matches(Mission mission, string partName, string upgrade)
        {
            return (String.IsNullOrEmpty(mission.Part) || SamePart(mission.Part, partName)) &&
                mission.Upgrades.Contains(upgrade, StringComparer.OrdinalIgnoreCase);
        }

        internal static string LockReason(Part part, string upgrade, int level)
        {
            int cap = CareerLevel;
            if (cap >= 10) return null;
            string partName = KRnD.sanatizePartName(part.name);
            var candidates = missions.Where(m => Matches(m, partName, upgrade));
            int specialist = candidates.Where(m => m.Kind == Reward.Specialist && Complete(m))
                .Select(m => m.Level).DefaultIfEmpty(0).Max();
            var qualifications = candidates.Where(m => m.Kind == Reward.Qualification).ToArray();
            int qualified = qualifications.Where(Complete).Select(m => m.Level).DefaultIfEmpty(0).Max();
            var reasons = new List<string>();
            if (level > Math.Max(cap, specialist))
            {
                string message = "Career cap " + cap + ". " + CareerRequirement(level);
                Mission alternative = candidates.FirstOrDefault(m => m.Kind == Reward.Specialist && m.Level >= level);
                if (alternative != null) message += " Or complete " + alternative.Title + ": " + alternative.Description;
                reasons.Add(message);
            }
            if (qualifications.Length > 0 && level > qualified)
            {
                Mission next = qualifications.Where(m => m.Level >= level).OrderBy(m => m.Level).FirstOrDefault();
                reasons.Add(next == null ? "Part qualification: reach career Level 10."
                    : "Part qualification: " + next.Title + ". " + next.Description + " Or reach career Level 10.");
            }
            return reasons.Count > 0 ? String.Join("\n", reasons.ToArray()) : null;
        }

        internal static Mission AvailableReward(Part part, string upgrade, int nextLevel, string missionId = null)
        {
            if (!Active) return null;
            int cap = CareerLevel;
            string partName = KRnD.sanatizePartName(part.name);
            return missions.Where(m => m.Kind == Reward.Challenge && Complete(m) && !Claimed(m) &&
                (missionId == null || m.Id == missionId) && Matches(m, partName, upgrade) &&
                (cap >= 10 || nextLevel <= cap + m.Level) &&
                (cap >= 10 || !missions.Any(q => q.Kind == Reward.Qualification && Matches(q, partName, upgrade)) ||
                    missions.Any(q => q.Kind == Reward.Qualification && Matches(q, partName, upgrade) &&
                        Complete(q) && q.Level >= nextLevel)))
                .OrderBy(m => m.Level).FirstOrDefault();
        }

        internal static void Claim(Mission mission) { claimed.Add(mission.Id); }

        internal static void OnDock(GameEvents.FromToAction<Part, Part> docking)
        {
            if (!Active || docking.from == null || docking.to == null || docking.from.vessel == null || docking.to.vessel == null ||
                docking.from.launchID == docking.to.launchID ||
                docking.from.vessel.situation != Vessel.Situations.ORBITING ||
                docking.to.vessel.situation != Vessel.Situations.ORBITING ||
                docking.from.vessel.mainBody != docking.to.vessel.mainBody)
                return;
            if (!docking.from.Modules.OfType<ModuleDockingNode>().Any() ||
                !docking.to.Modules.OfType<ModuleDockingNode>().Any()) return;
            var activeLabs = missions.Where(m => m.Kind == Reward.Challenge && m.Goal == Objective.LabProcessing)
                .Select(m => FlightResearchContract.Find(m.Id, true)).Where(c => c != null).ToArray();
            foreach (Part part in docking.from.vessel.parts.Concat(docking.to.vessel.parts))
            {
                if (!part.Modules.OfType<ModuleScienceLab>().Any()) continue;
                string id = part.flightID.ToString(CultureInfo.InvariantCulture);
                dockedParts.Add(id);
                foreach (var contract in activeLabs) contractEvidence.Add(EvidenceKey(contract, id));
            }
        }

        internal static void OnRecovered(ProtoVessel vessel, bool quick)
        {
            if (!Active || vessel == null || FlightGlobals.Bodies == null) return;
            Mission[] goals = missions.Where(m => m.Goal == Objective.RecoverSurfaceScience && !Complete(m) && Tracks(m)).ToArray();
            if (goals.Length == 0) return;
            var evidence = new HashSet<string>(StringComparer.Ordinal);
            foreach (ProtoPartSnapshot part in vessel.protoPartSnapshots)
            foreach (ProtoPartModuleSnapshot module in part.modules)
            foreach (ConfigNode report in module.moduleValues.GetNodes("ScienceData"))
            {
                string subject = report.GetValue("subjectID");
                if (String.IsNullOrEmpty(subject)) continue;
                int separator = subject.IndexOf('@');
                if (separator < 0) continue;
                string location = subject.Substring(separator + 1);
                foreach (CelestialBody body in FlightGlobals.Bodies)
                    if (location.StartsWith(body.bodyName + "SrfLanded", StringComparison.Ordinal))
                        evidence.Add(body.bodyName);
            }
            foreach (Mission mission in goals)
                if (mission.Bodies.Count(evidence.Contains) >= mission.DistinctBodies)
                    CompleteMission(mission);
        }

        private static void CompleteMission(Mission mission)
        {
            var contract = FlightResearchContract.Find(mission.Id, true);
            if (mission.Kind == Reward.Challenge)
            {
                if (contract != null) contract.Observe();
                return;
            }

            RecordCompletion(mission);
            if (contract != null) contract.Observe();
        }

        internal static void RecordCompletion(Mission mission)
        {
            if (!completed.Add(mission.Id)) return;
            ScreenMessages.PostScreenMessage("KR&D Flight Research: " + mission.Title + " complete",
                5f, ScreenMessageStyle.UPPER_CENTER);
        }

        internal static void Tick()
        {
            if (!Active) return;
            if (Time.unscaledTime >= nextBackfill && ProgressTracking.Instance != null && FlightGlobals.Bodies != null)
            {
                BackfillStockProgress();
                nextBackfill = Single.PositiveInfinity;
            }
            if (!HighLogic.LoadedSceneIsFlight || Time.unscaledTime < nextScan) return;
            nextScan = Time.unscaledTime + 0.5f;
            Vessel vessel = FlightGlobals.ActiveVessel;
            if (vessel == null || vessel.packed || vessel.mainBody == null || vessel.isEVA ||
                (vessel.GetCrewCount() == 0 && !vessel.parts.Any(p => p.Modules.OfType<ModuleCommand>().Any())))
                return;
            string body = vessel.mainBody.bodyName;
            bool crewed = vessel.GetCrewCount() > 0;
            var pending = missions.Where(m => m.Goal != Objective.RecoverSurfaceScience && !Complete(m) &&
                (m.Bodies.Length == 0 || m.Bodies.Contains(body)) && Tracks(m)).ToArray();
            var challenges = pending.Where(m => m.Kind == Reward.Challenge)
                .ToDictionary(m => m.Id, m => FlightResearchContract.Find(m.Id, true));
            var present = new HashSet<uint>();
            bool orbit = vessel.situation == Vessel.Situations.ORBITING;
            bool land = vessel.situation == Vessel.Situations.LANDED;
            if (orbit) orbits.Add(body);
            if (land) landings.Add(body);

            foreach (Part part in vessel.parts)
            {
                present.Add(part.flightID);
                string flightId = part.flightID.ToString(CultureInfo.InvariantCulture);
                string chuteKey = body + "/" + flightId;
                bool deployed = vessel.situation == Vessel.Situations.FLYING && vessel.verticalSpeed < 0 &&
                    part.Modules.OfType<ModuleParachute>().Any(chute =>
                        chute.deploymentState == ModuleParachute.deploymentStates.SEMIDEPLOYED ||
                        chute.deploymentState == ModuleParachute.deploymentStates.DEPLOYED);
                if (deployed) chuteDeployments.Add(chuteKey);
                if (orbit) chuteDeployments.Remove(chuteKey);
                bool engineFired = (vessel.situation == Vessel.Situations.SUB_ORBITAL || vessel.situation == Vessel.Situations.FLYING) &&
                    part.Modules.OfType<ModuleEngines>().Any(engine => engine.finalThrust > 0f);
                if (engineFired) thrust.Add(chuteKey);
                var lab = part.Modules.OfType<ModuleScienceLab>().FirstOrDefault();
                float previous;
                bool processing = lab != null && labData.TryGetValue(part.flightID, out previous) &&
                    lab.dataStored > previous + 0.01f;
                if (lab != null) labData[part.flightID] = lab.dataStored;
                foreach (Mission mission in pending)
                {
                    if (Complete(mission) ||
                        (mission.Part != null && !SamePart(mission.Part, KRnD.sanatizePartName(part.name)))) continue;
                    FlightResearchContract native;
                    challenges.TryGetValue(mission.Id, out native);
                    string key = native == null ? null : EvidenceKey(native, chuteKey);
                    if (key != null)
                    {
                        if (mission.Goal == Objective.ChuteLanding)
                        {
                            if (orbit) contractEvidence.Remove(key);
                            if (deployed) contractEvidence.Add(key);
                        }
                        else if ((mission.Goal == Objective.PoweredLanding || mission.Goal == Objective.PoweredOrbit) && engineFired)
                            contractEvidence.Add(key);
                    }
                    bool success;
                    switch (mission.Goal)
                    {
                        case Objective.Orbit: success = orbit; break;
                        case Objective.Land: success = land; break;
                        case Objective.ChuteLanding:
                            success = land && (key == null ? chuteDeployments.Contains(chuteKey) : contractEvidence.Remove(key));
                            break;
                        case Objective.AsteroidCapture:
                            success = orbit && part.Modules.OfType<ModuleGrappleNode>().Any(grapple =>
                            {
                                Part target = grappleTarget == null ? null : grappleTarget.GetValue(grapple) as Part;
                                return target != null && target.vessel == vessel &&
                                    target.Modules.OfType<ModuleAsteroid>().Any();
                            });
                            break;
                        case Objective.LabProcessing: success = orbit && processing &&
                            crewed && (native == null ? dockedParts.Contains(flightId) :
                                contractEvidence.Contains(EvidenceKey(native, flightId))); break;
                        case Objective.DockedLab: success = orbit && lab != null &&
                            crewed && dockedParts.Contains(flightId); break;
                        case Objective.PoweredOrbit: success = orbit && (key == null ? thrust.Contains(chuteKey) : contractEvidence.Contains(key)); break;
                        case Objective.PoweredLanding: success = land && (key == null ? thrust.Contains(chuteKey) : contractEvidence.Contains(key)); break;
                        default: success = false; break;
                    }
                    if (success) CompleteMission(mission);
                }
                if (land) chuteDeployments.Remove(chuteKey);
            }
            foreach (uint oldPart in labData.Keys.Where(id => !present.Contains(id)).ToArray())
                labData.Remove(oldPart);
        }
    }
}
