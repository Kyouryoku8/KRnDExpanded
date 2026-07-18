# RemoteTech, SCANsat, and RealChute Compatibility Audit

Audit date: 2026-07-18. The audit was performed before compatibility code was changed, against KSP 1.12.5 build 3190 and the active `GameData` installation. Machine-specific absolute paths are intentionally omitted.

## Repository baseline

The work began from `feature/extensible-stock-upgrades` with a clean worktree and continued on `feature/remotetech-scansat-realchute`. The existing implementation already supplied:

- a validated `UpgradeRegistry` and stable `UpgradeDefinition` IDs;
- `IUpgradeAdapter`, `UpgradeSnapshot`, deterministic module/list indexing, and pristine-prefab capture;
- dictionary persistence in both the scenario (latest researched model) and each placed `KRnDModule` (launched model);
- generic GUI, preview, science-cost, purchase, refresh, symmetry, vessel-load, and variant paths;
- 52 stock definitions and 51 registered stock/legacy adapters.

No existing RemoteTech, SCANsat, RealChute, or unfinished antenna adapter was present. The project targets .NET Framework 4.7.2 and references KSP/Unity plus KRnD's existing required support libraries. Optional-mod assemblies were deliberately not added as compile-time references.

## Installed versions and assemblies

| Mod | Detected version | Assembly | Relevant types |
| --- | --- | --- | --- |
| RemoteTech | 1.9.12 | `GameData/RemoteTech/Plugins/RemoteTech.dll` | `RemoteTech.Modules.ModuleRTAntenna`, `ModuleRTAntennaPassive`, `ModuleRTDataTransmitter` |
| SCANsat | 21.1.0 | `GameData/SCANsat/Plugins/SCANsat.dll` | `SCANsat.SCAN_PartModules.SCANsat`, derived `ModuleSCANresourceScanner` |
| RealChute | 1.4.9.5 | `GameData/RealChute/Plugins/RealChute.dll` | `RealChute.RealChuteModule`, `RealChute.Parachute`, `MaterialDefinition` |

`ModuleManager.ConfigCache` contained representative instances of all audited module names.

## RemoteTech findings

`ModuleRTAntenna` exposes `Mode0OmniRange`, `Mode1OmniRange`, `Mode0DishRange`, `Mode1DishRange`, `DishAngle`, `EnergyCost`, `MaxQ`, `RTPacketInterval`, `RTPacketSize`, and `RTPacketResourceCost`. `ModuleRTAntennaPassive` exposes `OmniRange` and the three `RTPacket*` fields. Active and passive modules retain a transmitter config and a runtime `IScienceDataTransmitter` in `mTransmitterConfig` and `mTransmitter`.

Runtime inspection established:

- Omni/dish runtime range is recomputed from the mode fields. Scaling only existing positive fields preserves antenna type.
- Science data rate is `PacketSize / PacketInterval`. Reducing interval with size and resource cost unchanged improves rate without changing EC per unit of data.
- EC per data unit is `PacketResourceCost / PacketSize`. Reducing resource cost with size and interval unchanged improves efficiency without changing rate.
- `OnStart` can recreate/synchronize the runtime transmitter from the `RTPacket*` source fields. Compatibility must update source fields, cached transmitter config, and an existing runtime transmitter.
- `EnergyCost` is the authoritative active-antenna operating cost. Its runtime resource-handler rate must be scaled by the same ratio.
- `DishAngle` is the targeting cone angle; `RTDishCosAngle` is its cached cosine.
- `MaxQ` is read by RemoteTech's dynamic-pressure handling and is a safe, finite deployment-strength target.

Representative configs included passive command-pod antennas, active omni antennas, and dishes with a nested `TRANSMITTER` node.

## SCANsat findings

The base `SCANsat` module exposes public `fov`, `min_alt`, `best_alt`, and `max_alt` fields. `ModuleSCANresourceScanner` derives from it. The scanner's KSP resource handler consumes ElectricCharge from a nested `RESOURCE` node; there is no current authoritative numeric `power` field to modify. Some third-party legacy configs still contain a `power` key, but SCANsat 21.1's runtime behavior uses `resHandler.inputResources`.

The safe upgrade surface is therefore:

- scale each positive `fov` independently;
- scale only positive ElectricCharge input rates;
- reduce `min_alt`, preserve `best_alt`, and increase `max_alt`, while enforcing `0 <= min <= best <= max`.

Sensor masks, resource/map capabilities, scan names, and daylight requirements are not touched.

## RealChute findings and safety limits

`RealChuteModule.parachutes` is a list of independent `RealChute.Parachute` objects. Each parachute exposes `minPressure`, `preDeploymentSpeed`, and `deploymentSpeed`; the last two are durations in RealChute's deployment progression, despite their historical names. It also stores player-selected `preDeployedDiameter`, `deployedDiameter`, and material.

The following are safe:

- lower each positive `minPressure` from its pristine value without changing pressure/altitude mode or deployment altitude;
- shorten each positive pre/full deployment duration without changing canopy state or geometry.

The following were omitted:

- **Parachute Heat Strength:** the destruction threshold is `MaterialDefinition.MaxTemp`, held in shared material-library data. `chuteTemperature` is current temperature, not a hardware limit. Mutating shared material data would affect unrelated chutes.
- **Parachute Drag:** effective force is derived from current canopy area/diameter and shared `MaterialDefinition.DragCoefficient`. Runtime area is recalculated; changing diameter violates the player-geometry exclusion, and changing shared material affects unrelated parts.
- **Spare Chute Capacity:** `RealChuteModule.spareChutes` is the persistent remaining inventory used by repacking. No separate immutable hardware-capacity field was found, so increasing it would conflate capacity with current consumable state.

No approximation is implemented for these three features.

## API ambiguity and compatibility policy

The adapters identify optional module classes by their exact full names through reflection and walk base classes for SCANsat derivatives. Missing types, fields, lists, runtime transmitters, or resource handlers make an adapter inapplicable or skip that target; they do not prevent KRnD from loading. `:NEEDS` conditions keep mod-specific definitions out of `GameDatabase` when their dependency is absent.

Support is validated for the installed versions above. A future mod release that renames an audited member will fail closed for that target and should be re-audited with `Tests/Validate-ModCompatibilityApi.ps1`.
