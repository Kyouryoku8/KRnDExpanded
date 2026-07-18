using System;
using System.Collections.Generic;
using UnityEngine;

namespace KRnD
{
    /// <summary>
    /// Original prefab values captured by deterministic module/resource index. Adapters always
    /// calculate from this snapshot, never from values previously written to a part.
    /// </summary>
    public sealed class UpgradeSnapshot
    {
        public readonly Dictionary<string, double> Scalars = new Dictionary<string, double>(StringComparer.Ordinal);
        public readonly Dictionary<string, string> Metadata = new Dictionary<string, string>(StringComparer.Ordinal);
        public readonly Dictionary<string, FloatCurve> Curves = new Dictionary<string, FloatCurve>(StringComparer.Ordinal);
        public double CostBasis = 1d;

        public static FloatCurve CloneCurve(FloatCurve source)
        {
            if (source == null || source.Curve == null) return null;
            var copy = new FloatCurve();
            for (int i = 0; i < source.Curve.length; i++)
            {
                Keyframe key = source.Curve[i];
                copy.Add(key.time, key.value, key.inTangent, key.outTangent);
            }
            return copy;
        }
    }

    /// <summary>Human-readable current/next values supplied to the generated GUI.</summary>
    public sealed class UpgradePreview
    {
        public string CurrentValue { get; private set; }
        public string NextValue { get; private set; }
        public string ImprovementText { get; private set; }
        public string UnavailableReason { get; private set; }
        public bool ChangesValue { get; private set; }

        public UpgradePreview(string currentValue, string nextValue, string improvementText, bool changesValue, string unavailableReason = null)
        {
            CurrentValue = currentValue ?? "n/a";
            NextValue = nextValue ?? "n/a";
            ImprovementText = improvementText ?? "";
            ChangesValue = changesValue;
            UnavailableReason = unavailableReason;
        }
    }
}
