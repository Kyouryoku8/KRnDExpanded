# `KRND_UPGRADE` Configuration Reference

Definitions are normal KSP config nodes loaded after ModuleManager has applied patches. Balance and presentation belong in config; compiled adapters own stock behavior and field validation.

## Schema

| Field | Required | Default | Meaning |
| --- | --- | --- | --- |
| `id` | Yes | — | Stable save identifier matching `^[A-Za-z][A-Za-z0-9._-]*$`. Lookup is case-insensitive; known IDs save with configured spelling. |
| `displayName` | Yes | — | Player-facing label. It may change without changing `id`. |
| `category` | No | `General` | GUI group; groups sort case-insensitively. |
| `description` | No | Empty | Current/next behavior explanation shown in the GUI. |
| `adapter` | Yes | — | Registered `IUpgradeAdapter.Id`. Unknown adapters cause the definition to be logged and skipped. |
| `enabled` | No | `true` | Disabled definitions load for validation but do not appear or apply. |
| `override` | No | `false` | A later duplicate may replace an earlier definition only when this is `true`. Otherwise the duplicate is logged and skipped. |
| `baseScienceCost` | No | `10` | Positive first-level base cost. |
| `costScale` | No | `2` | Positive legacy KRnD cumulative cost scale. |
| `costReference` | No | `0` | When positive, scales the base cost by `snapshot cost basis / costReference` (used by capacities, rates, and other measurable baseline stats). |
| `costSizeExponent` | No | `2` | Scales performance research cost by the selected linear size raised to this power. Use `3` for volume, `2` for area, and `0` for no size factor. Size unlock prices are shared across sizes. |
| `improvement` | No | `0.1` | Positive first increment, expressed as a fraction (`0.1` = 10%). |
| `improvementScale` | No | `0.8` | Nonnegative diminishing scale used by the existing KRnD cumulative formula. |
| `direction` | No | `Increase` | `Increase` or `Decrease`, case-insensitive. Use a positive `improvement` for both. |
| `minimumValue` | No | None | Absolute nonnegative floor after multiplier calculation. |
| `maximumValue` | No | None | Absolute ceiling after multiplier calculation. |
| `minimumMultiplier` | No | None | Floor relative to the original value; e.g. `0.4` limits a reduction to 60%. |
| `maximumMultiplier` | No | None | Ceiling relative to the original value; e.g. `1.25` caps lift at +25%. |
| `maximumLevel` | No | None | Highest purchasable positive level. |
| `unit` | No | Empty | Suffix used in current/next value formatting. |
| `displayFormat` | No | `0.####` | .NET invariant numeric format, such as `0.00` or `0.###E+0`. Invalid formats fall back to `0.####`. |
| `displayOrder` | No | `0` | Order inside the category, followed by display name. |

Missing optional values use the documented defaults. Present but malformed numeric/boolean values cause the definition to be logged and skipped. Invalid definitions never abort game loading. All numeric values must be finite; absolute caps may not be negative; multiplier caps must be greater than zero; minimums may not exceed maximums; costs and improvements must be positive; scales/cost references may not be negative.

## Caps

Multiplier caps apply before absolute caps. All adapter results reject NaN/infinity and remain nonnegative. The stock file uses nonzero absolute floors for packet intervals, pressure, ablator loss, and conductivity. A next level that no longer changes the preview is unavailable even if `maximumLevel` is higher.

For a decrease definition, `minimumMultiplier = 0.4` means “never use less than 40% of the original,” not “reduce by 40%.”

## Duplicate and override behavior

IDs are duplicate if they differ only by case. The first valid definition wins unless the later node contains `override = true`. Overrides replace the whole definition rather than merging individual missing fields, so an override should state every non-default value it needs.

ModuleManager normally edits an existing node instead of creating a duplicate:

```cfg
@KRND_UPGRADE:HAS[#id[transmissionRate]]
{
    @baseScienceCost = 20
    @maximumMultiplier = 4
}
```

## Built-in adapter IDs

| Adapter ID | Stock target |
| --- | --- |
| `stockEngineIsp` | Original `atmosphereCurve` on all `ModuleEngines`, `ModuleEnginesFX`, `ModuleRCS`, and `ModuleRCSFX` instances; combines both ISP levels. |
| `stockThrust` | Engine `maxFuelFlow` and RCS `thrusterPower`. |
| `stockDryMass` | Part mass, prefab mass, stock variant mass, and procedural-fairing area mass. |
| `stockReactionWheelTorque` | Independent pitch/yaw/roll torque fields. |
| `stockSolarOutput` | Original solar-panel `efficiencyMult`. |
| `stockLandingLegCrashTolerance` | Part crash tolerance only with `ModuleWheelBase.wheelType = LEG`. |
| `stockElectricChargeCapacity` | Existing ElectricCharge `maxAmount`. |
| `stockResourceCapacity` | Existing non-EC, non-IntakeAir resource `maxAmount`. |
| `stockGeneratorOutput` | All `ModuleGenerator` outputs; retained legacy fission-generator field path. |
| `stockConverterYield` | All converter output ratios, composed with throughput. |
| `stockHarvesterOutput` | `ModuleResourceHarvester.Efficiency`. |
| `stockRadiatorHeatRejection` | `ModuleActiveRadiator.maxEnergyTransfer`. |
| `stockParachuteHeatStrength` | `ModuleParachute.chuteMaxTemp`. |
| `stockMaxTemperature` | Part internal and skin maximum temperatures. |
| `stockGimbalRange` / `stockGimbalResponse` | `ModuleGimbal.gimbalRange` / verified response speed when enabled. |
| `stockEngineResponse` / `stockEngineHeatProduction` | Engine acceleration/deceleration speeds / heat production. |
| `stockAlternatorOutput` | ElectricCharge outputs of every `ModuleAlternator`. |
| `stockReactionWheelPower` / `stockCommandPower` | ElectricCharge inputs on reaction-wheel / command modules. |
| `stockAntennaPower` | `ModuleDataTransmitter.antennaPower`; also existing positive RemoteTech omni/dish ranges. |
| `stockTransmitterRate` | Stock `packetInterval` or RemoteTech `RTPacketInterval` (lower interval = higher data rate). |
| `stockTransmitterEfficiency` | Stock `packetResourceCost` or RemoteTech `RTPacketResourceCost` only. |
| `stockExperimentTransmission` | `ModuleScienceExperiment.xmitDataScalar`, capped at 1. |
| `stockLabDataCapacity` | `ModuleScienceLab.dataStorage`. |
| `stockLabProcessingRate` | `ModuleScienceConverter.dataProcessingMultiplier`. |
| `stockLabScienceCapacity` | `ModuleScienceConverter.scienceCap`. |
| `stockLabPower` | `ModuleScienceConverter.powerRequirement`. |
| `stockConverterThroughput` | All converter input/output ratios, composed with yield and EC efficiency. |
| `stockConverterPower` | Converter ElectricCharge inputs only. |
| `stockHarvesterPower` / `stockRadiatorPower` | ElectricCharge inputs on harvesters / active radiators. |
| `stockWingLift` | Fixed `ModuleLiftingSurface.deflectionLiftCoeff` only. |
| `stockControlAuthority` / `stockControlResponse` | Control-surface range / actuator speed. |
| `stockIntakePerformance` | Existing `ModuleResourceIntake.area`. |
| `stockParachuteDrag` | Semi-deployed and fully deployed drag together. |
| `stockParachutePressure` | Stock minimum opening pressure or each RealChute `minPressure`. |
| `stockParachuteDeployment` | Stock semi/full speeds or inverse-scaled RealChute pre/full deployment durations. |
| `stockAblatorEfficiency` | Positive `ModuleAblator.lossConst`; Ablator capacity is untouched. |
| `stockHeatShieldInsulation` | `ModuleAblator.reentryConductivity` only. |
| `stockWheelMotorOutput` | Every key value in the wheel motor torque curve. |
| `stockWheelPower` | ElectricCharge input in the resource handler of `ModuleWheelMotor` and `ModuleWheelMotorSteering`. |
| `stockWheelSafeSpeed` | Unsupported placeholder; the supplied definition is disabled. |
| `stockBrakeTorque` | `ModuleWheelBrakes.maxBrakeTorque`. |
| `stockWheelStress` | `ModuleWheelDamage.stressTolerance`. |
| `stockJointStrength` | Part breaking force and breaking torque together. |
| `stockManufacturingCost` | Shared prefab base purchase cost and stock variant cost deltas; never entry cost. |
| `stockSeparationForce` | `ejectionForce` on stack/radial decouplers and separators. |
| `stockFairingEjection` | Procedural-fairing `ejectionForce`. |

## Example

```cfg
KRND_UPGRADE
{
    id = transmissionRate
    displayName = Transmission Rate
    category = Communications
    description = Reduces packet interval while preserving packet size and EC cost.
    adapter = stockTransmitterRate
    enabled = true
    baseScienceCost = 15
    costScale = 2
    improvement = 0.25
    improvementScale = 0.8
    direction = Decrease
    minimumMultiplier = 0.2
    minimumValue = 0.001
    maximumLevel = 10
    unit = s/packet
    displayOrder = 20
}
```

## Optional-mod adapter IDs

| Adapter ID | Dependency | Target | Default/cap |
| --- | --- | --- | --- |
| `remoteTechOperatingEfficiency` | RemoteTech | Active `ModuleRTAntenna.EnergyCost` and its runtime input rate | -10% first level; 0.4x floor; EC/s |
| `remoteTechDishBeamWidth` | RemoteTech | Positive dish `DishAngle` and cached cosine | +10%; 2x and 90-degree caps |
| `remoteTechDeploymentStrength` | RemoteTech | Positive `MaxQ` | +10%; 2x cap; Pa |
| `scanSatFieldOfView` | SCANsat | Positive `fov` on every scanner | +10%; 2x and 30-degree caps |
| `scanSatPowerEfficiency` | SCANsat | Positive ElectricCharge input rates | -10%; 0.4x floor; EC/s |
| `scanSatAltitudeEnvelope` | SCANsat | `min_alt`/`max_alt`, best preserved | first level about -5%/+10%; max 2x envelope gain |

All six definitions cost 15 science at level one, use `costScale = 2`, `improvementScale = 0.8`, and have `maximumLevel = 10`. A category is hidden when its `:NEEDS` dependency is absent or its adapter finds no positive, safe target. See `ModCompatibilityUpgrades.cfg` for authoritative balance.

## Future third-party adapter

A config node cannot safely invent behavior by naming arbitrary fields. Audit the installed API, implement and register an `IUpgradeAdapter`, validate target availability, and ship a conditional `KRND_UPGRADE` node. Persistence, ordering, previews, purchasing, and the GUI then work without per-category core changes.
