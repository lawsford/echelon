using Echelon.Core.World;

namespace Echelon.Core.Map;

/// <summary>
/// Deterministically generates the fictional 2-country Liechtenstein-scale theater (Valdoria vs Korsenia)
/// and streams Level D/E micro-chunks (streets, buildings with tactical traits, trenches, cover).
/// </summary>
public static class TheaterGenerator
{
    public const ulong DefaultTheaterSeed = 20261228UL;

    /// <summary>City blocks sit on a world-aligned grid of this pitch, with a street along every grid line.</summary>
    public const double CityBlockMeters = 64.0;
    public const double CityStreetWidthMeters = 9.0;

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
            riverPoints.Add(new WorldPos2D(tempMap.GetRiverCenterX(z), z));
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
            // Valdoria North-South Spine (passes along the west side of Alderburg Airbase, clear of the runway)
            new("hwy_v1", "Valdoria Spine V-1", true, 14.0, new WorldPos2D[]
            {
                new(11_600, 4_600),
                new(8_320, 6_050),
                new(7_200, 8_400),
                new(10_800, 14_200)
            }),
            // Korsenia North-South Spine (passes along the east side of Krasnovik Airbase, clear of the runway)
            new("hwy_k1", "Korsenia Spine K-1", true, 14.0, new WorldPos2D[]
            {
                new(21_200, 5_600),
                new(24_800, 11_400),
                new(23_700, 13_950),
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

        for (int i = 0; i < roads.Count; i++)
            roads[i] = roads[i] with { Points = RoundCorners(roads[i].Points) };

        // Strategic Rail Corridors (faster operational deployment speed)
        var rails = new List<RailPolyline>
        {
            new("rail_main", "Trans-Vorn Strategic Railway", 8.0, RoundCorners(new WorldPos2D[]
            {
                new(2_350, 8_800),
                new(7_200, 8_400),
                new(12_800, 8_750),
                new(tempMap.GetBorderX(9_050), 9_050),
                new(19_400, 9_500),
                new(24_800, 11_400),
                new(29_650, 11_600)
            }))
        };

        var rivers = new List<RiverPolyline>
        {
            new("river_vorn", "Vorn River", TheaterMap.RiverHalfWidthMeters * 2.0, riverPoints)
        };

        return new TheaterMap(seed, bounds, countries, settlements, districts, installations, roads, rivers, borderLine, primaryFlashpoint, rails);
    }

    /// <summary>Replaces each interior polyline corner with a short curve so roads bend instead of kinking.</summary>
    private static IReadOnlyList<WorldPos2D> RoundCorners(IReadOnlyList<WorldPos2D> pts)
    {
        const double maxCornerRadius = 260.0;
        const int curveSteps = 10;

        var rounded = new List<WorldPos2D> { pts[0] };
        for (int i = 1; i < pts.Count - 1; i++)
        {
            var corner = pts[i];
            double inLen = corner.DistanceTo(pts[i - 1]);
            double outLen = corner.DistanceTo(pts[i + 1]);
            double r = Math.Min(maxCornerRadius, Math.Min(inLen, outLen) * 0.45);
            var enter = WorldPos2D.Lerp(corner, pts[i - 1], r / inLen);
            var exit = WorldPos2D.Lerp(corner, pts[i + 1], r / outLen);
            for (int s = 0; s <= curveSteps; s++)
            {
                double t = (double)s / curveSteps;
                rounded.Add(WorldPos2D.Lerp(WorldPos2D.Lerp(enter, corner, t), WorldPos2D.Lerp(corner, exit, t), t));
            }
        }
        rounded.Add(pts[^1]);
        return rounded;
    }

    /// <summary>Adds the parts of an axis-aligned city street that are inside the settlement and on dry land.</summary>
    private static void AddClippedStreet(TheaterMap map, Settlement settlement, WorldPos2D start, WorldPos2D end, List<LocalRoadSegment> output)
    {
        const int steps = 32;
        WorldPos2D? runStart = null;
        var last = start;
        for (int i = 0; i <= steps; i++)
        {
            var p = WorldPos2D.Lerp(start, end, (double)i / steps);
            bool usable = map.DistanceBeyondSettlement(settlement, p) <= 12.0
                && Math.Abs(map.GetRiverSignedDistance(p)) >= TheaterMap.RiverHalfWidthMeters + 28.0;
            if (usable)
            {
                runStart ??= p;
                last = p;
            }

            if ((!usable || i == steps) && runStart.HasValue)
            {
                if (last.DistanceTo(runStart.Value) > 16.0)
                    output.Add(new LocalRoadSegment(runStart.Value, last, (float)CityStreetWidthMeters));
                runStart = null;
            }
        }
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

        bool insideUrban = nearestSettlement != null && nearestSettlementDist < nearestSettlement.RadiusMeters * TheaterMap.MaxSettlementReach + 185.0;
        bool insideInstall = nearestInstall != null && nearestInstallDist < nearestInstall.RadiusMeters + 120.0;
        ulong nextId = (chunkSeed & 0xFFFF_FFFF_0000_0000UL);

        // 2. European Urban Street Grid & Parameterized 9-Building Reference Blocks
        if (insideUrban && nearestSettlement != null)
        {
            // Clean 64m city blocks separated by asphalt streets; each block holds a 2x2 grid of 28m plots
            const double blockStep = CityBlockMeters;
            for (int g = 0; g < 4; g++)
            {
                double sx = chunkBounds.MinX + g * blockStep;
                double sz = chunkBounds.MinZ + g * blockStep;
                AddClippedStreet(map, nearestSettlement, new(sx, chunkBounds.MinZ), new(sx, chunkBounds.MaxZ), localRoads);
                AddClippedStreet(map, nearestSettlement, new(chunkBounds.MinX, sz), new(chunkBounds.MaxX, sz), localRoads);
            }

            // Place 1 reference building cleanly per 28m plot (2x2 plots per 64m city block -> zero overlap!)
            double[] plotOffsets = { 18.0, 46.0 };
            for (int bx = 0; bx < 4; bx++)
            {
                for (int bz = 0; bz < 4; bz++)
                {
                    double blockOriginX = chunkBounds.MinX + bx * blockStep;
                    double blockOriginZ = chunkBounds.MinZ + bz * blockStep;

                    for (int pxIdx = 0; pxIdx < 2; pxIdx++)
                    {
                        for (int pzIdx = 0; pzIdx < 2; pzIdx++)
                        {
                            double px = blockOriginX + plotOffsets[pxIdx];
                            double pz = blockOriginZ + plotOffsets[pzIdx];
                            var pos = new WorldPos2D(px, pz);

                            double distToCenter = pos.DistanceTo(nearestSettlement.Center);
                            if (map.DistanceBeyondSettlement(nearestSettlement, pos) > 0.0)
                                continue;

                            if (Math.Abs(map.GetRiverSignedDistance(pos)) < TheaterMap.RiverHalfWidthMeters + 50.0)
                                continue; // Clear of the Vorn River and its banks
                            if (map.DistanceToNearestRoadEdge(pos) < 17.0)
                                continue; // Never build on top of a highway

                            double distToBorder = Math.Abs(pos.X - map.GetBorderX(pos.Z));
                            if (Math.Abs(distToBorder - 175.0) < 28.0 || Math.Abs(distToBorder - 340.0) < 28.0)
                                continue; // Keep defensive trench belts clear

                            // Leave occasional urban pocket parks (~12%) for breathing room
                            if (rng.NextDouble() < 0.12)
                            {
                                int parkTrees = rng.NextInt(3, 7);
                                for (int t = 0; t < parkTrees; t++)
                                {
                                    var treePos = pos.Offset(rng.NextRange(-10.0, 10.0), rng.NextRange(-10.0, 10.0));
                                    trees.Add(new TreeCluster(treePos, (float)rng.NextRange(2.6, 4.2), (float)rng.NextRange(6.0, 10.0), TreeKind.Broadleaf));
                                }
                                continue;
                            }

                            double normDist = distToCenter / Math.Max(200.0, nearestSettlement.RadiusMeters);
                            var (archetype, kind, w, d, h, traits, conversions) = PickReferenceBuilding(
                                ref rng, normDist, pxIdx, pzIdx,
                                chunkBounds.MinX + bx * blockStep, chunkBounds.MinZ + bz * blockStep,
                                nearestSettlement.Center);

                            // Snap cleanly to 90-degree street-aligned orientations
                            float rotRad = rng.NextInt(0, 4) * (MathF.PI * 0.5f);

                            buildings.Add(new BuildingInstance(
                                ++nextId, pos, w, d, h, rotRad, kind, traits, nearestSettlement.Owner,
                                archetype, BuildingDamageState.Intact,
                                EligibleConversions: conversions,
                                ActiveConversions: BuildingConversionTrait.None,
                                SettlementId: nearestSettlement.Id));
                        }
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
                if (map.DistanceToNearestRoadEdge(pos) < 22.0)
                    continue;
                if (nearestInstall.Kind == InstallationKind.Airfield && IsNearAirfieldRunway(nearestInstall, pos, 52.0))
                    continue; // Keep hangars cleanly off the runway & taxiway strip

                var kind = nearestInstall.Kind == InstallationKind.Airfield
                    ? BuildingKind.Hangar
                    : BuildingKind.MilitaryBunker;

                var traits = BuildingTacticalTrait.ForwardBase | BuildingTacticalTrait.AmmoDepot;
                var conv = kind == BuildingKind.Hangar
                    ? BuildingConversionTrait.VehicleConcealmentBay | BuildingConversionTrait.AmmoLogisticsDepot | BuildingConversionTrait.ForwardCommandPost
                    : BuildingConversionTrait.ReinforceableShelter | BuildingConversionTrait.ForwardCommandPost | BuildingConversionTrait.AmmoLogisticsDepot;
                buildings.Add(new BuildingInstance(
                    ++nextId, pos,
                    kind == BuildingKind.Hangar ? 32.0f : 18.0f,
                    kind == BuildingKind.Hangar ? 22.0f : 14.0f,
                    kind == BuildingKind.Hangar ? 11.0f : 7.5f,
                    (float)nearestInstall.OrientationRadians, kind, traits, nearestInstall.Owner,
                    EligibleConversions: conv,
                    ActiveConversions: BuildingConversionTrait.None));
            }
        }

        // 4. Contested Border Line-of-Contact Trench Networks (Visible at Level E!)
        // Runs on BOTH banks of the Vorn River valley between 140m and 420m from the border, staying clear of highways & streets.
        if (distToRiver >= 100.0 && distToRiver <= 600.0 &&
            chunkCenter.Z > 3_500.0 && chunkCenter.Z < 16_500.0)
        {
            var owner = chunkCenter.X < borderXAtChunk ? FactionId.Valdoria : FactionId.Korsenia;
            double sign = owner == FactionId.Valdoria ? -1.0 : 1.0;

            // Two staggered defensive trench belts (forward line at ~175m, fallback at ~340m)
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
                    var segStart = new WorldPos2D(prevX, prevZ);
                    var segEnd = new WorldPos2D(nextX, nextZ);
                    if (IsTrenchSegmentClear(map, segStart, segEnd))
                        trenches.Add(new TrenchSegment(++nextId, segStart, segEnd, 3.2f, owner));
                    prevX = nextX;
                    prevZ = nextZ;
                }

                // Add a fortified concrete watch bunker near trench line (clear of roads, river & urban streets)
                double bZ = chunkBounds.MinZ + rng.NextRange(40.0, TheaterMap.ChunkSizeMeters - 40.0);
                double bX = Math.Clamp(lineX + sign * 24.0, chunkBounds.MinX + 14.0, chunkBounds.MaxX - 14.0);
                var bunkerPos = new WorldPos2D(bX, bZ);
                if (IsTrenchPointClear(map, bunkerPos, 24.0) && map.GetUrbanDensity(bunkerPos) <= 0.05)
                {
                    buildings.Add(new BuildingInstance(
                        ++nextId, bunkerPos, 11.0f, 11.0f, 6.5f, 0.0f,
                        BuildingKind.MilitaryBunker,
                        BuildingTacticalTrait.ForwardBase | BuildingTacticalTrait.SniperNest,
                        owner,
                        EligibleConversions: BuildingConversionTrait.ReinforceableShelter | BuildingConversionTrait.ForwardCommandPost | BuildingConversionTrait.SniperOverlook,
                        ActiveConversions: BuildingConversionTrait.None));
                }
            }
        }

        // 5. Rural tree cover: dense inside woodland, occasional field and riverbank trees elsewhere
        const int treeCandidates = 420;
        for (int t = 0; t < treeCandidates; t++)
        {
            var pos = new WorldPos2D(
                chunkBounds.MinX + rng.NextRange(0.0, TheaterMap.ChunkSizeMeters),
                chunkBounds.MinZ + rng.NextRange(0.0, TheaterMap.ChunkSizeMeters));
            double keepRoll = rng.NextDouble();
            double kindRoll = rng.NextDouble();
            double sizeRoll = rng.NextDouble();

            double riverDist = Math.Abs(map.GetRiverSignedDistance(pos)) - TheaterMap.RiverHalfWidthMeters;
            if (riverDist < 14.0) continue;

            double forest = map.GetForestDensity(pos);
            double chance = Math.Max(forest, riverDist < 60.0 ? 0.09 : 0.012);
            if (keepRoll >= chance) continue;
            if (map.GetUrbanDensity(pos) > 0.0 || map.DistanceToNearestRoadEdge(pos) < 9.0) continue;
            if (nearestInstall != null && pos.DistanceTo(nearestInstall.Position) < nearestInstall.RadiusMeters) continue;

            bool conifer = kindRoll < (forest > 0.5 ? 0.62 : 0.10);
            trees.Add(conifer
                ? new TreeCluster(pos, (float)(2.8 + sizeRoll * 2.0), (float)(10.0 + sizeRoll * 7.0), TreeKind.Conifer)
                : new TreeCluster(pos, (float)(3.4 + sizeRoll * 2.6), (float)(7.5 + sizeRoll * 5.0), TreeKind.Broadleaf));
        }

        return new ChunkData(coord, chunkBounds, buildings, trenches, localRoads, trees);
    }

    private static bool IsNearAirfieldRunway(MilitaryInstallation airfield, WorldPos2D pos, double halfClearanceMeters)
    {
        double dx = pos.X - airfield.Position.X;
        double dz = pos.Z - airfield.Position.Z;
        double cos = Math.Cos(-airfield.OrientationRadians);
        double sin = Math.Sin(-airfield.OrientationRadians);
        double along = dx * cos - dz * sin;
        double across = dx * sin + dz * cos;
        return Math.Abs(along) <= 490.0 && Math.Abs(across) <= halfClearanceMeters;
    }

    private static bool IsTrenchPointClear(TheaterMap map, WorldPos2D p, double roadMargin)
    {
        if (Math.Abs(map.GetRiverSignedDistance(p)) < TheaterMap.RiverHalfWidthMeters + 35.0)
            return false;
        if (map.DistanceToNearestRoadEdge(p) < roadMargin)
            return false;
        // Never dig trenches directly across paved urban street grids
        if (map.GetUrbanDensity(p) > 0.25)
        {
            double mx = Math.Abs(((p.X + CityBlockMeters * 0.5) % CityBlockMeters + CityBlockMeters) % CityBlockMeters - CityBlockMeters * 0.5);
            double mz = Math.Abs(((p.Z + CityBlockMeters * 0.5) % CityBlockMeters + CityBlockMeters) % CityBlockMeters - CityBlockMeters * 0.5);
            if (Math.Min(mx, mz) < CityStreetWidthMeters * 0.5 + 5.0)
                return false;
        }
        return true;
    }

    private static bool IsTrenchSegmentClear(TheaterMap map, WorldPos2D start, WorldPos2D end)
    {
        for (int i = 0; i <= 4; i++)
        {
            var sample = WorldPos2D.Lerp(start, end, i * 0.25);
            if (!IsTrenchPointClear(map, sample, 22.0))
                return false;
        }
        return true;
    }

    public static BuildingConversionTrait GetEligibleConversions(BuildingArchetype arch) => arch switch
    {
        BuildingArchetype.CornerMansardL =>
            BuildingConversionTrait.SniperOverlook | BuildingConversionTrait.ReinforceableShelter | BuildingConversionTrait.VehicleConcealmentBay | BuildingConversionTrait.FieldMedicalCamp,
        BuildingArchetype.GothicChurch =>
            BuildingConversionTrait.SniperOverlook | BuildingConversionTrait.CommsAndEwRelay | BuildingConversionTrait.FieldMedicalCamp,
        BuildingArchetype.ModernGlassOffice =>
            BuildingConversionTrait.SniperOverlook | BuildingConversionTrait.ForwardCommandPost | BuildingConversionTrait.CommsAndEwRelay,
        BuildingArchetype.SolarModernApartment =>
            BuildingConversionTrait.ForwardCommandPost | BuildingConversionTrait.CommsAndEwRelay | BuildingConversionTrait.ReinforceableShelter,
        BuildingArchetype.BrickRowhousePair =>
            BuildingConversionTrait.ReinforceableShelter | BuildingConversionTrait.SniperOverlook,
        BuildingArchetype.PrecastPanelBlock =>
            BuildingConversionTrait.SniperOverlook | BuildingConversionTrait.ReinforceableShelter | BuildingConversionTrait.CommsAndEwRelay,
        BuildingArchetype.CivicTownHall =>
            BuildingConversionTrait.ForwardCommandPost | BuildingConversionTrait.ReinforceableShelter | BuildingConversionTrait.CommsAndEwRelay | BuildingConversionTrait.FieldMedicalCamp,
        BuildingArchetype.RetailSupermarket =>
            BuildingConversionTrait.AmmoLogisticsDepot | BuildingConversionTrait.ForwardCommandPost | BuildingConversionTrait.VehicleConcealmentBay | BuildingConversionTrait.FieldMedicalCamp,
        BuildingArchetype.CornerLimestoneBlock =>
            BuildingConversionTrait.SniperOverlook | BuildingConversionTrait.ReinforceableShelter | BuildingConversionTrait.VehicleConcealmentBay,
        _ => BuildingConversionTrait.ReinforceableShelter
    };

    private static (BuildingArchetype Arch, BuildingKind Kind, float W, float D, float H, BuildingTacticalTrait Traits, BuildingConversionTrait Conv)
        PickReferenceBuilding(ref DeterministicRng rng, double normDist, int pxIdx, int pzIdx,
                              double blockX, double blockZ, WorldPos2D settlementCenter)
    {
        // Exactly ONE unique civic core block per settlement -> at most 1 Civic Town Hall & 1 Gothic Church per town
        double coreBlockX = Math.Floor(settlementCenter.X / CityBlockMeters) * CityBlockMeters;
        double coreBlockZ = Math.Floor(settlementCenter.Z / CityBlockMeters) * CityBlockMeters;
        bool isCoreBlock = Math.Abs(blockX - coreBlockX) < 1.0 && Math.Abs(blockZ - coreBlockZ) < 1.0;

        if (isCoreBlock && pxIdx == 0 && pzIdx == 0)
            return (BuildingArchetype.CivicTownHall, BuildingKind.HighRise, 26f, 18f, 21f,
                BuildingTacticalTrait.ForwardBase | BuildingTacticalTrait.SniperNest, GetEligibleConversions(BuildingArchetype.CivicTownHall));
        if (isCoreBlock && pxIdx == 1 && pzIdx == 1)
            return (BuildingArchetype.GothicChurch, BuildingKind.HighRise, 26f, 16f, 27f,
                BuildingTacticalTrait.SniperNest, GetEligibleConversions(BuildingArchetype.GothicChurch));

        double roll = rng.NextDouble();
        BuildingArchetype arch;
        BuildingKind kind;
        float w, d, h;
        BuildingTacticalTrait traits;

        if (normDist < 0.48)
        {
            if (roll < 0.22) { arch = BuildingArchetype.CornerMansardL; kind = BuildingKind.Residential; w = 22f; d = 22f; h = 18f; traits = BuildingTacticalTrait.SniperNest; }
            else if (roll < 0.42) { arch = BuildingArchetype.CornerLimestoneBlock; kind = BuildingKind.Residential; w = 22f; d = 22f; h = 20f; traits = BuildingTacticalTrait.SniperNest; }
            else if (roll < 0.60) { arch = BuildingArchetype.ModernGlassOffice; kind = BuildingKind.HighRise; w = 22f; d = 22f; h = 24f; traits = BuildingTacticalTrait.SniperNest | BuildingTacticalTrait.ForwardBase; }
            else if (roll < 0.78) { arch = BuildingArchetype.SolarModernApartment; kind = BuildingKind.Residential; w = 24f; d = 18f; h = 19f; traits = BuildingTacticalTrait.ForwardBase; }
            else if (roll < 0.90) { arch = BuildingArchetype.BrickRowhousePair; kind = BuildingKind.Residential; w = 24f; d = 14f; h = 16f; traits = BuildingTacticalTrait.None; }
            else { arch = BuildingArchetype.RetailSupermarket; kind = BuildingKind.Warehouse; w = 26f; d = 20f; h = 7.5f; traits = BuildingTacticalTrait.AmmoDepot | BuildingTacticalTrait.ForwardBase; }
        }
        else
        {
            if (roll < 0.27) { arch = BuildingArchetype.BrickRowhousePair; kind = BuildingKind.Residential; w = 24f; d = 14f; h = 16f; traits = BuildingTacticalTrait.None; }
            else if (roll < 0.51) { arch = BuildingArchetype.PrecastPanelBlock; kind = BuildingKind.Residential; w = 20f; d = 16f; h = 20f; traits = BuildingTacticalTrait.SniperNest; }
            else if (roll < 0.70) { arch = BuildingArchetype.SolarModernApartment; kind = BuildingKind.Residential; w = 24f; d = 18f; h = 19f; traits = BuildingTacticalTrait.None; }
            else if (roll < 0.85) { arch = BuildingArchetype.RetailSupermarket; kind = BuildingKind.Warehouse; w = 26f; d = 20f; h = 7.5f; traits = BuildingTacticalTrait.AmmoDepot; }
            else if (roll < 0.93) { arch = BuildingArchetype.CornerMansardL; kind = BuildingKind.Residential; w = 22f; d = 22f; h = 18f; traits = BuildingTacticalTrait.None; }
            else { arch = BuildingArchetype.CornerLimestoneBlock; kind = BuildingKind.Residential; w = 22f; d = 22f; h = 20f; traits = BuildingTacticalTrait.SniperNest; }
        }

        return (arch, kind, w, d, h, traits, GetEligibleConversions(arch));
    }
}
