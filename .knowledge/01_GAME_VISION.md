# 01 — Echelon: Game Vision & Premise

*Last Updated: 2026-12-28*

## Core Premise
**Echelon** is a modern all-out warfare strategy/wargame where the player commands an entire national military across seamlessly connected strategic, operational, and tactical zoom layers.

- **Era & Tech**: Modern warfare grounded in **2020s military technology** (real-world-inspired equipment, doctrine, force structures, and capabilities).
- **World & Scale**:
  - Countries and their military tech/equipment are based on **real-life data**.
  - Maps and national borders are **fictional**.
  - **Initial Target Scope**: **2 small countries**, each roughly the size of **Liechtenstein** (~160 km², ~25 km × 12 km each).
  - **Long-Term Ambition**: Scale up to continental/regional theaters (up to the scale of **all of Europe** at maximum zoom-out).
- **Camera & Perspective**:
  - **Orthographic 3D** presenting an **isometric view**.
  - **No camera rotation** for the first build (intentional scope reduction for readability, assets, and map authoring).
- **Development Philosophy**:
  - **Strictly AI-agent-only** codebase and asset production. The owner directs vision, design, gameplay feel, and milestones without reading or writing code.

---

## The 5-Tier Zoom Hierarchy (Levels A → E)

The defining pillar of **Echelon** is zooming smoothly from a geopolitical war-room atlas down to individual tanks, artillery, infantry, trenches, and tactical buildings.

| Level | Scale / Scope | Map & World Features Visible | Military Entities Visible | Animations |
| :--- | :--- | :--- | :--- | :--- |
| **Level A** *(Highest)* | Regional / National Atlas (2 Liechtenstein-sized nations initially; eventually up to all of Europe) | Atlas-style political/strategic map, country borders, major terrain contours, markers for key cities, command centers, major hubs | High-level **Divisions** and major command markers | **None** |
| **Level B** | Sub-regional / Provincial | Smaller towns and villages begin to appear alongside major cities | Divisions begin breaking down to show **Brigades** | **None** |
| **Level C** *(Last Strategic Layer)* | Operational / Municipal | City districts, key infrastructure (bridges, highways, rail, power corridors), key military installations (airfields, supply camps, depots) | Subordinate operational formations & installations | **None** |
| **Level D** *(First Active Operational/Tactical Layer)* | Local Sector / Corridor | Road networks and individual buildings are rendered | **Large tank columns** and **infantry unit clusters** moving along terrain/roads | **Limited** (movement, coarse indicators) |
| **Level E** *(Lowest Target Zoom)* | Tactical Battlefield | Individual buildings with tactical features/metadata (e.g., sniper-nest viability, ammo depot suitability, forward operating base / FOB potential), **trenches**, fortifications, local terrain cover | **Individual tanks, artillery pieces, infantry units/squads** | **Full** (projectiles fired, impacts, unit destruction/casualties, tactical combat visuals) |

---

## Immediate Milestone Goal (Step 2 — Pre-Alpha POC Skeleton)
Before implementing deep combat mechanics, AI, economy, or full tech trees, the **Pre-Alpha POC** proves the core technical backbone:
1. Smoothly rendering and navigating **Levels A through E** across a fictional 2-country Liechtenstein-scale map (~30 km × 20 km).
2. Establishing 64-bit world coordinate precision, viewport chunk streaming, procedural-with-overrides map detail, and hierarchical entity representation (`Division → Brigade → Column/Cluster → Individual Unit`).
3. Validating 60 FPS performance, memory budget, automated headless testing, and multimodal screenshot verification.
