using Echelon.Core.World;

namespace Echelon.Core.Map;

/// <summary>
/// Deterministically generates the fictional 2-country Liechtenstein-scale theater (Valdoria vs Korsenia)
/// and streams Level D/E micro-chunks (streets, buildings with tactical traits, trenches, cover).
/// </summary>
public static class TheaterGenerator
{
    public const ulong DefaultTheaterSeed = 20261228UL;

    public static TheaterMap CreateDefaultTheater(ulong seed = DefaultTheaterSeed)
    {
        var bounds = new WorldBounds(0.0, TheaterMap.TheaterWidthMeters, 0.0, TheaterMap.TheaterDepthMeters);

        // Build border line & river down the contested Vorn Valley
        var borderLine = new List<WorldPos2D>();
        var riverPoints = new List<WorldPos2D>();
        var tempMap = new TheaterMap(seed, bounds, Array.Empty<CountryDefinition>(), Array.Empty<Settlement>(),
            Array.Empty<CityDistrict>(), Array.Empty<MilitaryInstallation>(), Array.Empty<RoadPolyline>(),
            Array.Empty<RiverPolyline>(), Array.Empty<WorldPos2D>(), WorldPos2D.Zero);

        const int borderSamples = 64;
        for (int i = 0; i <= borderSamples; i++)
        {
            double z = bounds.MinZ + (bounds.Depth * i / borderSamples);
            double bx = tempMap.GetBorderX(z);
            borderLine.Add(new WorldPos2D(bx, z));
            riverPoints.Add(new WorldPos2D(bx + Math.Sin(i * 0.45) * 45.0, z));
        }

        // Country polygons (~165 km^2 each, Liechtenstein scale)
        var valdoriaPoly = new List<WorldPos2D>
        {
            new(2_200, 1_800),
            new(tempMap.GetBorderX(1_800), 1_800)
        };
        for (int i = 6; i <= borderSamples - 6; i++)
            valdoriaPoly.Add(borderLine[i]);
        valdoriaPoly.Add(new WorldPos2D(tempMap.GetBorderX(18_200), 18_200));
        valdoriaPoly.Add(new WorldPos2D(2_200, 18_200));

        var korseniaPoly = new List<WorldPos2D>
        {
            new(tempMap.GetBorderX(1_800), 1_800),
            new(29_800, 1_800),
            new(29_800, 18_200),
            new(tempMap.GetBorderX(18_200), 18_200)
        };
        for (int i = borderSamples - 6; i >= 6; i--)
            korseniaPoly.Add(borderLine[i]);

        var countries = new List<CountryDefinition>
        {
            new(FactionId.Valdoria, "Republic of Valdoria", "VLD",
                "2020s NATO-style combined arms (Leopard 2A7 / CV90 / PzH 2000 class)",
                new WorldPos2D(8_600, 9_800), valdoriaPoly),
            new(FactionId.Korsenia, "Korsenian Federation", "KRS",
                "2020s modernized mechanized doctrine (T-90M / BMP-3 / 2S19M2 class)",
                new WorldPos2D(23_400, 10_200), korseniaPoly)
        };

        // Settlements: 4 Major Cities (Level A), 12 Towns & Villages (Level B)
        // Notably: Brückenfeld (Valdoria) and Vornograd (Korsenia) sit directly across the central bridge flashpoint!
        double flashZ = 10_000.0;
        double flashBorderX = tempMap.GetBorderX(flashZ);
        var primaryFlashpoint = new WorldPos2D(flashBorderX, flashZ);

        var settlements = new List<Settlement>
        {
            // Valdoria Major Cities (Level A)
            new("vld_alderburg", "Alderburg", FactionId.Valdoria, SettlementTier.MajorCity, new(7_200, 8_400), 1_450, 42_000),
            new("vld_vesten", "Vesten", FactionId.Valdoria, SettlementTier.MajorCity, new(10_800, 14_200), 1_100, 24_500),
            // Korsenia Major Cities (Level A)
            new("krs_krasnovik", "Krasnovik", FactionId.Korsenia, SettlementTier.MajorCity, new(24_800, 11_400), 1_500, 46_000),
            new("krs_ostrava", "Ostrava-East", FactionId.Korsenia, SettlementTier.MajorCity, new(21_200, 5_600), 1_150, 27_000),

            // Valdoria Towns & Villages (Level B)
            new("vld_bruckenfeld", "Bruckenfeld", FactionId.Valdoria, SettlementTier.Town, new(flashBorderX - 520, flashZ - 60), 540, 6_800),
            new("vld_nordtal", "Nordtal", FactionId.Valdoria, SettlementTier.Town, new(11_600, 4_600), 580, 7_400),
            new("vld_steinbach", "Steinbach", FactionId.Valdoria, SettlementTier.Village, new(13_800, 6_800), 360, 2_100),
            new("vld_talheim", "Talheim", FactionId.Valdoria, SettlementTier.Village, new(6_400, 14_800), 340, 1_900),
            new("vld_grenchen", "Grenchen", FactionId.Valdoria, SettlementTier.Village, new(13_900, 13_400), 380, 2_500),
            new("vld_hochwald", "Hochwald", FactionId.Valdoria, SettlementTier.Village, new(5_600, 4_400), 330, 1_400),

            // Korsenia Towns & Villages (Level B)
            new("krs_vornograd", "Vornograd", FactionId.Korsenia, SettlementTier.Town, new(flashBorderX + 540, flashZ + 80), 560, 7_200),
            new("krs_zelenka", "Zelenka", FactionId.Korsenia, SettlementTier.Town, new(20_400, 15_200), 590, 8_100),
            new("krs_berozova", "Berozova", FactionId.Korsenia, SettlementTier.Village, new(18_400, 7_100), 370, 2_300),
            new("krs_dolina", "Dolina", FactionId.Korsenia, SettlementTier.Village, new(18_200, 13_300), 360, 2_000),
            new("krs_sokolov", "Sokolov", FactionId.Korsenia, SettlementTier.Village, new(26_200, 5_200), 350, 1_750),
            new("krs_kamenka", "Kamenka", FactionId.Korsenia, SettlementTier.Village, new(26_400, 16_000), 340, 1_600),
        };

        // City Districts (Level C)
        var districts = new List<CityDistrict>();
        foreach (var s in settlements)
        {
            if (s.Tier == SettlementTier.Village) continue;

            double r = s.RadiusMeters * 0.42;
            if (s.Tier == SettlementTier.MajorCity)
            {
                districts.Add(new($"{s.Id}_gov", $"{s.Name} Center", s.Id, s.Owner, DistrictKind.Government, s.Center, r * 0.9));
                districts.Add(new($"{s.Id}_com", $"{s.Name} Commercial", s.Id, s.Owner, DistrictKind.Commercial, s.Center.Offset(r * 1.1, -r * 0.4), r));
                districts.Add(new($"{s.Id}_ind", $"{s.Name} Industrial", s.Id, s.Owner, DistrictKind.Industrial, s.Center.Offset(-r * 0.9, r * 0.9), r * 1.05));
                districts.Add(new($"{s.Id}_res", $"{s.Name} North", s.Id, s.Owner, DistrictKind.Residential, s.Center.Offset(-r * 0.5, -r * 1.05), r));
            }
            else // Town
            {
                districts.Add(new($"{s.Id}_ctr", $"{s.Name} Core", s.Id, s.Owner, DistrictKind.Commercial, s.Center, r * 1.1));
                districts.Add(new($"{s.Id}_ind", $"{s.Name} Rail/Depot", s.Id, s.Owner, DistrictKind.Industrial,
                    s.Center.Offset(s.Owner == FactionId.Valdoria ? -r * 1.15 : r * 1.15, r * 0.35), r * 0.9));
            }
        }

        // Military Installations (Command Centers = Level A, Airfields/Supply Camps/Depots = Level C)
        var installations = new List<MilitaryInstallation>
        {
            // Valdoria
            new("vld_hq", "Valdoria Central HQ", FactionId.Valdoria, InstallationKind.CommandCenter, new(6_100, 8_900), 220, 0.0),
            new("vld_afb", "Alderburg Airbase", FactionId.Valdoria, InstallationKind.Airfield, new(8_900, 6_200), 520, 0.25),
            new("vld_sup1", "West Vorn Supply Camp", FactionId.Valdoria, InstallationKind.SupplyCamp, new(flashBorderX - 1_050, flashZ - 320), 260, 0.0),
            new("vld_dep1", "Vesten Ammo Depot", FactionId.Valdoria, InstallationKind.LogisticsDepot, new(12_200, 12_900), 220, 0.0),

            // Korsenia
            new("krs_hq", "Korsenia High Command", FactionId.Korsenia, InstallationKind.CommandCenter, new(26_000, 11_000), 220, 0.0),
            new("krs_afb", "Krasnovik Airbase", FactionId.Korsenia, InstallationKind.Airfield, new(23_100, 13_800), 520, -0.2),
            new("krs_sup1", "East Vorn Supply Camp", FactionId.Korsenia, InstallationKind.SupplyCamp, new(flashBorderX + 1_080, flashZ + 320), 260, 0.0),
            new("krs_dep1", "Ostrava Logistics Depot", FactionId.Korsenia, InstallationKind.LogisticsDepot, new(19_800, 7_400), 220, 0.0),
        };

        // Primary Highway Network (Level C & D)
        var roads = new List<RoadPolyline>
        {
            // Main East-West Strategic Corridor crossing Vorn River right at the Primary Flashpoint!
            new("hwy_e1", "Highway E-1 (Vorn Crossing)", true, 16.0, new WorldPos2D[]
            {
                new(7_200, 8_400),
                new(11_400, 9_100),
                new(flashBorderX - 520, flashZ - 60),
                new(flashBorderX, flashZ),
                new(flashBorderX + 540, flashZ + 80),
                new(20_600, 10_700),
                new(24_800, 11_400)
            }),
            // Valdoria North-South Spine
            new("hwy_v1", "Valdoria Spine V-1", true, 14.0, new WorldPos2D[]
            {
                new(11_600, 4_600),
                new(8_900, 6_200),
                new(7_200, 8_400),
                new(10_800, 14_200)
            }),
            // Korsenia North-South Spine
            new("hwy_k1", "Korsenia Spine K-1", true, 14.0, new WorldPos2D[]
            {
                new(21_200, 5_600),
                new(24_800, 11_400),
                new(23_100, 13_800),
                new(20_400, 15_200)
            }),
            // Northern Crossing
            new("rd_north", "Northern Valley Road", false, 10.0, new WorldPos2D[]
            {
                new(11_600, 4_600),
                new(13_800, 6_800),
                new(tempMap.GetBorderX(6_950), 6_950),
                new(18_400, 7_100),
                new(21_200, 5_600)
            }),
            // Southern Crossing
            new("rd_south", "Southern Valley Road", false, 10.0, new WorldPos2D[]
            {
                new(10_800, 14_200),
                new(13_900, 13_400),
                new(tempMap.GetBorderX(13_350), 13_350),
                new(18_200, 13_300),
                new(20_400, 15_200)
            })
        };

        var rivers = new List<RiverPolyline>
        {
            new("river_vorn", "Vorn River", 95.0, riverPoints)
        };

        return new TheaterMap(seed, bounds, countries, settlements, districts, installations, roads, rivers, borderLine, primaryFlashpoint);
    }

    /// <summary>
    /// Deterministically generates Level D/E micro-detail for a single 256 m x 256 m chunk.
    /// </summary>
    public static ChunkData GenerateChunk(TheaterMap map, ChunkCoord coord)
    {
        var chunkBounds = coord.ToWorldBounds(TheaterMap.ChunkSizeMeters);
        var buildings = new List<BuildingInstance>();
        var trenches = new List<TrenchSegment>();
        var localRoads = new List<LocalRoadSegment>();
        var trees = new List<TreeCluster>();

        if (!map.Bounds.Intersects(chunkBounds))
            return new ChunkData(coord, chunkBounds, buildings, trenches, localRoads, trees);

        ulong chunkSeed = DeterministicHash.Combine(map.Seed, coord.X, coord.Z, 0xC404CE11UL);
        var rng = new DeterministicRng(chunkSeed);

        var chunkCenter = chunkBounds.Center;
        double borderXAtChunk = map.GetBorderX(chunkCenter.Z);
        double distToRiver = Math.Abs(chunkCenter.X - borderXAtChunk);

        // 1. Check nearby settlements/districts/installations
        Settlement? nearestSettlement = null;
        double nearestSettlementDist = double.MaxValue;
        foreach (var s in map.Settlements)
        {
            double d = s.Center.DistanceTo(chunkCenter);
            if (d < nearestSettlementDist)
            {
                nearestSettlementDist = d;
                nearestSettlement = s;
            }
        }

        MilitaryInstallation? nearestInstall = null;
        double nearestInstallDist = double.MaxValue;
        foreach (var inst in map.Installations)
        {
            double d = inst.Position.DistanceTo(chunkCenter);
            if (d < nearestInstallDist)
            {
                nearestInstallDist = d;
                nearestInstall = inst;
            }
        }

        bool insideUrban = nearestSettlement != null && nearestSettlementDist < nearestSettlement.RadiusMeters + 160.0;
        bool insideInstall = nearestInstall != null && nearestInstallDist < nearestInstall.RadiusMeters + 120.0;
        ulong nextId = (chunkSeed & 0xFFFF_FFFF_0000_0000UL);

        // 2. Urban Street Grid & Individual Buildings (with Sniper Nest / Ammo Depot / FOB traits!)
        if (insideUrban && nearestSettlement != null)
        {
            // Local street cross-grid every 64m inside urban chunks
            const double blockStep = 64.0;
            for (int gx = 0; gx < 4; gx++)
            {
                double sx = chunkBounds.MinX + gx * blockStep;
                if (Math.Abs(sx - map.GetBorderX(chunkCenter.Z)) > 75.0)
                    localRoads.Add(new LocalRoadSegment(new(sx, chunkBounds.MinZ), new(sx, chunkBounds.MaxZ), 7.0f));
            }
            for (int gz = 0; gz < 4; gz++)
            {
                double sz = chunkBounds.MinZ + gz * blockStep;
                localRoads.Add(new LocalRoadSegment(new(chunkBounds.MinX, sz), new(chunkBounds.MaxX, sz), 7.0f));
            }

            // Place buildings inside each 64m city block (avoiding river channel)
            for (int bx = 0; bx < 4; bx++)
            {
                for (int bz = 0; bz < 4; bz++)
                {
                    double blockOriginX = chunkBounds.MinX + bx * blockStep;
                    double blockOriginZ = chunkBounds.MinZ + bz * blockStep;

                    // 2 to 4 buildings per urban block depending on distance to city core
                    double normDist = nearestSettlementDist / Math.Max(200.0, nearestSettlement.RadiusMeters);
                    int count = normDist < 0.5 ? 3 : 2;
                    for (int k = 0; k < count; k++)
                    {
                        double px = blockOriginX + 12.0 + rng.NextRange(0.0, blockStep - 24.0);
                        double pz = blockOriginZ + 12.0 + rng.NextRange(0.0, blockStep - 24.0);
                        var pos = new WorldPos2D(px, pz);

                        if (pos.DistanceTo(nearestSettlement.Center) > nearestSettlement.RadiusMeters)
                            continue;
                        double distToBorder = Math.Abs(pos.X - map.GetBorderX(pos.Z));
                        if (distToBorder < 85.0)
                            continue; // Don't place buildings inside river
                        if (Math.Abs(distToBorder - 175.0) < 26.0 || Math.Abs(distToBorder - 340.0) < 26.0)
                            continue; // Keep defensive trench belts clear of buildings

                        // Pick building type & tactical traits
                        double roll = rng.NextDouble();
                        BuildingKind kind;
                        float w, d, h;
                        BuildingTacticalTrait traits = BuildingTacticalTrait.None;

                        if (normDist < 0.45 && roll < 0.24)
                        {
                            kind = BuildingKind.HighRise;
                            w = (float)rng.NextRange(14.0, 22.0);
                            d = (float)rng.NextRange(14.0, 22.0);
                            h = (float)rng.NextRange(18.0, 32.0);
                            traits |= BuildingTacticalTrait.SniperNest; // Tall overlook -> strong sniper viability
                        }
                        else if (roll < 0.44)
                        {
                            kind = BuildingKind.Warehouse;
                            w = (float)rng.NextRange(18.0, 28.0);
                            d = (float)rng.NextRange(12.0, 18.0);
                            h = (float)rng.NextRange(7.0, 10.5);
                            traits |= BuildingTacticalTrait.AmmoDepot; // Large enclosed volume -> ammo depot viability
                        }
                        else if (roll < 0.56)
                        {
                            kind = BuildingKind.Industrial;
                            w = (float)rng.NextRange(16.0, 26.0);
                            d = (float)rng.NextRange(14.0, 22.0);
                            h = (float)rng.NextRange(9.0, 14.0);
                            traits |= BuildingTacticalTrait.ForwardBase; // Reinforced compound -> FOB viability
                            if (rng.NextDouble() < 0.35) traits |= BuildingTacticalTrait.AmmoDepot;
                        }
                        else
                        {
                            kind = BuildingKind.Residential;
                            w = (float)rng.NextRange(9.0, 15.0);
                            d = (float)rng.NextRange(8.0, 13.0);
                            h = (float)rng.NextRange(6.0, 11.5);
                            if (h > 9.5f && Math.Abs(pos.X - map.GetBorderX(pos.Z)) < 750.0)
                                traits |= BuildingTacticalTrait.SniperNest;
                        }

                        buildings.Add(new BuildingInstance(
                            ++nextId, pos, w, d, h,
                            0.0f, // Aligned cleanly to orthogonal urban grid for sharp isometric readability
                            kind, traits, nearestSettlement.Owner));
                    }
                }
            }
        }

        // 3. Military Installation Structures (Hangars, Bunkers, Supply Depots)
        if (insideInstall && nearestInstall != null)
        {
            int structCount = nearestInstall.Kind == InstallationKind.Airfield ? 5 : 4;
            for (int i = 0; i < structCount; i++)
            {
                double px = chunkBounds.MinX + rng.NextRange(24.0, TheaterMap.ChunkSizeMeters - 24.0);
                double pz = chunkBounds.MinZ + rng.NextRange(24.0, TheaterMap.ChunkSizeMeters - 24.0);
                var pos = new WorldPos2D(px, pz);
                if (pos.DistanceTo(nearestInstall.Position) > nearestInstall.RadiusMeters)
                    continue;

                var kind = nearestInstall.Kind == InstallationKind.Airfield
                    ? BuildingKind.Hangar
                    : BuildingKind.MilitaryBunker;

                var traits = BuildingTacticalTrait.ForwardBase | BuildingTacticalTrait.AmmoDepot;
                buildings.Add(new BuildingInstance(
                    ++nextId, pos,
                    kind == BuildingKind.Hangar ? 32.0f : 18.0f,
                    kind == BuildingKind.Hangar ? 22.0f : 14.0f,
                    kind == BuildingKind.Hangar ? 11.0f : 7.5f,
                    0.0f, kind, traits, nearestInstall.Owner));
            }
        }

        // 4. Contested Border Line-of-Contact Trench Networks (Visible at Level E!)
        // Runs on BOTH banks of the Vorn River valley between 140m and 420m from the border!
        if (distToRiver >= 100.0 && distToRiver <= 600.0 &&
            chunkCenter.Z > 3_500.0 && chunkCenter.Z < 16_500.0)
        {
            var owner = chunkCenter.X < borderXAtChunk ? FactionId.Valdoria : FactionId.Korsenia;
            double sign = owner == FactionId.Valdoria ? -1.0 : 1.0;

            // Two staggered defensive trench belts (forward line at ~170m, fallback at ~340m)
            double[] offsets = { 175.0, 340.0 };
            foreach (double beltOffset in offsets)
            {
                double lineX = borderXAtChunk + sign * beltOffset;
                if (lineX < chunkBounds.MinX + 8.0 || lineX > chunkBounds.MaxX - 8.0)
                    continue;

                // Zig-zag trench segments along Z across the chunk
                const int segs = 6;
                double stepZ = TheaterMap.ChunkSizeMeters / segs;
                double prevX = lineX;
                double prevZ = chunkBounds.MinZ + 4.0;
                for (int s = 1; s <= segs; s++)
                {
                    double nextZ = chunkBounds.MinZ + s * stepZ - 4.0;
                    double zig = (s % 2 == 0 ? 1.0 : -1.0) * 10.0 + rng.NextRange(-4.0, 4.0);
                    double nextX = Math.Clamp(lineX + zig, chunkBounds.MinX + 6.0, chunkBounds.MaxX - 6.0);
                    trenches.Add(new TrenchSegment(++nextId, new(prevX, prevZ), new(nextX, nextZ), 3.2f, owner));
                    prevX = nextX;
                    prevZ = nextZ;
                }

                // Add a fortified concrete watch bunker near trench line (FOB + Sniper Nest)
                double bZ = chunkBounds.MinZ + rng.NextRange(40.0, TheaterMap.ChunkSizeMeters - 40.0);
                double bX = Math.Clamp(lineX + sign * 24.0, chunkBounds.MinX + 14.0, chunkBounds.MaxX - 14.0);
                buildings.Add(new BuildingInstance(
                    ++nextId, new(bX, bZ), 11.0f, 11.0f, 6.5f, 0.0f,
                    BuildingKind.MilitaryBunker,
                    BuildingTacticalTrait.ForwardBase | BuildingTacticalTrait.SniperNest,
                    owner));
            }
        }

        // 5. Rural Tree / Cover Clusters outside urban cores & river
        if (!insideUrban && distToRiver > 90.0)
        {
            double forestMask = DeterministicHash.Fbm2D(chunkCenter.X * 0.0005, chunkCenter.Z * 0.0005, map.Seed ^ 0xF02E57UL, 3);
            int treeCount = forestMask > 0.52 ? rng.NextInt(10, 22) : rng.NextInt(2, 6);
            for (int t = 0; t < treeCount; t++)
            {
                double tx = chunkBounds.MinX + rng.NextRange(8.0, TheaterMap.ChunkSizeMeters - 8.0);
                double tz = chunkBounds.MinZ + rng.NextRange(8.0, TheaterMap.ChunkSizeMeters - 8.0);
                if (Math.Abs(tx - map.GetBorderX(tz)) < 80.0) continue;
                trees.Add(new TreeCluster(new(tx, tz), (float)rng.NextRange(4.0, 8.5), (float)rng.NextRange(7.0, 14.0)));
            }
        }

        return new ChunkData(coord, chunkBounds, buildings, trenches, localRoads, trees);
    }
}
