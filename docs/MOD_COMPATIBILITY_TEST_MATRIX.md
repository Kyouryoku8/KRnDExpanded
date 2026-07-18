# Mod Compatibility Test Matrix

## Automated/static verification

| Test | Coverage | Expected result |
| --- | --- | --- |
| `Validate-ModCompatibilityApi.ps1` | Installed assemblies, 34 audited members, six conditional definitions, all five representative module names, prohibited RealChute targets absent from adapter code | Pass |
| `ModCompatibilityMathTests` | inverse RealChute duration, duration floor, SCANsat first-level/capped envelope, zero minimum, dish-angle cosine | Pass |
| `Validate-StockCatalog.ps1` | original 52 definitions/IDs and project source inclusion | Pass |
| `Validate-StockApi.ps1` | stock KSP member surface and representative stock parts | Pass |
| `UpgradeMathTests` | progression, science cost, direction, caps, finite clamping | Pass |
| `PersistenceAndConfigTests` | definition parsing, legacy/new persistence, unknown-ID retention, scenario/per-part separation | Pass |
| Debug and Release builds | KSP 1.12.5 and installed required dependency assemblies | Compiler exit 0 and `KRnD.dll` exists |

Automated tests do not launch Unity or KSP. The following in-game checks remain manual and must not be reported as performed until a player completes them.

## RemoteTech manual matrix

Use at least `RTShortAntenna1`/`RTLongAntenna2` (omni), `RTShortDish1`/`RTGigaDish1` (dish), one deployable antenna, a science-transmitting antenna, and any available part containing multiple RemoteTech antenna modules.

| Upgrade | Verify |
| --- | --- |
| Antenna Range | One generic button; only existing positive omni/dish ranges increase; type, target, relay behavior, packet settings unchanged. |
| Transmission Rate | Packet interval decreases; size and resource cost unchanged; `size / interval` matches preview after scene/load refresh. |
| Transmission Power Efficiency | Packet cost decreases; size and interval unchanged; throughput is unchanged. |
| Antenna Operating Efficiency | Active operating EC rate decreases; range and transmitter packet cost remain unchanged; passive/no-cost modules hide it. |
| Dish Beam Width | Dish only; angle/cached cone change; range/target unchanged; omnis hide it. |
| Antenna Deployment Strength | Positive-`MaxQ` deployables only; MaxQ increases within cap; crash tolerance, temperature, and animation unchanged. |

For each, repeat refresh/load twice and compare against `base * configured multiplier` to prove no compounding. Save/reload one launched vessel and confirm its per-part level remains the launch level while a newly placed part uses latest research.

## SCANsat manual matrix

Use `SCANsat_Scanner` (low resolution), `SCANsat_Scanner2` or a SAR/recon part (high resolution), a `ModuleSCANresourceScanner`, and a part with multiple `SCANsat` modules if installed patches provide one.

| Upgrade | Verify |
| --- | --- |
| Scanner Field of View | Each module's FOV increases independently within 30 degrees/2x; sensor type and map/resource capability are unchanged. |
| Scanner Power Efficiency | Only positive ElectricCharge input rates decrease; FOV, sensor type, and altitude fields remain unchanged; no-EC scanner hides it. |
| Scanner Altitude Envelope | Approximately 5% lower minimum and 10% higher maximum at first level; best unchanged; `0 <= min <= best <= max`. |

Confirm GUI previews match applied values and modules with different original values remain independent through editor refresh, launch, and reload.

## RealChute manual matrix

Use `RC_cone` or `RC_radial` (single canopy), `RC_cone_double` (multi-chute), a drogue configuration, and a main-chute configuration.

| Upgrade | Verify |
| --- | --- |
| Low-Pressure Deployment | Every chute's `minPressure` is 10% lower at first level and remains positive; deployment altitude/mode is unchanged. |
| Parachute Deployment Rate | Every pre/full deployment duration becomes `base / multiplier`; pressure, diameter, material, state, and drag behavior are unchanged. |
| Heat Strength | Intentionally absent; shared material threshold is unsafe per part. |
| Parachute Drag | Intentionally absent; safe independent drag hardware field was not found. |
| Spare Chute Capacity | Intentionally absent; only current remaining inventory was found. |

## General manual checklist

For every implemented category verify applicability/hidden state, level zero, first level, current/next value and unit, science cost, one-time science deduction, cap/maximum level, persistence, symmetry, editor/catalog refresh, loaded flight, multiple modules, and finite values. Launch once with each optional mod removed individually and once with all three removed; KRnD and all stock categories must continue loading without optional-mod errors.
