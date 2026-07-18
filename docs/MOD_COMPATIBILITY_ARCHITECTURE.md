# Optional-Mod Compatibility Architecture

## Integration with expanded KRnD

Optional support is a thin adapter layer over the existing registry. It does not add mod-specific persistence fields, GUI buttons, or purchase methods. `StockAdapterCatalog` composes optional implementations into existing generic adapter IDs and registers six genuinely new definition adapters.

The reused saved IDs are:

| Stable definition ID | Stock target | Optional target |
| --- | --- | --- |
| `antennaRange` | `ModuleDataTransmitter.antennaPower` | RemoteTech existing positive omni/dish range fields |
| `transmissionRate` | stock packet interval | RemoteTech `RTPacketInterval` plus cached/runtime transmitter |
| `transmissionPowerEfficiency` | stock packet resource cost | RemoteTech `RTPacketResourceCost` plus cached/runtime transmitter |
| `lowPressureDeployment` | stock minimum opening pressure | every RealChute `minPressure` |
| `parachuteDeploymentRate` | stock deployment speed | inverse scaling of every RealChute pre/full deployment duration |

This means research follows the concept across stock and mod parts without duplicate GUI categories. The six new stable IDs are `remoteTechOperatingEfficiency`, `remoteTechDishBeamWidth`, `remoteTechDeploymentStrength`, `scanSatFieldOfView`, `scanSatPowerEfficiency`, and `scanSatAltitudeEnvelope`.

## Optional dependency boundary

`ModCompatibilityAdapters.cs` has no compile-time reference to any supported mod. It operates on `PartModule`, KSP resource-handler types, and reflected fields/lists. Exact full type names provide applicability checks. The assembly can therefore load with any combination of RemoteTech, SCANsat, and RealChute absent.

`ModCompatibilityUpgrades.cfg` uses ModuleManager `:NEEDS` conditions for the six new definitions. Conditional description patches document generic definitions when their optional target is installed. Reflection adapters remain registered but inert when the corresponding type is absent.

## Snapshots and idempotence

All optional values are captured by absolute `Part.Modules` index. RealChute keys also include parachute-list index; SCANsat resource keys include resource-list index. Metadata retains the KSP module name and is checked before writes. `CompositeAdapter` prefixes child snapshots, preventing key collisions between stock and optional representations.

Every application calculates from the pristine prefab snapshot and the saved level. No adapter reads its previously upgraded value as a new base. Existing editor, symmetry, catalog, vessel-load, and variant refresh paths therefore reapply optional values without compounding.

## Runtime synchronization

RemoteTech science transmission has three copies that can matter during a part's lifetime:

1. authoritative `RTPacket*` fields on the antenna module;
2. `mTransmitterConfig`, used when RemoteTech creates/recreates the transmitter;
3. the current `mTransmitter`, when already present.

The packet adapters update all available copies. Packet size is untouched. For rate, `rate = PacketSize / PacketInterval`; for EC per data, `costPerData = PacketResourceCost / PacketSize`.

RemoteTech dish angle also updates the cached cosine. Active-antenna `EnergyCost` and its matching runtime resource-handler rate are scaled together from their independently captured originals.

SCANsat power changes only existing positive ElectricCharge inputs. Altitude-envelope math uses the configured improvement multiplier for maximum altitude and half that cumulative gain for minimum altitude, with a 50% minimum-altitude multiplier floor. Best altitude remains unchanged.

RealChute deployment fields are durations, so the generic improvement multiplier is applied inversely. A 1.1 multiplier produces a duration of `base / 1.1`; `minimumValue` supplies the configurable duration floor (0.1 seconds by default).

## Failure behavior

Missing optional fields or lists are treated as nonapplicable. Snapshot module mismatches use KRnD's deduplicated contextual warning path. Reflection write failures are caught and logged; registry-level applicability/capture/apply guards add part, upgrade, and adapter context. No check runs per editor frame solely for diagnostics.

## Adding another optional adapter

1. Audit the installed assembly and final ModuleManager config; do not infer fields from names.
2. Prefer a generic saved ID when the behavior is genuinely the same.
3. Implement `IUpgradeAdapter` with pristine snapshots and deterministic indices.
4. Register the adapter before definitions load.
5. Add a `KRND_UPGRADE:NEEDS[Dependency]` node only for a new concept.
6. Add field/API validation, pure math tests, documentation, and absent-mod tests.
7. Keep third-party DLLs outside the repository and avoid a compile-time reference when reflection can fail closed.
