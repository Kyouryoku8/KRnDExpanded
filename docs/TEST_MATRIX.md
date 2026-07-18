# Test Matrix

## Environment status

Stock API bindings and representative internal names were resolved from the installed KSP 1.12.5 build 3190 `Assembly-CSharp.dll` and `GameData/Squad/Parts` configs. The names below are internal part IDs from that installation, not localized titles.

No in-game row is claimed as passed. Back up the test career save first.

## Procedure required for every enabled category

For each row:

1. Confirm the option appears only when the adapter's stock module/field is present.
2. Record the pristine value and confirm level zero matches it.
3. Buy level one and compare the applied value with the GUI preview/configured formula.
4. Verify the science cost and that science is deducted exactly once.
5. Save/reload and confirm both the global research and placed-part level persist.
6. Enter/leave the editor and confirm no compounding.
7. Load/switch/reload a flight vessel and confirm no compounding.
8. Create, attach, detach, and modify symmetry counterparts; confirm all copy/apply the complete level dictionary.
9. Switch every stock variant and confirm the base snapshot/variant mass remains stable.
10. Buy to the configured cap/maximum level and confirm further purchase is disabled with a reason.
11. Inspect logs for snapshot mismatches, missing fields, NaN, infinity, negative values, or zero divisors.
12. Repeat with a part containing multiple matching modules/list entries where a stock example exists.

## Existing-upgrade regressions

| Stable ID | Representative stock configuration | Specific checks | Result |
| --- | --- | --- | --- |
| `fuelFlow` | `liquidEngine`, `RCSBlock_v2` | Both remain one displayed Thrust category; multi-mode engines and RCS use original values. | Not run |
| `ispVac`, `ispAtm` | `liquidEngine`, `JetEngine`, `RCSBlock_v2` | Endpoint/interpolation preview and curve; both levels compose. | Not run |
| `dryMass` | `strutCube`, `fairingSize1`, part with variants | Fairing area mass and each variant use pristine values; no shared flight/catalog bleed. | Not run |
| `torque` | `probeCoreHex` | Independent original pitch/yaw/roll ratios are preserved. | Not run |
| `chargeRate` | `solarPanels5` | Original `efficiencyMult` is retained and multiplied. | Not run |
| `crashTolerance` | `miniLandingLeg`, `wheelMed` | Visible only on `wheelType = LEG`. | Not run |
| `batteryCharge` | `batteryPack` | Full tank stays full; partial amount is not gifted; max amount persists. | Not run |
| `fuelCapacity` | `fuelTankSmall`, Ore tank, `HeatShield2` | All existing non-EC/non-IntakeAir resources; types unchanged. | Not run |
| `generatorEfficiency` | `rtg` | Every output and duplicate module instance is independent. | Not run |
| `converterEfficiency` | `ISRU`, `FuelCell` | Only outputs increase; fuel cell is not duplicated as its own category. | Not run |
| `harvester` | `RadialDrill` | Extraction efficiency changes; power use does not. | Not run |
| `radiatorEfficiency` | `radPanelSm` | Heat rejection changes; power use does not. | Not run |
| `parachuteStrength` | `parachuteRadial` | Only canopy temperature changes. | Not run |
| `maxTemperature` | Any eligible part | Internal and skin limits scale from their independent originals. | Not run |

## New stock categories

| ID | Representative stock module/property | Isolation checks | Result |
| --- | --- | --- | --- |
| `gimbalRange` | `SSME` | Axis enablement and limiter unchanged. | Not run |
| `gimbalResponse` | `SSME` response-enabled gimbal | Range unchanged; response-disabled gimbals excluded. | Not run |
| `engineResponse` | `JetEngine` | Thrust and ISP unchanged. | Not run |
| `engineThermalEfficiency` | `liquidEngine` | Part max temperatures unchanged; 50% floor. | Not run |
| `alternatorOutput` | `liquidEngine` | Resource names/ratios relative to one another preserved; ordinary generators excluded. | Not run |
| `reactionWheelPowerEfficiency` | `probeCoreHex` | Torque unchanged. | Not run |
| `commandPowerEfficiency` | `probeCoreHex` | Crew/control/hibernation/SAS unchanged. | Not run |
| `antennaRange` | `longAntenna`, `RelayAntenna5` | Type/combinability unchanged; finite 5x cap. | Not run |
| `transmissionRate` | Transmitter `packetInterval` | Packet size and EC/packet unchanged. | Not run |
| `transmissionPowerEfficiency` | Transmitter `packetResourceCost` | Packet size/interval unchanged. | Not run |
| `experimentTransmissionRecovery` | `GooExperiment` | Never over 1; identity/value/cap/masks/rerunnability unchanged. | Not run |
| `labDataCapacity` | `Large_Crewed_Lab` | Other lab fields unchanged. | Not run |
| `labProcessingRate` | `Large_Crewed_Lab` | Science multiplier/cap unchanged. | Not run |
| `labScienceCapacity` | `Large_Crewed_Lab` | Processing and science multiplier unchanged. | Not run |
| `labPowerEfficiency` | `Large_Crewed_Lab` | Processing unchanged. | Not run |
| `converterThroughput` | `ISRU`, `FuelCell` | All ratios scale together, including EC; DumpExcess unchanged. | Not run |
| `converterPowerEfficiency` | Converter EC input | Material inputs and every output unchanged; EC-only output does not qualify. | Not run |
| `harvesterPowerEfficiency` | `RadialDrill` | Harvester Efficiency unchanged. | Not run |
| `radiatorPowerEfficiency` | `radPanelSm` | `maxEnergyTransfer` unchanged. | Not run |
| `wingLift` | `deltaWing` | Control surfaces excluded; drag unchanged; +25% cap. | Not run |
| `controlSurfaceAuthority` | `smallCtrlSrf` | User authority limiter, pitch/yaw/roll flags, deployment unchanged. | Not run |
| `controlSurfaceResponse` | `smallCtrlSrf` | Range/authority unchanged. | Not run |
| `airIntakePerformance` | `ramAirIntake` | Resource type unchanged; no module/resource created. | Not run |
| `parachuteDrag` | `parachuteRadial` | Ratio between both states preserved; heat unchanged. | Not run |
| `lowPressureDeployment` | `parachuteRadial` | Nonzero floor; drag/heat unchanged. | Not run |
| `parachuteDeploymentRate` | `parachuteRadial` | Semi/full speeds scale together; drag/heat unchanged. | Not run |
| `ablatorEfficiency` | `HeatShield2` | Ablator max amount unchanged; positive floor. | Not run |
| `heatShieldInsulation` | `HeatShield2` | Max temperature/global conductivity unchanged. | Not run |
| `wheelMotorOutput` | `wheelMed`, `roverWheel3` | Every curve key scales; braking/steering unchanged. | Not run |
| `wheelPowerEfficiency` | Motor resource-handler ElectricCharge input | Torque curve unchanged; both `ModuleWheelMotor` and `ModuleWheelMotorSteering` are covered. | Not run |
| `wheelSafeSpeed` | Disabled | Confirm absent from GUI and clear config/documentation reason. | Not run |
| `brakeTorque` | `wheelMed`, `GearSmall` | Motor torque unchanged. | Not run |
| `wheelStressTolerance` | `wheelMed` | Damage remains enabled and finite. | Not run |
| `jointStrength` | `strutCube` | Both scale proportionally; nodes/autostrut unchanged. | Not run |
| `manufacturingCost` | Prefab/variant purchase cost | Editor/vessel cost refresh; variant deltas scale; entry cost/tech unchanged; 50%/1-fund floors. | Not run |
| `separationForce` | `Decoupler_1`, `radialDecoupler` | Staging/crossfeed/nodes unchanged. | Not run |
| `fairingEjectionForce` | `fairingSize1` | Area mass, shape, panel count unchanged. | Not run |

## Multi-module/composition cases

- A multi-mode engine with two engine modules: thrust, ISP, response, and heat snapshots remain index-aligned.
- A part with two transmitters: antenna power, interval, and packet cost are independent.
- A converter with multiple material inputs, EC input, multiple outputs, and a dumpable output: Yield × Throughput and Throughput × EC Efficiency compose from each original ratio.
- A part with multiple converters sharing `ConverterName`: no dictionary collision.
- A part with multiple reaction wheels/generators/harvesters/radiators: all matching module indices are updated.
- A part with duplicate resource names in different module list positions: indexes remain independent.

## Automated/static checks

| Check | Command | Current result |
| --- | --- | --- |
| Pure improvement/science/finite clamp logic | Compile `Source/UpgradeMath.cs` with `Tests/UpgradeMathTests.cs` using .NET Framework `csc`, then run | Passed |
| Catalog count, required ID/adapter, duplicate IDs, adapter registration, project file inclusion | `powershell -ExecutionPolicy Bypass -File Tests/Validate-StockCatalog.ps1` | Passed: 52 definitions/adapter bindings, no duplicate IDs |
| Stock API fields and representative internal part names | `powershell -ExecutionPolicy Bypass -File Tests/Validate-StockApi.ps1 -KspDir <path>` | Passed against KSP 1.12.5: 74 members and 30 internal part names |
| Config validation, legacy/new migration, unknown-ID round trip, cloning/case behavior | Compile/run `Tests/PersistenceAndConfigTests.cs` against the Debug assembly and KSP assemblies | Passed |
| Clean baseline project build | Framework MSBuild on archived clean `HEAD` with real KSP/dependency DLLs | Failed on pre-existing C# 6/7 syntax; targeting-pack/toolset warnings recorded in `UPGRADE_AUDIT.md` |
| Refactored Debug project build | Existing solution with real `KSPDIR`, deployment events disabled | Passed against KSP 1.12.5; local toolset/targeting-pack warnings remain |
| Refactored Release project build | Existing solution with real `KSPDIR`, deployment events disabled | Passed against KSP 1.12.5; local toolset/targeting-pack warnings remain |

Missing-adapter and registry override behavior still require a loaded KSP `GameDatabase`/ModuleManager lifecycle and remain in the manual in-game matrix. The standalone tests use the installed real `ConfigNode` implementation rather than duplicating proprietary KSP types.
