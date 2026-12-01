# Changelog

## Unreleased

- Added optional, reflection-based RemoteTech 1.9.12, SCANsat 21.1.0, and RealChute 1.4.9.5 compatibility without compile-time mod dependencies.
- Reused stable generic IDs for RemoteTech range/transmission and RealChute pressure/deployment-time research.
- Added RemoteTech operating efficiency, dish beam width, and MaxQ deployment strength definitions.
- Added SCANsat field-of-view, ElectricCharge efficiency, and combined altitude-envelope definitions.
- Kept RealChute heat, drag, and spare capacity unsupported after the API audit found only shared material/geometry values or current inventory.
- Added conditional ModuleManager definitions, installed-API validation, compatibility math tests, audit/architecture documentation, and an in-game test matrix.

- Added a central validated upgrade registry and public adapter extension interface.
- Replaced per-category global research storage with stable, case-insensitive upgrade-level dictionaries while retaining all legacy accessors and persistent fields.
- Added readable `UPGRADE` save nodes, legacy migration, and preservation of unknown IDs.
- Replaced mutable preview application and hard-coded GUI switches with registry-generated, category-grouped previews and a single purchase path.
- Added deterministic scalar, curve, resource, resource-ratio, and multi-module prefab snapshots so refreshes calculate from original values.
- Migrated the fifteen existing categories to stock adapters and clarified their display labels without changing their save IDs.
- Added 37 stock definitions. Wheel Safe Speed is disabled pending a safe stock field.
- Added caps for power use, heat production, cost, lift, gimbals, communications, and other balance-sensitive categories.
- Added configuration, architecture, audit, migration, and test documentation plus pure progression and catalog validation tests.

Historical releases remain documented in `ChangeLog.txt`.
