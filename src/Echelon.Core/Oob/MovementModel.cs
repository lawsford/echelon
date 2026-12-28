using Echelon.Core.Map;
using Echelon.Core.World;

namespace Echelon.Core.Oob;

public enum TerrainSurfaceType
{
    Rail,
    Highway,
    Bridge,
    MainRoad,
    UrbanStreet,
    Plains,
    Forest,
    Highlands,
    RiverFord
}

public readonly record struct MovementSpeedBreakdown(
    TerrainSurfaceType Surface,
    double BaseKmh,
    double FormationSizeFactor,
    double TerrainMultiplier,
    double EffectiveKmh)
{
    public double EffectiveMetersPerHour => EffectiveKmh * 1_000.0;
}

/// <summary>
/// Evaluates realistic operational movement speeds (km/h) based on:
/// 1. Unit category (Infantry slowest, Tanks/Artillery medium, IFVs fastest)
/// 2. Formation size (Larger battalions move slower)
/// 3. Underlying infrastructure & terrain (Rail > Highway > Bridge/Road > Urban > Plains > Highlands > Forest > River Ford)
/// </summary>
public static class MovementModel
{
    public static double GetUnitBaseSpeedKmh(UnitCategory category) => category switch
    {
        UnitCategory.InfantrySquad => 6.0,   // Dismounted / foot march
        UnitCategory.Artillery => 40.0,      // Self-propelled howitzer columns
        UnitCategory.Tank => 48.0,           // Main battle tank columns
        UnitCategory.Ifv => 58.0,            // Wheeled/tracked infantry fighting vehicles
        _ => 24.0
    };

    /// <summary>
    /// Larger battalions incur higher coordination & road-column friction, slowing march rate.
    /// 24 units = 1.00x, 60 units = 0.77x, 100 units = 0.62x, 120 units = 0.56x.
    /// </summary>
    public static double GetFormationSizeFactor(int battalionUnitCount)
    {
        int excess = Math.Max(0, battalionUnitCount - 24);
        return Math.Clamp(1.0 / (1.0 + 0.0082 * excess), 0.45, 1.0);
    }

    public static TerrainSurfaceType EvaluateSurface(TheaterMap map, WorldPos2D pos)
    {
        double riverDist = Math.Abs(map.GetRiverSignedDistance(pos));
        bool onBridgeSpan = riverDist <= TheaterMap.RiverHalfWidthMeters + 16.0;

        // Check rail corridor first (highest strategic speed)
        if (map.DistanceToNearestRailEdge(pos) <= 14.0)
            return onBridgeSpan ? TerrainSurfaceType.Bridge : TerrainSurfaceType.Rail;

        // Check highway vs main road
        var (roadDist, isHighway) = map.QueryNearestRoad(pos);
        if (roadDist <= 14.0)
        {
            if (onBridgeSpan) return TerrainSurfaceType.Bridge;
            return isHighway ? TerrainSurfaceType.Highway : TerrainSurfaceType.MainRoad;
        }

        // Non-bridge river channel
        if (onBridgeSpan)
            return TerrainSurfaceType.RiverFord;

        // Urban street network
        if (map.GetUrbanDensity(pos) >= 0.40)
            return TerrainSurfaceType.UrbanStreet;

        // Dense woodland
        if (map.GetForestDensity(pos) >= 0.35)
            return TerrainSurfaceType.Forest;

        // Steep or high alpine terrain
        double elev = map.Heightfield.SampleElevation(pos);
        if (elev >= 130.0)
            return TerrainSurfaceType.Highlands;

        return TerrainSurfaceType.Plains;
    }

    public static double GetTerrainSpeedMultiplier(TerrainSurfaceType surface, UnitCategory category)
    {
        bool isInfantry = category == UnitCategory.InfantrySquad;
        return surface switch
        {
            TerrainSurfaceType.Rail => isInfantry ? 1.15 : 1.30,
            TerrainSurfaceType.Highway => 1.00,
            TerrainSurfaceType.Bridge => 0.85,
            TerrainSurfaceType.MainRoad => 0.82,
            TerrainSurfaceType.UrbanStreet => isInfantry ? 0.90 : 0.72,
            TerrainSurfaceType.Plains => isInfantry ? 0.75 : 0.55,
            TerrainSurfaceType.Highlands => isInfantry ? 0.58 : 0.38,
            TerrainSurfaceType.Forest => isInfantry ? 0.60 : 0.30,
            TerrainSurfaceType.RiverFord => isInfantry ? 0.25 : 0.14,
            _ => 0.55
        };
    }

    public static MovementSpeedBreakdown EvaluateSpeed(TheaterMap map, WorldPos2D pos, UnitCategory category, int battalionUnitCount)
    {
        var surface = EvaluateSurface(map, pos);
        double baseKmh = GetUnitBaseSpeedKmh(category);
        double sizeFactor = GetFormationSizeFactor(battalionUnitCount);
        double terrainMul = GetTerrainSpeedMultiplier(surface, category);
        double effective = Math.Max(0.8, baseKmh * sizeFactor * terrainMul);
        return new MovementSpeedBreakdown(surface, baseKmh, sizeFactor, terrainMul, effective);
    }

    public static string FormatSurfaceName(TerrainSurfaceType surface) => surface switch
    {
        TerrainSurfaceType.Rail => "Rail Corridor",
        TerrainSurfaceType.Highway => "Highway",
        TerrainSurfaceType.Bridge => "River Bridge",
        TerrainSurfaceType.MainRoad => "Main Road",
        TerrainSurfaceType.UrbanStreet => "Urban Street",
        TerrainSurfaceType.Plains => "Open Plains",
        TerrainSurfaceType.Forest => "Dense Forest",
        TerrainSurfaceType.Highlands => "Highlands",
        TerrainSurfaceType.RiverFord => "River Bank / Ford",
        _ => surface.ToString()
    };
}
