using System;
using System.Runtime.CompilerServices;

namespace KRnD
{
    internal sealed class ExperimentYieldAdapter : UpgradeAdapterBase
    {
        private static readonly ConditionalWeakTable<ScienceData, object> adjustedReports =
            new ConditionalWeakTable<ScienceData, object>();
        private static readonly object adjusted = new object();

        internal const string ScienceYield = "experimentYield";
        internal const string DataYield = "labDataYield";

        public ExperimentYieldAdapter(string id) : base(id) { }

        public override bool IsApplicable(Part part, UpgradeDefinition definition)
        {
            return FindExperiment(part) != null;
        }

        public override UpgradeSnapshot CaptureBaseValues(Part part, UpgradeDefinition definition)
        {
            var snapshot = new UpgradeSnapshot();
            snapshot.Scalars["yieldMultiplier"] = 1d;
            return snapshot;
        }

        public override bool Apply(Part part, UpgradeDefinition definition, int level, UpgradeSnapshot snapshot)
        {
            // The level is read from the producing part when KSP creates the report.
            return IsApplicable(part, definition);
        }

        internal static void OnExperimentDeployed(ScienceData report)
        {
            if (report == null || report.container == 0 || !(report.dataAmount > 0f) ||
                String.IsNullOrEmpty(report.subjectID))
                return;

            object marker;
            if (adjustedReports.TryGetValue(report, out marker)) return;

            Part part = FlightGlobals.FindPartByID(report.container);
            KRnDModule research = KRnD.getKRnDModule(part);
            int subjectSeparator = report.subjectID.IndexOf('@');
            if (research == null || subjectSeparator <= 0 ||
                FindExperiment(part, report.subjectID.Substring(0, subjectSeparator)) == null)
                return;

            double science = GetMultiplier(part, research, ScienceYield);
            double lab = GetMultiplier(part, research, DataYield);
            if (science == 1d && lab == 1d) return;

            float originalAmount = report.dataAmount;
            float originalLab = report.labValue;
            if (lab != 1d && !(originalLab > 0f))
            {
                ScienceSubject subject = ResearchAndDevelopment.GetSubjectByID(report.subjectID);
                if (subject != null)
                    originalLab = ResearchAndDevelopment.GetReferenceDataValue(originalAmount, subject);
            }

            // ScienceData carries the adjusted values through storage, transfer and
            // recovery. KSP still applies its existing subject cap and transmit fraction.
            if (science != 1d)
                report.dataAmount = ScalePositive(originalAmount, science);
            if (lab != 1d && originalLab > 0f)
                report.labValue = ScalePositive(originalLab, lab);
            adjustedReports.Add(report, adjusted);
        }

        private static float ScalePositive(float value, double multiplier)
        {
            return (float)Math.Min(Single.MaxValue, value * multiplier);
        }

        private static double GetMultiplier(Part part, KRnDModule research, string upgradeId)
        {
            var registry = UpgradeRegistry.Instance;
            UpgradeDefinition stored;
            if (!registry.TryGetDefinition(upgradeId, out stored) || !stored.Enabled) return 1d;
            UpgradeDefinition definition = registry.ResolveDefinition(part, stored);
            int level = research.GetUpgradeLevel(upgradeId);
            if (definition.MaximumLevel.HasValue) level = Math.Min(level, definition.MaximumLevel.Value);
            return definition.GetMultiplier(level);
        }

        private static ModuleScienceExperiment FindExperiment(Part part, string experimentId = null)
        {
            if (part == null || part.Modules == null) return null;
            for (int i = 0; i < part.Modules.Count; i++)
            {
                var module = part.Modules[i] as ModuleScienceExperiment;
                if (module != null && !String.IsNullOrEmpty(module.experimentID) &&
                    (experimentId == null || String.Equals(module.experimentID, experimentId, StringComparison.Ordinal)))
                    return module;
            }
            return null;
        }
    }
}
