# Changelog

## Unreleased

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
