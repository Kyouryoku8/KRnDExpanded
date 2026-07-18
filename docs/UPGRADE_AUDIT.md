# Upgrade Audit

This audit describes the repository at clean `HEAD` before the extensible-upgrade refactor.

## Baseline build

The clean revision was archived and built against the installed KSP 1.12.5 build 3190 assemblies and installed ClickThroughBlocker, ToolbarController, and `KSP_Log` dependencies, with deployment events disabled. Framework MSBuild treated the ToolsVersion 12 project as ToolsVersion 4 and reported that the .NET Framework 4.7.2 targeting pack was absent. All game/mod references resolved, but the old compiler rejected syntax already present at clean `HEAD`:

- `InstallChecker.cs:26` uses the C# 6 null-conditional operator;
- `KRnD.cs:118` and `KRnDModule.cs:420-429` use later inline `out` declaration syntax.

Those baseline `CS1525`, `CS1026`, and `CS1002` errors were recorded before the recovered refactor was repaired. The refactored source avoids those unsupported forms and now compiles against the real KSP assemblies; the local targeting-pack/toolset warnings remain documented in the test matrix.

## Original flow

| Concern | Original location and behavior |
| --- | --- |
| Global research persistence | `KRnDScenarioModule.OnSave/OnLoad` in `KRnD.cs`; one child node per part, with one value per category. |
| Per-part/vessel persistence | Fifteen `[KSPField(isPersistant = true)]` integers in `KRnDModule.cs`, plus `upgradeToLatest`. |
| Science cost | `KRnD.calculateScienceCost`; the GUI duplicated category selection and mass/resource cost-reference scaling. |
| Improvement calculation | `KRnD.calculateImprovementFactor`; cumulative additive improvements, with the scale exponent beginning after the second increment and a `-90%` lower bound. |
| Original values | `PartStats`; many dedicated fields/dictionaries captured once from loaded prefabs in `KRnD.Awake`. |
| Module detection | Numerous `getXModule` methods in `KRnD.cs`, often returning only the first matching module. Engines and converters returned lists. |
| Part application | One long `KRnD.updatePart(Part, KRnDUpgrade)` method with a section for every category. |
| Editor refresh | `updateEditorVessel` recursively reapplied the global latest model; editor selection was tracked through `onEditorPartEvent`. |
| Flight refresh | `updateVessel` applied latest levels before launch and historic per-part fields after launch; `onVesselChange` triggered it. |
| Catalog refresh | `updateGlobalParts` modified prefabs, then manually regenerated known module/resource tooltip types using a display-name switch. |
| GUI | `KRnDGUI` built applicability lists manually, used a category switch, and exposed a separate purchase method for each category. |
| Variants | `PartStats`/`KRnDVariant` captured mass variants. Both `KRnD` and every `KRnDModule` subscribed to variant events; one handler was incomplete. |

## Existing categories

The following IDs are save-file identifiers and therefore remain stable.

| Stable ID | Original display concept | KSP value(s) modified | Original handling files |
| --- | --- | --- | --- |
| `ispVac` | Vacuum ISP | Vacuum endpoint/interpolation of `atmosphereCurve` on `ModuleEngines*` or one `ModuleRCS*` | `KRnDUpgrade`, `KRnDModule`, `PartStats`, `KRnD`, `KRnDGUI` |
| `ispAtm` | Atmospheric ISP | Atmospheric endpoint/interpolation of the same curves | Same five files |
| `dryMass` | Dry Mass | `Part.mass`, `prefabMass`, variant masses, fairing `UnitAreaMass` | Same five files plus `KRnDVariant` |
| `fuelFlow` | Fuel Flow | Engine `maxFuelFlow` or RCS `thrusterPower` | Same five files |
| `torque` | Torque | Reaction-wheel pitch/yaw/roll torque (all derived from original roll torque) | Same five files |
| `chargeRate` | Charge Rate | Solar-panel `efficiencyMult` | Same five files |
| `crashTolerance` | Crash Tolerance | `Part.crashTolerance`, only if a `ModuleWheelBase` is a landing leg | Same five files |
| `batteryCharge` | Battery Charge | Existing ElectricCharge `maxAmount` | Same five files |
| `generatorEfficiency` | Generator Efficiency | First `ModuleGenerator` output rates; reflected `FissionGenerator.PowerGeneration` | Same five files |
| `converterEfficiency` | Converter Efficiency | Every `ModuleResourceConverter.outputList` ratio | Same five files |
| `parachuteStrength` | Parachute Strength | `ModuleParachute.chuteMaxTemp` | Same five files |
| `maxTemperature` | Max Temp | `Part.maxTemp` and `skinMaxTemp` | Same five files |
| `fuelCapacity` | Fuel Pressure | Capacities of resources discovered from engine propellants | Same five files |
| `harvester` | Drill Efficiency | First `ModuleResourceHarvester.Efficiency` | Same five files |
| `radiatorEfficiency` | Radiator Efficiency | First `ModuleActiveRadiator.maxEnergyTransfer` | Same five files |

RCS thrust and ISP were already handled by `fuelFlow`, `ispVac`, and `ispAtm`; no duplicate RCS category was warranted. Stock fuel cells were already included because they are `ModuleResourceConverter` instances.

## Serialization details

Global saves originally resembled:

```cfg
upgrades
{
    liquidEngine2
    {
        ispVac = 2
        fuelFlow = 1
    }
}
```

Only positive values were written. Loading used `Int32.Parse`, so a malformed value could abort the surrounding scenario load. Each placed part separately persisted fields such as `ispVac_upgrades`, allowing launched vessels to retain a historic model while the global part research advanced.

## Commented or incomplete work

- Antenna power (`antPower`) was commented out in all five repeated category locations.
- The catalog tooltip switch retained a commented antenna case because the displayed antenna rating was not updating correctly.
- `KRnD.OnVariantApplied` iterated variants but did not apply or capture anything.
- `KRnDModule.OnVariantApplied` contained a comment questioning why it had to assign `part.partInfo.variant` manually.

## Defects and inconsistencies found

- `KRnDModule.GetInfo` checked `upgrade.ispVac > 0` before displaying fuel capacity, so a capacity-only upgrade could be omitted and vacuum ISP could trigger a level-zero capacity line.
- Several module helpers returned only one RCS, reaction wheel, solar panel, generator, harvester, radiator, parachute, or landing-leg module.
- Converter snapshots were keyed by `ConverterName`; duplicate names on one part could not be represented independently.
- Generator/resource snapshots were keyed by resource name; duplicate output resources could not be represented independently.
- Reaction-wheel pitch and yaw base values were discarded and later overwritten with the roll value.
- Solar output wrote an improvement multiplier rather than multiplying the captured original `efficiencyMult`.
- GUI previews temporarily mutated the real prefab and attempted to restore it in `finally`.
- The catalog tooltip switch depended on localized display strings, including misspelled `effeciency` cases.
- Science was deducted outside the category upgrade method; a caught application failure could still be followed by a deduction.
- Part-module variant handlers were registered in `Start` without being removed.
- Variant state was stored in shared mutable `PartStats`, creating cross-instance/variant bleed risk.
- Frequent normal refresh messages used error-level logging.
- Existing fission-generator reflection is third-party behavior. It is retained for compatibility but no new third-party adapter was added.

Back up saves before testing migration.
