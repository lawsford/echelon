using Echelon.Core.Map;
using Echelon.Core.World;

namespace Echelon.Core.Oob;

public enum UnitBranch
{
    Armor,
    MechanizedInfantry,
    Artillery,
    AirDefense,
    Recon
}

public enum UnitCategory
{
    Tank,
    Ifv,
    Artillery,
    InfantrySquad
}

public sealed record DivisionNode(
    string Id,
    string Name,
    string Designation,
    FactionId Faction,
    UnitBranch Branch,
    WorldPos2D Position,
    IReadOnlyList<string> BrigadeIds);

public sealed record BrigadeNode(
    string Id,
    string Name,
    string Designation,
    string DivisionId,
    FactionId Faction,
    UnitBranch Branch,
    WorldPos2D Position,
    IReadOnlyList<string> BattalionIds);

public sealed record BattalionNode(
    string Id,
    string Name,
    string BrigadeId,
    FactionId Faction,
    UnitBranch Branch,
    WorldPos2D Position);

/// <summary>
/// Level D visual aggregate: an advancing tank column or infantry unit cluster.
/// </summary>
public sealed class ColumnCluster
{
    public string Id { get; }
    public string BattalionId { get; }
    public FactionId Faction { get; }
    public UnitCategory PrimaryCategory { get; }
    public WorldPos2D HomePos { get; }
    public WorldPos2D CurrentPos { get; set; }
    public double HeadingRadians { get; set; }
    public double PatrolPhase { get; set; }
    public int UnitStartIndex { get; }
    public int UnitCount { get; }

    public ColumnCluster(
        string id,
        string battalionId,
        FactionId faction,
        UnitCategory primaryCategory,
        WorldPos2D homePos,
        double headingRadians,
        int unitStartIndex,
        int unitCount)
    {
        Id = id;
        BattalionId = battalionId;
        Faction = faction;
        PrimaryCategory = primaryCategory;
        HomePos = homePos;
        CurrentPos = homePos;
        HeadingRadians = headingRadians;
        UnitStartIndex = unitStartIndex;
        UnitCount = unitCount;
    }
}

/// <summary>
/// Data-oriented Level E individual tactical unit (stored in a flat array for cache-friendly updates & GPU instancing).
/// </summary>
public struct TacticalUnit
{
    public int Id;
    public FactionId Faction;
    public UnitCategory Category;
    public WorldPos2D HomePos;
    public WorldPos2D Position;
    public float HeadingRadians;
    public float TurretYawRadians;
    public float FireCooldownSeconds;
    public float RespawnTimerSeconds;
    public bool IsDestroyed;
    public float Health;
}

public struct ProjectileVisual
{
    public WorldPos2D Start;
    public WorldPos2D End;
    public float StartY;
    public float EndY;
    public float ArcHeightMeters;
    public float ElapsedSeconds;
    public float DurationSeconds;
    public FactionId Faction;
    public bool IsArtillery;
    public int TargetUnitIndex;
}

public struct ExplosionVisual
{
    public WorldPos2D Position;
    public float ElevationY;
    public float RadiusMeters;
    public float ElapsedSeconds;
    public float DurationSeconds;
}
