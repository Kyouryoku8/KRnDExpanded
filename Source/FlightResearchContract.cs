using System;
using System.Linq;
using Contracts;
using Contracts.Agents;

namespace KRnD
{
    public sealed class FlightResearchContract : Contract
    {
        private const string AgencyName = "KR&D Flight Research Office";
        private string missionId;

        internal static FlightResearchContract Find(string id, bool activeOnly)
        {
            var system = ContractSystem.Instance;
            return system == null ? null : system.Contracts.OfType<FlightResearchContract>().FirstOrDefault(contract =>
                String.Equals(contract.missionId, id, StringComparison.OrdinalIgnoreCase) &&
                (contract.ContractState == State.Active || (!activeOnly && contract.ContractState == State.Offered)));
        }

        public override bool MeetRequirements() { return ResearchProgression.Active; }

        protected override bool Generate()
        {
            if (!ResearchProgression.Active) return false;
            int cap = ResearchProgression.CareerLevel;
            var candidates = ResearchProgression.Missions.Where(mission => mission.ContractOffer &&
                cap >= mission.MinimumOfferLevel && !ResearchProgression.Complete(mission) &&
                Find(mission.Id, false) == null).ToArray();
            if (candidates.Length == 0 || AgentList.Instance == null) return false;

            agent = AgentList.Instance.GetAgent(AgencyName);
            if (agent == null) return false;

            var mission = candidates[new Random(MissionSeed).Next(candidates.Length)];
            missionId = mission.Id;
            SetExpiry(5f, 12f);
            if (mission.Kind == ResearchProgression.Reward.Specialist)
                SetFunds(0f, 8000f * mission.Level, 0f);
            AddParameter(new FlightResearchObjective(missionId), "flightResearchObjective");
            return true;
        }

        protected override string GetHashString() { return "KRnD.FlightResearch." + missionId; }

        protected override string GetTitle()
        {
            var mission = ResearchProgression.FindMission(missionId);
            return mission == null ? AgencyName : mission.Title;
        }

        protected override string GetDescription()
        {
            var mission = ResearchProgression.FindMission(missionId);
            return mission == null ? GetTitle() : mission.Description;
        }

        protected override string GetSynopsys() { return GetDescription(); }

        protected override string GetNotes()
        {
            var mission = ResearchProgression.FindMission(missionId);
            if (mission == null) return "";
            string upgrades = ResearchProgression.UpgradeNames(mission);
            string part = ResearchProgression.PartName(mission);
            if (mission.Kind == ResearchProgression.Reward.Specialist)
                return "Specialist qualification through Level " + mission.Level + " for " + upgrades + ".";
            return "One free next level of " + upgrades +
                (part == null ? " on an eligible part" : " on " + part) +
                ", at a size you choose. Can exceed the career cap by up to " + mission.Level +
                ". Claim in the KR&D editor after completion. Part qualifications and hard upgrade limits still apply.";
        }

        internal void Observe()
        {
            if (ContractState != State.Active) return;
            var objective = GetParameter("flightResearchObjective") as FlightResearchObjective;
            if (objective != null) objective.Observe();
        }

        protected override void OnCompleted()
        {
            base.OnCompleted();
            var mission = ResearchProgression.FindMission(missionId);
            if (mission != null) ResearchProgression.RecordCompletion(mission);
        }

        protected override void OnFinished()
        {
            base.OnFinished();
            ResearchProgression.ClearContractEvidence(this);
        }

        protected override void OnLoad(ConfigNode node) { missionId = node.GetValue("missionId"); }

        protected override void OnSave(ConfigNode node) { node.AddValue("missionId", missionId); }
    }

    public sealed class FlightResearchObjective : ContractParameter
    {
        private string missionId;

        public FlightResearchObjective() { }
        internal FlightResearchObjective(string id) { missionId = id; }

        protected override string GetHashString() { return "KRnD.Objective." + missionId; }

        protected override string GetTitle()
        {
            var mission = ResearchProgression.FindMission(missionId);
            return mission == null ? "Complete the flight research objective" : mission.Description;
        }

        protected override void OnUpdate()
        {
            if (Root == null || Root.ContractState != Contract.State.Active || State == ParameterState.Complete) return;
            var mission = ResearchProgression.FindMission(missionId);
            if (mission != null && ResearchProgression.Complete(mission)) Observe();
        }

        internal void Observe()
        {
            if (State != ParameterState.Complete) SetComplete();
        }

        protected override void OnLoad(ConfigNode node) { missionId = node.GetValue("missionId"); }

        protected override void OnSave(ConfigNode node) { node.AddValue("missionId", missionId); }
    }
}
