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
    BuildingDamageState DamageState = BuildingDamageState.Intact);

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

public sealed record TreeCluster(
    WorldPos2D Position,
    float RadiusMeters,
    float HeightMeters);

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

    public ulong Seed { get; }
    public WorldBounds Bounds { get; }
    public IReadOnlyList<CountryDefinition> Countries { get; }
    public IReadOnlyList<Settlement> Settlements { get; }
    public IReadOnlyList<CityDistrict> Districts { get; }
    public IReadOnlyList<MilitaryInstallation> Installations { get; }
    public IReadOnlyList<RoadPolyline> Roads { get; }
    public IReadOnlyList<RiverPolyline> Rivers { get; }
    public IReadOnlyList<WorldPos2D> BorderLine { get; }

    /// <summary>Key tactical focus point on the contested border for Level D/E inspection.</summary>
    public WorldPos2D PrimaryFlashpoint { get; }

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
        WorldPos2D primaryFlashpoint)
    {
        Seed = seed;
        Bounds = bounds;
        Countries = countries;
        Settlements = settlements;
        Districts = districts;
        Installations = installations;
        Roads = roads;
        Rivers = rivers;
        BorderLine = borderLine;
        PrimaryFlashpoint = primaryFlashpoint;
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

    public FactionId GetTerritoryOwner(WorldPos2D pos)
    {
        if (!Bounds.Contains(pos))
            return FactionId.Neutral;
        double bx = GetBorderX(pos.Z);
        // Keep outer margins (~2.2 km) as neutral alpine borders so both Liechtenstein-sized nations read clearly
        if (pos.X < 2_200.0 || pos.X > TheaterWidthMeters - 2_200.0 ||
            pos.Z < 1_800.0 || pos.Z > TheaterDepthMeters - 1_800.0)
            return FactionId.Neutral;

        return pos.X < bx ? FactionId.Valdoria : FactionId.Korsenia;
    }

    /// <summary>
    /// Deterministic elevation in meters (valley floor near river ~12 m, rolling hills ~60-140 m, outer peaks ~260 m).
    /// </summary>
    public double SampleElevationMeters(WorldPos2D pos)
    {
        double bx = GetBorderX(pos.Z);
        double distFromRiver = Math.Abs(pos.X - bx);

        // Broad valley trough around the Vorn River + Alpine foothills on the flanks
        double valleyFactor = Math.Clamp((distFromRiver - 220.0) / 7_500.0, 0.0, 1.0);
        double ridgeNoise = DeterministicHash.Fbm2D(pos.X * 0.00022, pos.Z * 0.00022, Seed ^ 0xA11CEUL, 4);
        double detailNoise = DeterministicHash.Fbm2D(pos.X * 0.0012, pos.Z * 0.0012, Seed ^ 0xB0B0UL, 3);

        // Edge mountain ring
        double edgeX = Math.Max(0.0, Math.Max(3_500.0 - pos.X, pos.X - (TheaterWidthMeters - 3_500.0)) / 3_500.0);
        double edgeZ = Math.Max(0.0, Math.Max(2_600.0 - pos.Z, pos.Z - (TheaterDepthMeters - 2_600.0)) / 2_600.0);
        double alpineRim = Math.Max(edgeX, edgeZ) * 180.0;

        double baseElev = 8.0 + valleyFactor * (75.0 + ridgeNoise * 135.0) + detailNoise * 18.0 + alpineRim;

        // Carve river channel smoothly
        if (distFromRiver < 160.0)
        {
            double riverCarve = 1.0 - distFromRiver / 160.0;
            baseElev -= riverCarve * riverCarve * 12.0;
        }

        return Math.Max(0.0, baseElev);
    }
}
