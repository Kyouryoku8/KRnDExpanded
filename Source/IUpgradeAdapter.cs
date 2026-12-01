namespace KRnD
{
    /// <summary>
    /// Extension point that binds an upgrade definition to stock Part/PartModule properties.
    /// Implementations must capture pristine prefab values and apply levels idempotently.
    /// </summary>
    public interface IUpgradeAdapter
    {
        /// <summary>Stable identifier referenced by <c>KRND_UPGRADE.adapter</c>.</summary>
        string Id { get; }

        /// <summary>Returns whether the definition can safely modify at least one value on this part.</summary>
        bool IsApplicable(Part part, UpgradeDefinition definition);

        /// <summary>Captures all pristine values required to apply this definition idempotently.</summary>
        UpgradeSnapshot CaptureBaseValues(Part part, UpgradeDefinition definition);

        /// <summary>Applies a level from the supplied pristine snapshot; returns true only when a target was written.</summary>
        bool Apply(Part part, UpgradeDefinition definition, int level, UpgradeSnapshot baseValues);

        /// <summary>Creates a non-mutating, player-facing current/next value preview.</summary>
        UpgradePreview CreatePreview(Part part, UpgradeDefinition definition, int currentLevel, int nextLevel, UpgradeSnapshot baseValues);
    }
}
