# 06 — Mechanics Specification: Dynamic Frontlines, Movement, AI & Structure Conversions

*Last Updated: 2026-12-28*

## 1. Finalized Structure Conversion Properties (7 Composable Flags)
Every building has two distinct bitmasks:
- `EligibleConversions`: What the building's physical architecture makes it viable to convert into (a single building may carry multiple eligible properties).
- `ActiveConversions`: Starts as **`None` at game start** — none of these facilities exist pre-built; they must be converted/set up during play.

| Property | Role & Gameplay Intent | Typical Eligible Archetypes |
| :--- | :--- | :--- |
| `SniperOverlook` | Elevated observation/sniping/ATGM firing position | Corner Mansard, Corner Limestone, Glass Office, Gothic Church, Civic Hall, Panel Block |
| `AmmoLogisticsDepot` | Forward munitions & supply stockpile | Supermarket, Warehouses, Airbase Hangars |
| `ForwardCommandPost` | Local tactical HQ / FOB rally & coordination node | Civic Hall, Glass Office, Solar Apartment, Supermarket, Military Bunkers |
| `ReinforceableShelter` | Can be fortified/shored up to reduce incoming artillery fragmentation casualties | Corner Mansard, Corner Limestone, Panel Block, Civic Hall, Brick Rowhouses, Bunkers |
| `CommsAndEwRelay` | Setup radio repeaters / EW / counter-drone relay extending communications range | Gothic Church (spire), Civic Hall (cupola), Glass Office, Solar Apartment |
| `VehicleConcealmentBay` | Covered bay, hangar, or enclosed courtyard providing recon cover for vehicles | Supermarket (loading bay), Corner Mansard/Limestone (courtyards), Airbase Hangars |
| `FieldMedicalCamp` | Ground-floor field triage & infantry recovery camp | Civic Hall, Gothic Church, Supermarket, Corner Mansard |

*(Removed/deferred per owner decision: rooftop drone pads, rooftop solar microgrids, and civilian sensitivity penalties.)*

## 2. Dynamic Combat Line & Hourly Game Clock
- **Game Clock**: Starts at **Day 1, 06:00 (`T+0h`)** displaying hour-level granularity (`HH:00`), with selectable simulation speeds (`Pause`, `1x`, `4x`, `10x`, `24x`).
- **Time 0 Border State**: Territorial control starts strictly at each nation's outer map edge (`Valdoria` on West edge, `Korsenia` on East edge); the interior starts neutral/unclaimed.
- **Dynamic Border Expansion**: `TerritoryControlGrid` (`160 × 100` cells = 200 m resolution) updates continuously as units advance, uploaded live to `terrain.gdshader` (`control_tex`) so territory washes and the glowing combat front line expand across the map in real time until the two armies clash.

## 3. Unit, Formation-Size & Terrain Movement Speeds
Effective march speed (`km/h`) = `BaseUnitSpeed × FormationSizeFactor × TerrainSurfaceMultiplier`:
- **Base Speeds**: Infantry (`6 km/h`), Artillery (`40 km/h`), Tank (`48 km/h`), IFV (`58 km/h`).
- **Formation Size Penalty**: Larger battalions move slower (`1 / (1 + 0.0082 * max(0, unitCount - 24))`), e.g. 24-unit vanguard = `1.00x`, 72-unit battalion = `0.72x`, 112-unit heavy battalion = `0.58x`.
- **Terrain / Infrastructure Multipliers**: Rail (`1.30x`), Highway (`1.00x`), Bridge (`0.85x`), Main Road (`0.82x`), Urban Street (`0.72x` / infantry `0.90x`), Open Plains (`0.55x` / infantry `0.75x`), Highlands (`0.38x`), Dense Forest (`0.30x` / infantry `0.58x`), Non-Bridge River Ford (`0.14x`).

## 4. Basic Advance AI & Hierarchical Information Expansion
- **AI**: Both armies start at opposite theater edges and advance toward the nearest enemy formation (funneling naturally toward roads, rails, and river bridges), halting at combat standoff distance along the dynamic frontline.
- **Hierarchy Inspection**: Clicking any unit/marker (Levels A–E) expands its full command chain (`Nation → Division → Brigade → Battalion → Company → Platoon → Unit`) with live speed breakdown; clicking any building (Levels D–E) expands its full geographic chain (`Nation → Settlement → District → Block → Structure`) plus active vs. eligible conversions.
