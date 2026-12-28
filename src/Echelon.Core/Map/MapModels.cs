using Echelon.Core.World;

namespace Echelon.Core.Map;

public enum FactionId
{
    Neutral = 0,
    Valdoria = 1,   // Western NATO-doctrine 2020s force
    Korsenia = 2    // Eastern modernized 2020s force
}

public enum SettlementTier
{
    MajorCity = 0,  // Visible from Level A
    Town = 1,       // Visible from Level B
    Village = 2     // Visible from Level B
}

public enum DistrictKind
{
    Government,
    Commercial,
    Industrial,
    Residential
}

public enum InstallationKind
{
    CommandCenter,  // Visible from Level A
    Airfield,       // Visible from Level C
    SupplyCamp,     // Visible from Level C
    LogisticsDepot  // Visible from Level C
}

public enum BuildingArchetype
{
    CornerMansardL = 0,       // 01: L-shaped 4-story mansard corner block
    GothicChurch = 1,         // 02: Historic stone Gothic church + spire
    ModernGlassOffice = 2,    // 03: 2020s 6-story glass curtain-wall office
    SolarModernApartment = 3, // 04: 2020s white/wood apartment + rooftop solar panels
    BrickRowhousePair = 4,    // 05: Stepped pair of historic red-brick townhouses
    PrecastPanelBlock = 5,    // 06: 6-story precast concrete apartment block
    CivicTownHall = 6,        // 07: Neo-classical limestone civic hall + clock cupola
    RetailSupermarket = 7,    // 08: Modern 1-story retail supermarket + parking apron
    CornerLimestoneBlock = 8  // 09: L-shaped 5-story pale limestone corner block
}

public enum BuildingDamageState
{
    Intact = 0,
    Damaged = 1,
    Ruined = 2,
    Rubble = 3
}

public enum BuildingKind
{
    Residential,
    HighRise,
    Warehouse,
    Industrial,
    MilitaryBunker,
    Hangar
}

[Flags]
public enum BuildingTacticalTrait
{
    None = 0,
    SniperNest = 1 << 0,
    AmmoDepot = 1 << 1,
    ForwardBase = 1 << 2
}

/// <summary>
/// Finalized 7 composable structure conversion properties.
/// Buildings start with ActiveConversions = None and must be converted during gameplay.
/// </summary>
[Flags]
public enum BuildingConversionTrait
{
    None = 0,
    SniperOverlook = 1 << 0,
    AmmoLogisticsDepot = 1 << 1,
    ForwardCommandPost = 1 << 2,
    ReinforceableShelter = 1 << 3,
    CommsAndEwRelay = 1 << 4,
    VehicleConcealmentBay = 1 << 5,
    FieldMedicalCamp = 1 << 6
}

public sealed record CountryDefinition(
    FactionId Faction,
    string Name,
    string Code,
    string DoctrineSummary,
    WorldPos2D LabelCenter,
    IReadOnlyList<WorldPos2D> BorderPolygon);

public sealed record Settlement(
    string Id,
    string Name,
    FactionId Owner,
    SettlementTier Tier,
    WorldPos2D Center,
    double RadiusMeters,
    int Population);

public sealed record CityDistrict(
    string Id,
    string Name,
    string SettlementId,
    FactionId Owner,
    DistrictKind Kind,
    WorldPos2D Center,
    double RadiusMeters);

public sealed record MilitaryInstallation(
    string Id,
    string Name,
    FactionId Owner,
    InstallationKind Kind,
    WorldPos2D Position,
    double RadiusMeters,
    double OrientationRadians);

public sealed record RoadPolyline(
    string Id,
    string Name,
    bool IsHighway,
    double WidthMeters,
    IReadOnlyList<WorldPos2D> Points);

public sealed record RailPolyline(
    string Id,
    string Name,
    double WidthMeters,
    IReadOnlyList<WorldPos2D> Points);

public sealed record RiverPolyline(
    string Id,
    string Name,
    double WidthMeters,
    IReadOnlyList<WorldPos2D> Points);

public sealed record BuildingInstance(
    ulong Id,
    WorldPos2D Position,
    float WidthMeters,
    float DepthMeters,
    float HeightMeters,
    float RotationRadians,
    BuildingKind Kind,
    BuildingTacticalTrait TacticalTraits,
    FactionId Owner,
    BuildingArchetype Archetype = BuildingArchetype.BrickRowhousePair,
    BuildingDamageState DamageState = BuildingDamageState.Intact,
    BuildingConversionTrait EligibleConversions = BuildingConversionTrait.None,
    BuildingConversionTrait ActiveConversions = BuildingConversionTrait.None,
    string SettlementId = "");

public sealed record TrenchSegment(
    ulong Id,
    WorldPos2D Start,
    WorldPos2D End,
    float WidthMeters,
    FactionId Owner);

public sealed record LocalRoadSegment(
    WorldPos2D Start,
    WorldPos2D End,
    float WidthMeters);

public enum TreeKind
{
    Conifer,
    Broadleaf
}

public sealed record TreeCluster(
    WorldPos2D Position,
    float RadiusMeters,
    float HeightMeters,
    TreeKind Kind = TreeKind.Conifer);

public sealed class ChunkData
{
    public ChunkCoord Coord { get; }
    public WorldBounds Bounds { get; }
    public IReadOnlyList<BuildingInstance> Buildings { get; }
    public IReadOnlyList<TrenchSegment> Trenches { get; }
    public IReadOnlyList<LocalRoadSegment> LocalRoads { get; }
    public IReadOnlyList<TreeCluster> Trees { get; }

    public ChunkData(
        ChunkCoord coord,
        WorldBounds bounds,
        IReadOnlyList<BuildingInstance> buildings,
        IReadOnlyList<TrenchSegment> trenches,
        IReadOnlyList<LocalRoadSegment> localRoads,
        IReadOnlyList<TreeCluster> trees)
    {
        Coord = coord;
        Bounds = bounds;
        Buildings = buildings;
        Trenches = trenches;
        LocalRoads = localRoads;
        Trees = trees;
    }
}

public sealed class TheaterMap
{
    public const double TheaterWidthMeters = 32_000.0;
    public const double TheaterDepthMeters = 20_000.0;
    public const double ChunkSizeMeters = 256.0;

    /// <summary>Half the water surface width of the Vorn River (meters from centerline to shoreline).</summary>
    public const double RiverHalfWidthMeters = 47.5;
    /// <summary>Constant water surface elevation of the Vorn River (same units as <see cref="SampleElevationMeters"/>).</summary>
    public const double RiverWaterLevelMeters = 5.0;
    /// <summary>Distance beyond the shoreline over which the carved bank rises back up to the valley floor.</summary>
    public const double RiverBankWidthMeters = 110.0;

    /// <summary>Extent of the two nations; everything outside is neutral alpine margin.</summary>
    public static readonly WorldBounds NationBounds =
        new(2_200.0, TheaterWidthMeters - 2_200.0, 1_800.0, TheaterDepthMeters - 1_800.0);

    private readonly Lazy<TerrainHeightfield> _heightfield;

    public ulong Seed { get; }
    public WorldBounds Bounds { get; }
    public IReadOnlyList<CountryDefinition> Countries { get; }
    public IReadOnlyList<Settlement> Settlements { get; }
    public IReadOnlyList<CityDistrict> Districts { get; }
    public IReadOnlyList<MilitaryInstallation> Installations { get; }
    public IReadOnlyList<RoadPolyline> Roads { get; }
    public IReadOnlyList<RailPolyline> Rails { get; }
    public IReadOnlyList<RiverPolyline> Rivers { get; }
    public IReadOnlyList<WorldPos2D> BorderLine { get; }

    /// <summary>Key tactical focus point on the contested border for Level D/E inspection.</summary>
    public WorldPos2D PrimaryFlashpoint { get; }

    /// <summary>Baked ground surface shared by the renderer and everything placed on top of it (built on first use).</summary>
    public TerrainHeightfield Heightfield => _heightfield.Value;

    public TheaterMap(
        ulong seed,
        WorldBounds bounds,
        IReadOnlyList<CountryDefinition> countries,
        IReadOnlyList<Settlement> settlements,
        IReadOnlyList<CityDistrict> districts,
        IReadOnlyList<MilitaryInstallation> installations,
        IReadOnlyList<RoadPolyline> roads,
        IReadOnlyList<RiverPolyline> rivers,
        IReadOnlyList<WorldPos2D> borderLine,
        WorldPos2D primaryFlashpoint,
        IReadOnlyList<RailPolyline>? rails = null)
    {
        Seed = seed;
        Bounds = bounds;
        Countries = countries;
        Settlements = settlements;
        Districts = districts;
        Installations = installations;
        Roads = roads;
        Rails = rails ?? Array.Empty<RailPolyline>();
        Rivers = rivers;
        BorderLine = borderLine;
        PrimaryFlashpoint = primaryFlashpoint;
        _heightfield = new Lazy<TerrainHeightfield>(() => TerrainHeightfield.Bake(this));
    }

    /// <summary>
    /// Border X coordinate (meters) as a smooth meandering curve down the center valley.
    /// </summary>
    public double GetBorderX(double z)
    {
        double t = z / TheaterDepthMeters;
        return 16_000.0
            + Math.Sin(t * Math.PI * 2.5 + 0.3) * 950.0
            + Math.Sin(t * Math.PI * 6.0) * 260.0;
    }

    /// <summary>
    /// Centerline X of the Vorn River. The river wanders up to 45 m either side of the political border,
    /// so anything that must stay dry has to test against this curve rather than <see cref="GetBorderX"/>.
    /// </summary>
    public double GetRiverCenterX(double z)
        => GetBorderX(z) + Math.Sin(z / TheaterDepthMeters * 28.8) * 45.0;

    /// <summary>
    /// Approximate perpendicular distance to the river centerline in meters (negative = west bank, positive = east bank).
    /// </summary>
    public double GetRiverSignedDistance(WorldPos2D pos)
    {
        double slope = (GetRiverCenterX(pos.Z + 1.0) - GetRiverCenterX(pos.Z - 1.0)) * 0.5;
        return (pos.X - GetRiverCenterX(pos.Z)) / Math.Sqrt(1.0 + slope * slope);
    }

    public FactionId GetTerritoryOwner(WorldPos2D pos)
    {
        // Outer margins stay neutral alpine borders so both Liechtenstein-sized nations read clearly
        if (!NationBounds.Contains(pos))
            return FactionId.Neutral;

        return pos.X < GetBorderX(pos.Z) ? FactionId.Valdoria : FactionId.Korsenia;
    }

    /// <summary>
    /// Deterministic elevation in meters (valley floor near river ~8-26 m, rolling hills ~60-140 m, outer peaks ~260 m+).
    /// The river channel is always below <see cref="RiverWaterLevelMeters"/> and its banks always end above it.
    /// </summary>
    public double SampleElevationMeters(WorldPos2D pos)
    {
        double distFromBorder = Math.Abs(pos.X - GetBorderX(pos.Z));
        double distFromRiver = Math.Abs(GetRiverSignedDistance(pos));

        // Broad valley trough around the Vorn River + Alpine foothills on the flanks
        double valleyFactor = Math.Clamp((distFromBorder - 220.0) / 7_500.0, 0.0, 1.0);
        double ridgeNoise = DeterministicHash.Fbm2D(pos.X * 0.00022, pos.Z * 0.00022, Seed ^ 0xA11CEUL, 4);
        double detailNoise = DeterministicHash.Fbm2D(pos.X * 0.0012, pos.Z * 0.0012, Seed ^ 0xB0B0UL, 3);

        // Edge mountain ring, opened up where the river valley leaves the theater
        double edgeX = Math.Max(0.0, Math.Max(3_500.0 - pos.X, pos.X - (TheaterWidthMeters - 3_500.0)) / 3_500.0);
        double edgeZ = Math.Max(0.0, Math.Max(2_600.0 - pos.Z, pos.Z - (TheaterDepthMeters - 2_600.0)) / 2_600.0);
        double alpineRim = Math.Max(edgeX, edgeZ) * 180.0 * SmoothStep(150.0, 2_200.0, distFromRiver);

        double land = 8.0 + valleyFactor * (75.0 + ridgeNoise * 135.0) + detailNoise * 18.0 + alpineRim;

        double bankT = SmoothStep(RiverHalfWidthMeters + 8.0, RiverHalfWidthMeters + RiverBankWidthMeters, distFromRiver);
        if (bankT >= 1.0)
            return land;

        double across = Math.Min(1.0, distFromRiver / RiverHalfWidthMeters);
        double bed = RiverWaterLevelMeters - 1.2 - 3.5 * (1.0 - across * across);
        return bed + (land - bed) * bankT;
    }

    /// <summary>
    /// Woodland cover 0..1. Drives both the terrain coloring and where individual trees are placed, so they always agree.
    /// </summary>
    public double GetForestDensity(WorldPos2D pos)
    {
        double noise = DeterministicHash.Fbm2D(pos.X * 0.0009, pos.Z * 0.0009, Seed ^ 0xF02E57UL, 4);
        double density = SmoothStep(0.51, 0.57, noise);
        if (density <= 0.0)
            return 0.0;

        density *= SmoothStep(RiverHalfWidthMeters + 45.0, RiverHalfWidthMeters + 130.0, Math.Abs(GetRiverSignedDistance(pos)));
        foreach (var s in Settlements)
            density *= SmoothStep(20.0, 160.0, DistanceBeyondSettlement(s, pos));
        foreach (var i in Installations)
            density *= SmoothStep(i.RadiusMeters, i.RadiusMeters + 80.0, pos.DistanceTo(i.Position));
        return density;
    }

    /// <summary>Built-up ground cover 0..1 (1 inside a settlement, fading out just past its edge).</summary>
    public double GetUrbanDensity(WorldPos2D pos)
    {
        double urban = 0.0;
        foreach (var s in Settlements)
            urban = Math.Max(urban, 1.0 - SmoothStep(-20.0, 45.0, DistanceBeyondSettlement(s, pos)));
        return urban;
    }

    /// <summary>Largest factor by which a settlement's irregular outline can exceed its nominal radius.</summary>
    public const double MaxSettlementReach = 1.10;

    /// <summary>
    /// Signed distance in meters to a settlement's edge (negative = inside). Outlines wander around the nominal
    /// radius so towns look grown rather than stamped out as circles.
    /// </summary>
    public double DistanceBeyondSettlement(Settlement s, WorldPos2D pos)
    {
        double dist = pos.DistanceTo(s.Center);
        if (dist > s.RadiusMeters * MaxSettlementReach + 200.0)
            return dist - s.RadiusMeters;

        double scale = 1.9 / s.RadiusMeters;
        double noise = DeterministicHash.Fbm2D(pos.X * scale, pos.Z * scale, Seed ^ 0x70E4UL, 3);
        return dist - s.RadiusMeters * Math.Clamp(0.42 + noise * 1.05, 0.68, MaxSettlementReach);
    }

    /// <summary>Clearance in meters from a point to the edge of the nearest highway or main road.</summary>
    public double DistanceToNearestRoadEdge(WorldPos2D pos) => QueryNearestRoad(pos).DistanceToEdge;

    /// <summary>Returns distance (meters) to the edge of the nearest road and whether that road is a highway.</summary>
    public (double DistanceToEdge, bool IsHighway) QueryNearestRoad(WorldPos2D pos)
    {
        double best = double.MaxValue;
        bool bestHighway = false;
        foreach (var road in Roads)
        {
            double d = DistanceToPolylineEdge(pos, road.Points, road.WidthMeters);
            if (d < best)
            {
                best = d;
                bestHighway = road.IsHighway;
            }
        }
        return (best, bestHighway);
    }

    /// <summary>Clearance in meters from a point to the edge of the nearest rail corridor.</summary>
    public double DistanceToNearestRailEdge(WorldPos2D pos)
    {
        double best = double.MaxValue;
        foreach (var rail in Rails)
            best = Math.Min(best, DistanceToPolylineEdge(pos, rail.Points, rail.WidthMeters));
        return best;
    }

    private static double DistanceToPolylineEdge(WorldPos2D pos, IReadOnlyList<WorldPos2D> pts, double widthMeters)
    {
        double best = double.MaxValue;
        double half = widthMeters * 0.5;
        for (int i = 0; i < pts.Count - 1; i++)
        {
            var a = pts[i];
            var ab = pts[i + 1] - a;
            var ap = pos - a;
            double lenSq = ab.X * ab.X + ab.Z * ab.Z;
            double t = lenSq < 1e-9 ? 0.0 : Math.Clamp((ap.X * ab.X + ap.Z * ab.Z) / lenSq, 0.0, 1.0);
            best = Math.Min(best, pos.DistanceTo(a + ab * t) - half);
        }
        return best;
    }

    private static double SmoothStep(double edge0, double edge1, double x)
    {
        double t = Math.Clamp((x - edge0) / (edge1 - edge0), 0.0, 1.0);
        return t * t * (3.0 - 2.0 * t);
    }
}