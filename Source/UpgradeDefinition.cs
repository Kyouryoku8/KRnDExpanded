using System;
using System.Globalization;
using System.Text.RegularExpressions;

namespace KRnD
{
    /// <summary>Describes whether larger or smaller values are beneficial.</summary>
    public enum UpgradeDirection
    {
        Increase,
        Decrease
    }

    /// <summary>
    /// Immutable-at-runtime balance and presentation data for one upgrade.
    /// Definitions are loaded from KRND_UPGRADE configuration nodes.
    /// </summary>
    public sealed class UpgradeDefinition
    {
        private static readonly Regex ValidId = new Regex("^[A-Za-z][A-Za-z0-9._-]*$", RegexOptions.Compiled);

        public string Id { get; private set; }
        public string DisplayName { get; private set; }
        public string Category { get; private set; }
        public string Description { get; private set; }
        public string AdapterId { get; private set; }
        public int BaseScienceCost { get; private set; }
        public double CostScale { get; private set; }
        public double CostReference { get; private set; }
        public int CostSizeExponent { get; private set; }
        public double Improvement { get; private set; }
        public double ImprovementScale { get; private set; }
        public UpgradeDirection Direction { get; private set; }
        public double? MinimumValue { get; private set; }
        public double? MaximumValue { get; private set; }
        public double? MinimumMultiplier { get; private set; }
        public double? MaximumMultiplier { get; private set; }
        public int? MaximumLevel { get; private set; }
        public string Unit { get; private set; }
        public string DisplayFormat { get; private set; }
        public int DisplayOrder { get; private set; }
        public bool Enabled { get; private set; }
        public bool IsOverride { get; private set; }

        private UpgradeDefinition()
        {
        }

        public UpgradeDefinition Clone()
        {
            return (UpgradeDefinition)MemberwiseClone();
        }

        internal void SetBalance(int baseCost, double costScale, double costReference, double improvement,
            double improvementScale, UpgradeDirection direction)
        {
            BaseScienceCost = baseCost;
            CostScale = costScale;
            CostReference = costReference;
            Improvement = Math.Abs(improvement);
            ImprovementScale = improvementScale;
            Direction = direction;
            if (direction == UpgradeDirection.Decrease && !MinimumMultiplier.HasValue) MinimumMultiplier = 0.1d;
        }

        public double GetMultiplier(int level)
        {
            if (Id == KRnDUpgrade.DRY_MASS && Direction == UpgradeDirection.Decrease)
                return UpgradeMath.CompoundRemaining(Improvement, level, MinimumMultiplier, MaximumMultiplier);
            return GetLegacyMultiplier(level);
        }

        internal double GetLegacyMultiplier(int level)
        {
            return UpgradeMath.CalculateMultiplier(Improvement, ImprovementScale, level,
                Direction == UpgradeDirection.Decrease, MinimumMultiplier, MaximumMultiplier);
        }

        public double CalculateValue(double baseValue, int level)
        {
            return UpgradeMath.CalculateValue(baseValue, GetMultiplier(level), MinimumValue, MaximumValue);
        }

        public bool IsLevelAllowed(int level)
        {
            return level >= 0 && (!MaximumLevel.HasValue || level <= MaximumLevel.Value);
        }

        public string FormatValue(double value)
        {
            string format = String.IsNullOrEmpty(DisplayFormat) ? "0.####" : DisplayFormat;
            try
            {
                return value.ToString(format, CultureInfo.InvariantCulture) + (String.IsNullOrEmpty(Unit) ? "" : " " + Unit);
            }
            catch (FormatException)
            {
                return value.ToString("0.####", CultureInfo.InvariantCulture) + (String.IsNullOrEmpty(Unit) ? "" : " " + Unit);
            }
        }

        public static bool TryParse(ConfigNode node, out UpgradeDefinition definition, out string error)
        {
            definition = null;
            error = null;
            if (node == null)
            {
                error = "configuration node is null";
                return false;
            }

            string invalidField;
            if (!ValidateExternalTypes(node, out invalidField))
            {
                error = "field '" + invalidField + "' has an invalid value";
                return false;
            }

            var candidate = new UpgradeDefinition
            {
                Id = Value(node, "id", null),
                DisplayName = Value(node, "displayName", null),
                Category = Value(node, "category", "General"),
                Description = Value(node, "description", ""),
                AdapterId = Value(node, "adapter", null),
                Unit = Value(node, "unit", ""),
                DisplayFormat = Value(node, "displayFormat", "0.####"),
                Enabled = ParseBool(node, "enabled", true),
                IsOverride = ParseBool(node, "override", false),
                BaseScienceCost = ParseInt(node, "baseScienceCost", 10),
                CostScale = ParseDouble(node, "costScale", 2d),
                CostReference = ParseDouble(node, "costReference", 0d),
                CostSizeExponent = ParseInt(node, "costSizeExponent", 2),
                Improvement = ParseDouble(node, "improvement", 0.1d),
                ImprovementScale = ParseDouble(node, "improvementScale", 0.8d),
                DisplayOrder = ParseInt(node, "displayOrder", 0),
                MinimumValue = ParseNullableDouble(node, "minimumValue"),
                MaximumValue = ParseNullableDouble(node, "maximumValue"),
                MinimumMultiplier = ParseNullableDouble(node, "minimumMultiplier"),
                MaximumMultiplier = ParseNullableDouble(node, "maximumMultiplier"),
                MaximumLevel = ParseNullableInt(node, "maximumLevel")
            };

            UpgradeDirection direction;
            if (!Enum.TryParse(Value(node, "direction", "Increase"), true, out direction))
            {
                error = "direction must be Increase or Decrease";
                return false;
            }
            candidate.Direction = direction;

            if (String.IsNullOrEmpty(candidate.Id) || !ValidId.IsMatch(candidate.Id)) error = "id is missing or invalid";
            else if (String.IsNullOrEmpty(candidate.DisplayName)) error = "displayName is required";
            else if (String.IsNullOrEmpty(candidate.AdapterId)) error = "adapter is required";
            else if (candidate.BaseScienceCost < 1) error = "baseScienceCost must be at least 1";
            else if (candidate.CostScale <= 0d) error = "costScale must be greater than zero";
            else if (candidate.CostSizeExponent < 0 || candidate.CostSizeExponent > 3) error = "costSizeExponent must be between 0 and 3";
            else if (candidate.CostReference < 0d) error = "costReference cannot be negative";
            else if (candidate.Improvement <= 0d) error = "improvement must be greater than zero";
            else if (candidate.ImprovementScale < 0d) error = "improvementScale cannot be negative";
            else if (candidate.MaximumLevel.HasValue && candidate.MaximumLevel.Value < 1) error = "maximumLevel must be at least 1";
            else if (HasNonFiniteNumber(candidate)) error = "numeric values must be finite";
            else if (candidate.MinimumValue.HasValue && candidate.MinimumValue.Value < 0d) error = "minimumValue cannot be negative";
            else if (candidate.MaximumValue.HasValue && candidate.MaximumValue.Value < 0d) error = "maximumValue cannot be negative";
            else if (candidate.MinimumMultiplier.HasValue && candidate.MinimumMultiplier.Value <= 0d) error = "minimumMultiplier must be greater than zero";
            else if (candidate.MaximumMultiplier.HasValue && candidate.MaximumMultiplier.Value <= 0d) error = "maximumMultiplier must be greater than zero";
            else if (candidate.MinimumValue.HasValue && candidate.MaximumValue.HasValue && candidate.MinimumValue > candidate.MaximumValue) error = "minimumValue exceeds maximumValue";
            else if (candidate.MinimumMultiplier.HasValue && candidate.MaximumMultiplier.HasValue && candidate.MinimumMultiplier > candidate.MaximumMultiplier) error = "minimumMultiplier exceeds maximumMultiplier";

            if (error != null) return false;
            candidate.Improvement = Math.Abs(candidate.Improvement);
            definition = candidate;
            return true;
        }

        private static bool HasNonFiniteNumber(UpgradeDefinition definition)
        {
            if (!IsFinite(definition.CostScale) || !IsFinite(definition.CostReference) ||
                !IsFinite(definition.Improvement) || !IsFinite(definition.ImprovementScale)) return true;
            foreach (double? value in new[]
            {
                definition.MinimumValue, definition.MaximumValue,
                definition.MinimumMultiplier, definition.MaximumMultiplier
            })
            {
                if (value.HasValue && !IsFinite(value.Value)) return true;
            }
            return false;
        }

        private static bool IsFinite(double value)
        {
            return !Double.IsNaN(value) && !Double.IsInfinity(value);
        }

        private static string Value(ConfigNode node, string name, string fallback)
        {
            return node.HasValue(name) ? node.GetValue(name).Trim() : fallback;
        }

        private static int ParseInt(ConfigNode node, string name, int fallback)
        {
            int value;
            return node.HasValue(name) && Int32.TryParse(node.GetValue(name), NumberStyles.Integer, CultureInfo.InvariantCulture, out value) ? value : fallback;
        }

        private static int? ParseNullableInt(ConfigNode node, string name)
        {
            int value;
            return node.HasValue(name) && Int32.TryParse(node.GetValue(name), NumberStyles.Integer, CultureInfo.InvariantCulture, out value) ? (int?)value : null;
        }

        private static double ParseDouble(ConfigNode node, string name, double fallback)
        {
            double value;
            return node.HasValue(name) && Double.TryParse(node.GetValue(name), NumberStyles.Float, CultureInfo.InvariantCulture, out value) ? value : fallback;
        }

        private static double? ParseNullableDouble(ConfigNode node, string name)
        {
            double value;
            return node.HasValue(name) && Double.TryParse(node.GetValue(name), NumberStyles.Float, CultureInfo.InvariantCulture, out value) ? (double?)value : null;
        }

        private static bool ParseBool(ConfigNode node, string name, bool fallback)
        {
            bool value;
            return node.HasValue(name) && Boolean.TryParse(node.GetValue(name), out value) ? value : fallback;
        }

        private static bool ValidateExternalTypes(ConfigNode node, out string invalidField)
        {
            foreach (string name in new[] { "baseScienceCost", "displayOrder", "maximumLevel", "costSizeExponent" })
            {
                int parsed;
                if (node.HasValue(name) && !Int32.TryParse(node.GetValue(name), NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed))
                {
                    invalidField = name;
                    return false;
                }
            }
            foreach (string name in new[] { "costScale", "costReference", "improvement", "improvementScale", "minimumValue", "maximumValue", "minimumMultiplier", "maximumMultiplier" })
            {
                double parsed;
                if (node.HasValue(name) && !Double.TryParse(node.GetValue(name), NumberStyles.Float, CultureInfo.InvariantCulture, out parsed))
                {
                    invalidField = name;
                    return false;
                }
            }
            foreach (string name in new[] { "enabled", "override" })
            {
                bool parsed;
                if (node.HasValue(name) && !Boolean.TryParse(node.GetValue(name), out parsed))
                {
                    invalidField = name;
                    return false;
                }
            }
            invalidField = null;
            return true;
        }
    }
}
