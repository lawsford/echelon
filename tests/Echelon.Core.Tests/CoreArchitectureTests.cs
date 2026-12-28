using System.Diagnostics;
using Echelon.Core.Map;
using Echelon.Core.Oob;
using Echelon.Core.World;
using Echelon.Core.Zoom;
using Xunit;

namespace Echelon.Core.Tests;

public class CoreArchitectureTests
{
    [Fact]
    public void FloatingOrigin_MaintainsSubMillimeterPrecision_AtEuropeanScale()
    {
        // 4,000 km across Europe where raw float32 fails (~0.25m step error)
        var cameraOrigin = new WorldPos2D(4_123_456.789, 2_987_654.321);
        var tankPos = new WorldPos2D(4_123_471.794, 2_987_642.118); // ~19m from camera

        var local = FloatingOrigin.ToLocal(tankPos, cameraOrigin, 12.5);
        var reconstructed = FloatingOrigin.ToWorld(local, cameraOrigin);

        Assert.InRange(Math.Abs(reconstructed.X - tankPos.X), 0.0, 0.0005); // < 0.5 mm error
        Assert.InRange(Math.Abs(reconstructed.Z - tankPos.Z), 0.0, 0.0005);
    }

    [Fact]
    public void ZoomController_ClassifiesAllFiveLevels_AndControlsAnimationGating()
    {
        var bounds = new WorldBounds(0, 32_000, 0, 20_000);
        var zoom = new ZoomController(bounds.Center, 32_000, bounds);

        Assert.Equal(ZoomLevel.A, zoom.ActiveLevel);
        Assert.False(zoom.AnimationsEnabled);
        Assert.False(zoom.StreamMicroChunks);

        zoom.JumpToLevel(ZoomLevel.B);
        Assert.Equal(ZoomLevel.B, zoom.ActiveLevel);
        Assert.False(zoom.AnimationsEnabled);

        zoom.JumpToLevel(ZoomLevel.C);
        Assert.Equal(ZoomLevel.C, zoom.ActiveLevel);
        Assert.False(zoom.AnimationsEnabled);

        zoom.JumpToLevel(ZoomLevel.D);
        Assert.Equal(ZoomLevel.D, zoom.ActiveLevel);
        Assert.True(zoom.AnimationsEnabled);
        Assert.False(zoom.FullCombatAnimationsEnabled);
        Assert.True(zoom.StreamMicroChunks);

        zoom.JumpToLevel(ZoomLevel.E);
        Assert.Equal(ZoomLevel.E, zoom.ActiveLevel);
        Assert.True(zoom.AnimationsEnabled);
        Assert.True(zoom.FullCombatAnimationsEnabled);
        Assert.True(zoom.StreamMicroChunks);
    }

    [Fact]
    public void ZoomController_LogarithmicCursorZoom_PreservesAnchorRatio()
    {
        var bounds = new WorldBounds(0, 32_000, 0, 20_000);
        var zoom = new ZoomController(new WorldPos2D(16_000, 10_000), 10_000, bounds);
        var anchor = new WorldPos2D(18_500, 11_200);

        double relBeforeX = (anchor.X - zoom.FocusWorld.X) / zoom.ViewWidthMeters;
        double relBeforeZ = (anchor.Z - zoom.FocusWorld.Z) / zoom.ViewWidthMeters;

        zoom.ApplyLogarithmicZoom(scrollSteps: 3.0, cursorAnchorWorld: anchor);

        double relAfterX = (anchor.X - zoom.FocusWorld.X) / zoom.ViewWidthMeters;
        double relAfterZ = (anchor.Z - zoom.FocusWorld.Z) / zoom.ViewWidthMeters;

        Assert.InRange(Math.Abs(relAfterX - relBeforeX), 0.0, 1e-6);
        Assert.InRange(Math.Abs(relAfterZ - relBeforeZ), 0.0, 1e-6);
    }

    [Fact]
    public void TheaterGenerator_ProducesTwoCountries_TacticalBuildingTraits_AndBorderTrenches()
    {
        var map = TheaterGenerator.CreateDefaultTheater();

        Assert.Equal(2, map.Countries.Count);
        Assert.Contains(map.Settlements, s => s.Tier == SettlementTier.MajorCity);
        Assert.Contains(map.Settlements, s => s.Tier == SettlementTier.Town);
        Assert.Contains(map.Settlements, s => s.Tier == SettlementTier.Village);
        Assert.NotEmpty(map.Districts);
        Assert.Contains(map.Installations, i => i.Kind == InstallationKind.CommandCenter);
        Assert.Contains(map.Installations, i => i.Kind == InstallationKind.Airfield);
        Assert.Contains(map.Installations, i => i.Kind == InstallationKind.SupplyCamp);

        // Verify deterministic chunk generation around primary flashpoint (contains towns + border trenches)
        var streamer = new ChunkStreamer(map);
        var flashBounds = WorldBounds.FromCenterAndSize(map.PrimaryFlashpoint, 1_400, 1_000);
        Assert.True(streamer.Update(flashBounds, streamingEnabled: true));
        Assert.True(streamer.LoadedCount > 0);

        var allBuildings = streamer.LoadedChunks.Values.SelectMany(c => c.Buildings).ToList();
        var allTrenches = streamer.LoadedChunks.Values.SelectMany(c => c.Trenches).ToList();

        Assert.NotEmpty(allBuildings);
        Assert.NotEmpty(allTrenches);
        Assert.Contains(allBuildings, b => b.TacticalTraits.HasFlag(BuildingTacticalTrait.SniperNest));
        Assert.Contains(allBuildings, b => b.TacticalTraits.HasFlag(BuildingTacticalTrait.AmmoDepot));
        Assert.Contains(allBuildings, b => b.TacticalTraits.HasFlag(BuildingTacticalTrait.ForwardBase));

        // Verify clean eviction when zooming out above Level D
        Assert.True(streamer.Update(map.Bounds, streamingEnabled: false));
        Assert.Equal(0, streamer.LoadedCount);
    }

    [Fact]
    public void TheaterGenerator_ChunkGeneration_IsStrictlyDeterministic()
    {
        var map = TheaterGenerator.CreateDefaultTheater();
        var coord = ChunkCoord.FromWorldPos(map.PrimaryFlashpoint, TheaterMap.ChunkSizeMeters);

        var c1 = TheaterGenerator.GenerateChunk(map, coord);
        var c2 = TheaterGenerator.GenerateChunk(map, coord);

        Assert.Equal(c1.Buildings.Count, c2.Buildings.Count);
        Assert.Equal(c1.Trenches.Count, c2.Trenches.Count);
        for (int i = 0; i < c1.Buildings.Count; i++)
            Assert.Equal(c1.Buildings[i], c2.Buildings[i]);
    }

    [Fact]
    public void RenderedGround_NeverCoversTheRiver_AndBanksStayDry()
    {
        var map = TheaterGenerator.CreateDefaultTheater();

        for (double z = 0.0; z <= TheaterMap.TheaterDepthMeters; z += 7.0)
        {
            double centerX = map.GetRiverCenterX(z);
            double slope = (map.GetRiverCenterX(z + 1.0) - map.GetRiverCenterX(z - 1.0)) * 0.5;
            double perpendicularToX = Math.Sqrt(1.0 + slope * slope);

            for (double across = -TheaterMap.RiverHalfWidthMeters; across <= TheaterMap.RiverHalfWidthMeters; across += 9.5)
            {
                double ground = map.Heightfield.SampleElevation(new WorldPos2D(centerX + across * perpendicularToX, z));
                Assert.True(ground < TheaterMap.RiverWaterLevelMeters, $"Ground {ground:F2} m covers the river at z={z}, {across} m from center.");
            }

            foreach (double side in new[] { -1.0, 1.0 })
            {
                double bankX = centerX + side * (TheaterMap.RiverHalfWidthMeters + TheaterMap.RiverBankWidthMeters + 30.0) * perpendicularToX;
                double bank = map.Heightfield.SampleElevation(new WorldPos2D(bankX, z));
                Assert.True(bank > TheaterMap.RiverWaterLevelMeters, $"Bank {bank:F2} m is below water level at z={z}.");
            }
        }
    }

    [Fact]
    public void ChunkContent_StaysOutOfTheRiver_AndOffTheHighways()
    {
        var map = TheaterGenerator.CreateDefaultTheater();
        var streamer = new ChunkStreamer(map);
        streamer.Update(WorldBounds.FromCenterAndSize(map.PrimaryFlashpoint, 1_600, 1_600), streamingEnabled: true);
        var chunks = streamer.LoadedChunks.Values.ToList();

        double ShoreDistance(WorldPos2D p) => Math.Abs(map.GetRiverSignedDistance(p)) - TheaterMap.RiverHalfWidthMeters;

        Assert.All(chunks.SelectMany(c => c.Trees), t => Assert.True(ShoreDistance(t.Position) > 5.0));
        Assert.All(chunks.SelectMany(c => c.LocalRoads), r =>
        {
            for (int i = 0; i <= 16; i++)
                Assert.True(ShoreDistance(WorldPos2D.Lerp(r.Start, r.End, i / 16.0)) > 5.0, $"Street {r} runs into the river.");
        });
        Assert.All(chunks.SelectMany(c => c.Buildings).Where(b => b.Kind != BuildingKind.MilitaryBunker), b =>
        {
            Assert.True(ShoreDistance(b.Position) > b.WidthMeters * 0.5, $"Building {b.Id} stands in the river.");
            Assert.True(map.DistanceToNearestRoadEdge(b.Position) > b.WidthMeters * 0.5, $"Building {b.Id} stands on a highway.");
        });
        Assert.All(chunks.SelectMany(c => c.Trenches), tr =>
        {
            for (int i = 0; i <= 4; i++)
            {
                var p = WorldPos2D.Lerp(tr.Start, tr.End, i * 0.25);
                Assert.True(ShoreDistance(p) > 20.0, $"Trench {tr.Id} runs into the river.");
                Assert.True(map.DistanceToNearestRoadEdge(p) >= 20.0, $"Trench {tr.Id} crosses a highway.");
            }
        });
        Assert.All(chunks.SelectMany(c => c.Buildings).Where(b => b.Kind == BuildingKind.MilitaryBunker), b =>
        {
            Assert.True(map.DistanceToNearestRoadEdge(b.Position) >= 20.0, $"Military bunker {b.Id} sits on a highway.");
        });
    }

    [Fact]
    public void EachSettlement_HasAtMostOneCivicHall_AndOneGothicChurch()
    {
        var map = TheaterGenerator.CreateDefaultTheater();
        var bruckenfeld = map.Settlements.First(s => s.Id == "vld_bruckenfeld");
        var streamer = new ChunkStreamer(map);
        streamer.Update(WorldBounds.FromCenterAndSize(bruckenfeld.Center, 1_400, 1_400), streamingEnabled: true);

        var urbanBuildings = streamer.LoadedChunks.Values
            .SelectMany(c => c.Buildings)
            .Where(b => b.Position.DistanceTo(bruckenfeld.Center) <= bruckenfeld.RadiusMeters * 1.1 && b.Kind != BuildingKind.MilitaryBunker)
            .ToList();

        Assert.True(urbanBuildings.Count(b => b.Archetype == BuildingArchetype.GothicChurch) <= 1, "Duplicate Gothic Churches in Bruckenfeld.");
        Assert.True(urbanBuildings.Count(b => b.Archetype == BuildingArchetype.CivicTownHall) <= 1, "Duplicate Civic Town Halls in Bruckenfeld.");
    }

    [Fact]
    public void Highways_NeverCrossAirfieldRunways()
    {
        var map = TheaterGenerator.CreateDefaultTheater();
        foreach (var afb in map.Installations.Where(i => i.Kind == InstallationKind.Airfield))
        {
            double cos = Math.Cos(afb.OrientationRadians);
            double sin = Math.Sin(afb.OrientationRadians);
            for (double along = -450.0; along <= 450.0; along += 30.0)
            {
                var p = afb.Position.Offset(along * cos, along * sin);
                Assert.True(map.DistanceToNearestRoadEdge(p) >= 25.0,
                    $"Highway crosses {afb.Name} runway near along={along}m.");
            }
        }
    }

    [Fact]
    public void TheaterSimulation_StartsAtEdges_AdvancesWithAi_AndExpandsDynamicBorders()
    {
        var map = TheaterGenerator.CreateDefaultTheater();
        var sim = new TheaterSimulation(map);

        Assert.Equal(4, sim.Divisions.Count);
        Assert.Equal(12, sim.Brigades.Count);
        Assert.Equal(36, sim.Battalions.Count);
        Assert.Equal(72, sim.Companies.Count);
        Assert.Equal(216, sim.Platoons.Count);
        Assert.Equal(72, sim.Columns.Count);
        Assert.True(sim.TotalUnitCount >= 2_000, $"Expected 2,000+ units, got {sim.TotalUnitCount}");

        // Verify hourly GameClock starts at Day 1, 06:00
        Assert.Equal("DAY 1  06:00  (T+0h)", sim.Clock.FormatHourlyDisplay());

        // Time 0: Valdoria starts on the west edge, Korsenia on the east edge, center is unclaimed
        Assert.All(sim.Divisions.Where(d => d.Faction == FactionId.Valdoria), d => Assert.True(d.Position.X < 6_000.0));
        Assert.All(sim.Divisions.Where(d => d.Faction == FactionId.Korsenia), d => Assert.True(d.Position.X > 26_000.0));
        Assert.Equal(FactionId.Neutral, sim.Territory.SampleOwner(map.PrimaryFlashpoint));

        double initialVldPct = sim.Territory.ValdoriaControlPct;
        double initialKrsPct = sim.Territory.KorseniaControlPct;
        double initialVldDivX = sim.Divisions.First(d => d.Faction == FactionId.Valdoria).Position.X;
        double initialKrsDivX = sim.Divisions.First(d => d.Faction == FactionId.Korsenia).Position.X;

        // Simulate 10 operational hours in 0.1h increments (100 ticks) within frame budget
        var sw = Stopwatch.StartNew();
        for (int step = 0; step < 100; step++)
        {
            double dtH = sim.Clock.AdvanceSimulatedHours(0.1);
            sim.TickSimulatedHours(dtH, ZoomLevel.A, map.Bounds);
        }
        sw.Stop();

        double afterVldDivX = sim.Divisions.First(d => d.Faction == FactionId.Valdoria).Position.X;
        double afterKrsDivX = sim.Divisions.First(d => d.Faction == FactionId.Korsenia).Position.X;

        Assert.True(afterVldDivX > initialVldDivX + 2_000.0, "Valdoria AI should advance eastward.");
        Assert.True(afterKrsDivX < initialKrsDivX - 2_000.0, "Korsenia AI should advance westward.");
        Assert.True(sim.Territory.ValdoriaControlPct > initialVldPct + 10.0, "Valdoria dynamic border should expand.");
        Assert.True(sim.Territory.KorseniaControlPct > initialKrsPct + 10.0, "Korsenia dynamic border should expand.");
        Assert.Equal("DAY 1  16:00  (T+10h)", sim.Clock.FormatHourlyDisplay());
        Assert.True(sw.ElapsedMilliseconds < 1_000, $"100 AI/territory ticks took {sw.ElapsedMilliseconds}ms, exceeding budget.");
    }

    [Fact]
    public void MovementModel_EnforcesUnitType_FormationSize_AndTerrainSpeedDifferences()
    {
        var map = TheaterGenerator.CreateDefaultTheater();
        var highwayPt = map.Roads.First(r => r.IsHighway).Points[2];
        var railPt = map.Rails[0].Points[2];

        // 1. Unit category speeds: Infantry < Artillery < Tank < IFV
        Assert.True(MovementModel.GetUnitBaseSpeedKmh(UnitCategory.InfantrySquad) < MovementModel.GetUnitBaseSpeedKmh(UnitCategory.Artillery));
        Assert.True(MovementModel.GetUnitBaseSpeedKmh(UnitCategory.Artillery) < MovementModel.GetUnitBaseSpeedKmh(UnitCategory.Tank));
        Assert.True(MovementModel.GetUnitBaseSpeedKmh(UnitCategory.Tank) < MovementModel.GetUnitBaseSpeedKmh(UnitCategory.Ifv));

        // 2. Formation size penalty: larger battalion is strictly slower than smaller battalion
        var smallBn = MovementModel.EvaluateSpeed(map, highwayPt, UnitCategory.Tank, battalionUnitCount: 24);
        var largeBn = MovementModel.EvaluateSpeed(map, highwayPt, UnitCategory.Tank, battalionUnitCount: 96);
        Assert.True(largeBn.EffectiveKmh < smallBn.EffectiveKmh * 0.75, $"Large bn ({largeBn.EffectiveKmh:F1}) should be slower than small bn ({smallBn.EffectiveKmh:F1}).");

        // 3. Terrain/infrastructure speed ordering: Rail > Highway > Plains > Forest > RiverFord
        Assert.Equal(TerrainSurfaceType.Rail, MovementModel.EvaluateSurface(map, railPt));
        Assert.Equal(TerrainSurfaceType.Highway, MovementModel.EvaluateSurface(map, highwayPt));
        Assert.True(MovementModel.GetTerrainSpeedMultiplier(TerrainSurfaceType.Rail, UnitCategory.Tank)
                  > MovementModel.GetTerrainSpeedMultiplier(TerrainSurfaceType.Highway, UnitCategory.Tank));
        Assert.True(MovementModel.GetTerrainSpeedMultiplier(TerrainSurfaceType.Highway, UnitCategory.Tank)
                  > MovementModel.GetTerrainSpeedMultiplier(TerrainSurfaceType.Plains, UnitCategory.Tank));
        Assert.True(MovementModel.GetTerrainSpeedMultiplier(TerrainSurfaceType.Plains, UnitCategory.Tank)
                  > MovementModel.GetTerrainSpeedMultiplier(TerrainSurfaceType.Forest, UnitCategory.Tank));
        Assert.True(MovementModel.GetTerrainSpeedMultiplier(TerrainSurfaceType.Forest, UnitCategory.Tank)
                  > MovementModel.GetTerrainSpeedMultiplier(TerrainSurfaceType.RiverFord, UnitCategory.Tank));
    }

    [Fact]
    public void Structures_StartUnconverted_WithComposableEligibleProperties()
    {
        var map = TheaterGenerator.CreateDefaultTheater();
        var bruckenfeld = map.Settlements.First(s => s.Id == "vld_bruckenfeld");
        var streamer = new ChunkStreamer(map);
        streamer.Update(WorldBounds.FromCenterAndSize(bruckenfeld.Center, 800, 800), streamingEnabled: true);

        var buildings = streamer.LoadedChunks.Values.SelectMany(c => c.Buildings).ToList();
        Assert.NotEmpty(buildings);
        Assert.All(buildings, b => Assert.Equal(BuildingConversionTrait.None, b.ActiveConversions));
        Assert.Contains(buildings, b => b.EligibleConversions.HasFlag(BuildingConversionTrait.ReinforceableShelter));
        Assert.Contains(buildings, b => b.EligibleConversions.HasFlag(BuildingConversionTrait.CommsAndEwRelay));
        Assert.Contains(buildings, b => b.EligibleConversions.HasFlag(BuildingConversionTrait.VehicleConcealmentBay));
        Assert.Contains(buildings, b => b.EligibleConversions.HasFlag(BuildingConversionTrait.FieldMedicalCamp));
    }
}
