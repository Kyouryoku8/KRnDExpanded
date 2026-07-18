# KRnD: Kerbal Research & Development

KRnD is a Kerbal Space Program 1.12.x mod that lets career players spend science to improve unlocked parts. This fork uses a configuration-driven registry: upgrade balance and presentation live in `GameData/KRnD/Configs/StockUpgrades.cfg`, while small adapters bind stable upgrade IDs to stock KSP fields.

The stock catalog contains the original KRnD research categories plus 37 additional categories for propulsion, command, communications, science, resource processing, thermal systems, aerodynamics, parachutes, wheels, structures, costs, staging, and fairings. Wheel Safe Speed is included but disabled because no independent, reliable KSP 1.12 per-wheel damage-speed property could be verified.

## Requirements

- Kerbal Space Program 1.12.x
- Module Manager
- ClickThroughBlocker
- ToolbarController
- SpaceTuxLibrary (`KSP_Log.dll`)

No KSP assemblies are distributed with this repository.

## Configuration and extensions

- [Upgrade architecture](docs/UPGRADE_ARCHITECTURE.md)
- [Configuration reference](docs/UPGRADE_CONFIG_REFERENCE.md)
- [Audit and migration notes](docs/UPGRADE_AUDIT.md)
- [Manual and automated test matrix](docs/TEST_MATRIX.md)

`KRND_UPGRADE` nodes control names, categories, science costs, improvement rates, directions, caps, formats, ordering, and enablement. ModuleManager may patch the supplied definitions. New definitions appear in the GUI automatically when their registered adapter applies to the selected part.

This change is stock-only. It does not add RemoteTech, Kerbalism, Near Future, SCANsat, RealFuels, or other third-party adapters. Existing blacklist behavior and the legacy fission-generator path are retained for save/source compatibility.

## Save compatibility

Back up a career save before first loading it with a development build. Legacy scenario values and the fifteen legacy `KRnDModule` integer fields are migrated into human-readable `UPGRADE { id; level; }` nodes. Unknown IDs are retained so temporarily missing definitions do not erase research.

KRnD deliberately keeps two copies of upgrade levels. The scenario store is the latest researched model used by the catalog, editor, and newly launched equipment. Every placed `KRnDModule` stores the levels that particular part launched with, so existing vessels do not silently acquire later research. Prelaunch vessels and parts explicitly flagged with `upgradeToLatest` retain the original latest-model behavior.

## Building

The project still targets .NET Framework 4.7.2 and uses the repository's existing references. Set `KSPDIR` to the KSP installation root before building, for example in PowerShell:

```powershell
$env:KSPDIR = 'C:\Games\Kerbal Space Program'
msbuild .\KRnD.sln /p:Configuration=Debug
```

The expected referenced files are under:

- `%KSPDIR%\KSP_x64_Data\Managed`
- `%KSPDIR%\GameData\000_ClickThroughBlocker\Plugins`
- `%KSPDIR%\GameData\001_ToolbarControl\Plugins`
- `%KSPDIR%\GameData\SpaceTuxLibrary\Plugins`

The refactor has been compiled locally against KSP 1.12.5 build 3190 and the installed dependency DLLs. The available Framework MSBuild lacks the .NET 4.7.2 targeting pack and falls back to the ToolsVersion 4 toolset, so it emits targeting-pack and processor-architecture warnings even though both Debug and Release compilation complete. A release build with the intended Visual Studio/.NET 4.7.2 toolchain and in-game testing are still recommended before distribution.

## License

Licensed under [CC BY-NC-SA 4.0](https://creativecommons.org/licenses/by-nc-sa/4.0).
