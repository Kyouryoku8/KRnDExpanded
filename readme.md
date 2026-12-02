# KRnD: Kerbal Research & Development

KRnD is a Kerbal Space Program 1.12.x mod that lets career players spend science to improve unlocked parts. This fork uses a configuration-driven registry: upgrade balance and presentation live in `GameData/KRnD/Configs`, while small adapters bind stable upgrade IDs to stock and optional-mod behavior.

The stock catalog contains the original KRnD research categories plus 41 additional categories for propulsion, command, communications, science, resource processing, thermal systems, aerodynamics, parachutes, wheels, structures, costs, staging, and fairings. Wheel Safe Speed is included but disabled because no independent, reliable KSP 1.12 per-wheel damage-speed property could be verified.

## Part size and joints

- **Part Size** unlocks 2× through 5× in order for each part type. Use the Part Size slider in the editor's part action menu to choose an unlocked size. The selected size is saved on each part. Dimensions scale linearly, solar output and radiator cooling scale with area, and mass, storage, and lab throughput scale with volume. Crew capacity stays fixed.
- **Joint Stiffness** reduces flex at the attachment to the parent part. **Joint Strength** is a separate upgrade that raises the load required to break the attachment.

Each size has independent performance research. Select the sized part in the editor to see its own levels and prices. Earlier career research carries forward at 1×, and installed parts retain their saved upgrades. Research costs use the selected size's original stats where applicable. Dry Mass research removes 10% of the remaining mass per level by default and has 20 levels.

## Experiment research

Select a part with a stock science experiment in the editor to research **Experiment Yield** or **Lab Data Yield** for that size. Experiment Yield increases the science data in newly generated reports, subject to the usual science cap and transmission fraction. Lab Data Yield increases the value of a new report when sent to a lab. Research applies when the experiment generates the report.

## Flight Research Office

In career mode, the KR&D research window shows your current research ceiling and the next milestone. Select a part and upgrade to see the requirements for its next level. Research starts at Level 3. Orbit the Mun or Minmus for Level 5, land on both for Level 7, orbit a world beyond the Kerbin system for Level 8, land on one for Level 9, and land on a second distinct distant world to clear the mission locks. Upgrade-specific hard caps still apply.

Specialist missions can raise selected upgrade ceilings early. Part qualifications apply to the named part at every size. One-time challenges are rotating career contracts from the **KR&D Flight Research Office** in Mission Control. Accept a challenge before flying it. After completion, claim the stated free next level in the selected upgrade's research details. The reward applies to an eligible part and size, subject to the challenge's cap allowance and the upgrade's hard cap. Existing earned rewards carry forward.

Selected specialist missions can also appear as paid contracts. Their KR&D research unlocks and all part qualifications still count without accepting a contract. Previously purchased levels remain applied.

This preview ships 33 missions. Rules and descriptions are in `GameData/KRnD/Configs/ResearchProgression.cfg`. The catalog includes a starter selection of the planned mission series. It uses stock progress records where available. Detailed mission evidence is recorded from this build onward.

## Requirements

- Kerbal Space Program 1.12.x
- Module Manager
- ClickThroughBlocker
- ToolbarController
- SpaceTuxLibrary (`KSP_Log.dll`)

No KSP assemblies are distributed with this repository.

RemoteTech, SCANsat, and RealChute are optional. When installed, ModuleManager enables only their applicable definitions; KRnD retains normal stock behavior with any or all of them absent. The compatibility layer was audited against RemoteTech 1.9.12, SCANsat 21.1.0, and RealChute 1.4.9.5.

## Configuration and extensions

- [Upgrade architecture](docs/UPGRADE_ARCHITECTURE.md)
- [Configuration reference](docs/UPGRADE_CONFIG_REFERENCE.md)
- [Audit and migration notes](docs/UPGRADE_AUDIT.md)
- [Manual and automated test matrix](docs/TEST_MATRIX.md)
- [Optional-mod API audit](docs/MOD_COMPATIBILITY_AUDIT.md)
- [Optional-mod architecture](docs/MOD_COMPATIBILITY_ARCHITECTURE.md)
- [Optional-mod test matrix](docs/MOD_COMPATIBILITY_TEST_MATRIX.md)

`KRND_UPGRADE` nodes control names, categories, science costs, improvement rates, directions, caps, formats, ordering, and enablement. ModuleManager may patch the supplied definitions. New definitions appear in the GUI automatically when their registered adapter applies to the selected part.

RemoteTech reuses Antenna Range, Transmission Rate, and Transmission Power Efficiency and adds operating efficiency, dish beam width, and deployment strength. SCANsat adds field of view, power efficiency, and one combined altitude-envelope category. RealChute reuses Low-Pressure Deployment and Parachute Deployment Rate. RealChute heat, drag, and spare capacity are intentionally omitted because the installed API exposed only shared material/geometry data or current remaining inventory, not safe independent hardware properties.

## Save compatibility

Back up a career save before first loading it with a development build. Legacy scenario values and the fifteen legacy `KRnDModule` integer fields are migrated into human-readable `UPGRADE { id; level; }` nodes. Unknown IDs are retained so temporarily missing definitions do not erase research.

KRnD deliberately keeps two copies of upgrade levels. The scenario store is the latest researched model used by the catalog, editor, and newly launched equipment. Every placed `KRnDModule` stores the levels that particular part launched with, so existing vessels do not silently acquire later research. Prelaunch vessels and parts explicitly flagged with `upgradeToLatest` retain the original latest-model behavior.

## Installation and deployment

Install or update by merging the repository's `GameData/KRnD` directory into KSP's `GameData/KRnD`, then place the compiled `KRnD.dll` in `GameData/KRnD/Plugins`. Install ZIPs already include the DLL at that path. [GitHub releases](https://github.com/Kyouryoku8/KRnDExpanded/releases) Preserve unrelated user-created config files. RemoteTech, SCANsat, and RealChute files are never replaced by KRnD.

Before replacing a development installation, back up only the existing `GameData/KRnD` directory to a timestamped directory outside `GameData`; a whole-game backup is not required. Keeping backup DLLs outside `GameData` prevents KSP from loading duplicate assemblies.

## Building

The project still targets .NET Framework 4.7.2 and uses the repository's existing references. Set `KSPDIR` to the KSP installation root before building, for example in PowerShell:

```powershell
$env:KSPDIR = 'C:\Games\Kerbal Space Program'
msbuild .\KRnD.sln /p:Configuration=Release
```

The expected referenced files are under:

- `%KSPDIR%\KSP_x64_Data\Managed`
- `%KSPDIR%\GameData\000_ClickThroughBlocker\Plugins`
- `%KSPDIR%\GameData\001_ToolbarControl\Plugins`
- `%KSPDIR%\GameData\SpaceTuxLibrary\Plugins`

Optional-mod adapters use reflection, so RemoteTech, SCANsat, and RealChute DLLs are inspected by validation tests but are not compile-time project references. The refactor has been compiled locally against KSP 1.12.5 build 3190 and the installed dependency DLLs. The available Framework MSBuild lacks the .NET 4.7.2 targeting pack and falls back to the ToolsVersion 4 toolset, so it emits targeting-pack and processor-architecture warnings even though compilation completes. In-game verification remains recommended before distribution.

## License

Licensed under [CC BY-NC-SA 4.0](https://creativecommons.org/licenses/by-nc-sa/4.0).
