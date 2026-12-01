# Upgrade Architecture

## Runtime flow

1. `UpgradeRegistry.Initialize` registers compiled adapters, then reads every ModuleManager-resolved `KRND_UPGRADE` node from `GameDatabase`.
2. Invalid nodes, unknown adapters, and unapproved duplicate IDs are logged and skipped.
3. `PartStats` captures one `UpgradeSnapshot` per applicable definition from each pristine loaded part prefab.
4. Saves load into `KRnDUpgrade`, a case-insensitive dictionary keyed by stable ID. Legacy scalar fields are merged into it.
5. `KRnD.updatePart` copies the complete level set into `KRnDModule`, then asks every applicable adapter to calculate values from its original snapshot.
6. The GUI asks the registry for applicable definitions, asks each adapter for a non-mutating preview, and calls the single `PurchaseUpgrade` path.

## Definitions and registry

`UpgradeDefinition` holds identity, display metadata, balance, direction, caps, formatting, and ordering. Its `Id` is independent of `DisplayName`; changing a label therefore does not invalidate saves.

The registry uses ordinal, case-insensitive lookup while preserving each definition's configured spelling when it writes a known ID. It owns:

- adapter registration;
- config parsing and validation;
- explicit `override = true` replacement;
- stable category/display ordering;
- applicability filtering;
- legacy ID aliases;
- legacy per-part ModuleManager balance overrides;
- snapshot capture and science-cost scaling.

The fifteen original IDs resolve their balance from the old `KRnDModule` fields. This preserves existing `@MODULE[KRnDModule]` ModuleManager patches. New IDs use `StockUpgrades.cfg` directly.

## Adapter contract

`IUpgradeAdapter` is the public extension point:

```csharp
public interface IUpgradeAdapter
{
    string Id { get; }
    bool IsApplicable(Part part, UpgradeDefinition definition);
    UpgradeSnapshot CaptureBaseValues(Part part, UpgradeDefinition definition);
    bool Apply(Part part, UpgradeDefinition definition, int level, UpgradeSnapshot baseValues);
    UpgradePreview CreatePreview(Part part, UpgradeDefinition definition,
        int currentLevel, int nextLevel, UpgradeSnapshot baseValues);
}
```

The stock catalog composes focused adapters rather than a category switch:

- `TypedModuleScalarAdapter<T>` for public stock numeric fields;
- `TypedModuleResourceAdapter<T>` for public `ModuleResourceHandler` lists;
- `TypedResourceRatioAdapter<T>` and `ConverterRatioAdapter` for public input/output recipe ratios;
- `TypedFloatCurveAdapter<T>` for independently captured stock module curves;
- `PartValueAdapter` for paired part values such as temperature and joint strength;
- specialized dry-mass, ISP, resource-capacity, and manufacturing-cost adapters;
- `CompositeAdapter` for a definition that spans compatible stock/legacy representations.

Stock KSP fields are accessed through their public compiled types. Reflection is used for the pre-existing optional `FissionGenerator.PowerGeneration` path, an optional `GetPrimaryField` tooltip, and the audited RemoteTech/SCANsat/RealChute adapter layer. Optional adapters match exact full type names, verify fields/lists at runtime, and fail closed when a mod or member is absent.

## Snapshots and indexing

Snapshots can retain scalars, metadata, float curves, resource lists, and cost bases. Keys include the absolute index in `Part.Modules`, the field/list path, the list index, and the configured resource name. This represents:

- multiple modules of one type;
- duplicate converter names;
- duplicate resource names in separate list slots;
- independent pitch/yaw/roll torque;
- all curve keys and tangents;
- every existing part resource.

An adapter verifies the current module name/resource name against metadata before writing. It never reads a value previously written by KRnD as its next base. Repeated catalog, editor, scene, vessel, symmetry, and variant refreshes are therefore idempotent.

Converter output ratios are intentionally shared by Converter Yield and Converter Throughput, while EC inputs are shared by Throughput and Power Efficiency. Their adapters compose all relevant independently capped multipliers from the common original ratio, preventing last-writer loss or compounding.

Vacuum and atmospheric ISP similarly rebuild a complete curve from the original snapshot using both stored levels on every pass.

## Progression and clamping

The refactor retains the original KRnD cumulative formulas. At level `n`, improvements are additive; the configured diminishing scale begins affecting the third increment, matching legacy behavior. Science cost uses the same cumulative sequence and saturates at `Int32.MaxValue`.

`UpgradeDirection.Decrease` converts a positive configured improvement to a lower multiplier. Adapters apply, in order:

1. cumulative improvement;
2. minimum/maximum multiplier;
3. multiplication by the original value;
4. minimum/maximum absolute value;
5. finite/nonnegative validation.

Intervals and durations use nonzero configured floors. Purchasing stops when `maximumLevel` is reached or a cap makes the next preview identical.

## Save serialization and migration

Global and per-part levels now use:

```cfg
UPGRADE
{
    id = transmissionRate
    level = 2
}
```

`KRnDUpgrade` retains unknown IDs and clones/copies its entire dictionary. Scenario loading also recognizes all fifteen direct legacy values. `KRnDModule` retains its fifteen persistent integer fields, merges them on load, and mirrors known levels back to those fields on save for integration compatibility. New-format nodes take precedence where both forms exist.

Placed vessels continue to carry their own full level dictionary. Prelaunch vessels receive current global research; launched vessels receive their historic part levels unless `upgradeToLatest` is set.

The two stores are intentionally independent: scenario-level entries are the latest researched model for the catalog/editor and newly created equipment, while each placed `KRnDModule` is the model that particular part launched with. Saving either store writes the same readable `UPGRADE` node shape, but loading a launched vessel never replaces its per-part dictionary with the scenario dictionary unless the existing prelaunch/`upgradeToLatest` rules request it.

## GUI and purchase transaction

The GUI renders the registry's applicable definitions, grouped by category. The selected adapter supplies current and next values without changing the prefab. The window shows description, current level/value, next level/value, relative effect, science cost, cap state, and an unavailability reason.

`PurchaseUpgrade` validates definition, adapter, applicability, snapshot, level/cap, preview change, and science. It applies the target field first. Only after a successful application does it update the global dictionary, catalog, editor craft, and active vessel, then deduct science once.

## Refresh and variants

- Catalog refresh applies global levels to every prefab and regenerates module/resource/R&D information generically.
- Editor refresh recursively applies global levels to the whole craft, including symmetry counterparts.
- Flight refresh applies global levels before launch and per-part historic levels afterward.
- Variant events reapply from pristine snapshots; they do not recapture already-upgraded values.
- Dry-mass variant bases are captured by stable variant index and name. Shared `AvailablePart` variant objects are only written while applying the prefab, preventing a historic flight vessel from rewriting catalog variants.
- Manufacturing cost is likewise written only on the prefab because `AvailablePart` and its variant records are shared with flight instances. Base cost and each original variant cost delta are scaled together, so the complete selected-variant price changes proportionally without touching entry cost.

## Adding an adapter-backed definition

Code that intentionally extends KRnD should implement `IUpgradeAdapter` and register an instance before registry initialization. A `KRND_UPGRADE` node can then reference its adapter ID; no GUI, persistence, purchase, or refresh code changes are required.

Third-party compatibility must validate assembly/module availability and use conditional definitions. The built-in optional layer for RemoteTech, SCANsat, and RealChute demonstrates this without compile-time references; see `MOD_COMPATIBILITY_ARCHITECTURE.md`.

## Known limitation

`wheelSafeSpeed` is registered with an unsupported adapter and disabled. The audited KSP field surface exposed stress/impact tolerance and motor speed, but no verified field that independently controls the speed at which stock wheel damage begins. Using motor maximum speed or stress tolerance as an approximation would couple unrelated behavior.
