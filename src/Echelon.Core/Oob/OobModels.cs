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

public enum AiOrderState
{
    AdvancingToContact,
    EngagedOnFrontline
}

public sealed class DivisionNode
{
    public string Id { get; }
    public string Name { get; }
    public string Designation { get; }
    public FactionId Faction { get; }
    public UnitBranch Branch { get; }
    public WorldPos2D Position { get; set; }
    public IReadOnlyList<int> BrigadeIndices { get; }

    public DivisionNode(string id, string name, string designation, FactionId faction, UnitBranch branch,
        WorldPos2D position, IReadOnlyList<int> brigadeIndices)
    {
        Id = id; Name = name; Designation = designation; Faction = faction;
        Branch = branch; Position = position; BrigadeIndices = brigadeIndices;
    }
}

public sealed class BrigadeNode
{
    public string Id { get; }
    public string Name { get; }
    public string Designation { get; }
    public int DivisionIndex { get; }
    public FactionId Faction { get; }
    public UnitBranch Branch { get; }
    public WorldPos2D Position { get; set; }
    public IReadOnlyList<int> BattalionIndices { get; }

    public BrigadeNode(string id, string name, string designation, int divisionIndex, FactionId faction,
        UnitBranch branch, WorldPos2D position, IReadOnlyList<int> battalionIndices)
    {
        Id = id; Name = name; Designation = designation; DivisionIndex = divisionIndex;
        Faction = faction; Branch = branch; Position = position; BattalionIndices = battalionIndices;
    }
}

public sealed class BattalionNode
{
    public string Id { get; }
    public string Name { get; }
    public int DivisionIndex { get; }
    public int BrigadeIndex { get; }
    public FactionId Faction { get; }
    public UnitBranch Branch { get; }
    public UnitCategory PrimaryCategory { get; }
    public WorldPos2D Position { get; set; }
    public int TotalUnitCount { get; }
    public IReadOnlyList<int> CompanyIndices { get; }
    public AiOrderState AiState { get; set; } = AiOrderState.AdvancingToContact;
    public MovementSpeedBreakdown LastSpeed { get; set; }
    public double HeadingRadians { get; set; }

    public BattalionNode(string id, string name, int divisionIndex, int brigadeIndex, FactionId faction,
        UnitBranch branch, UnitCategory primaryCategory, WorldPos2D position, int totalUnitCount,
        IReadOnlyList<int> companyIndices)
    {
        Id = id; Name = name; DivisionIndex = divisionIndex; BrigadeIndex = brigadeIndex;
        Faction = faction; Branch = branch; PrimaryCategory = primaryCategory;
        Position = position; TotalUnitCount = totalUnitCount; CompanyIndices = companyIndices;
    }
}

public sealed class CompanyNode
{
    public string Id { get; }
    public string Name { get; }
    public int DivisionIndex { get; }
    public int BrigadeIndex { get; }
    public int BattalionIndex { get; }
    public FactionId Faction { get; }
    public UnitCategory PrimaryCategory { get; }
    public WorldPos2D Position { get; set; }
    public int UnitCount { get; }
    public IReadOnlyList<int> PlatoonIndices { get; }

    public CompanyNode(string id, string name, int divisionIndex, int brigadeIndex, int battalionIndex,
        FactionId faction, UnitCategory primaryCategory, WorldPos2D position, int unitCount,
        IReadOnlyList<int> platoonIndices)
    {
        Id = id; Name = name; DivisionIndex = divisionIndex; BrigadeIndex = brigadeIndex;
        BattalionIndex = battalionIndex; Faction = faction; PrimaryCategory = primaryCategory;
        Position = position; UnitCount = unitCount; PlatoonIndices = platoonIndices;
    }
}

public sealed class PlatoonNode
{
    public string Id { get; }
    public string Name { get; }
    public int DivisionIndex { get; }
    public int BrigadeIndex { get; }
    public int BattalionIndex { get; }
    public int CompanyIndex { get; }
    public FactionId Faction { get; }
    public UnitCategory Category { get; }
    public WorldPos2D Position { get; set; }
    public int UnitStartIndex { get; }
    public int UnitCount { get; }

    public PlatoonNode(string id, string name, int divisionIndex, int brigadeIndex, int battalionIndex,
        int companyIndex, FactionId faction, UnitCategory category, WorldPos2D position,
        int unitStartIndex, int unitCount)
    {
        Id = id; Name = name; DivisionIndex = divisionIndex; BrigadeIndex = brigadeIndex;
        BattalionIndex = battalionIndex; CompanyIndex = companyIndex; Faction = faction;
        Category = category; Position = position; UnitStartIndex = unitStartIndex; UnitCount = unitCount;
    }
}

/// <summary>
/// Level D visual aggregate corresponding 1:1 with a Company moving along the terrain/roads.
/// </summary>
public sealed class ColumnCluster
{
    public string Id { get; }
    public int BattalionIndex { get; }
    public int CompanyIndex { get; }
    public FactionId Faction { get; }
    public UnitCategory PrimaryCategory { get; }
    public WorldPos2D HomePos { get; }
    public WorldPos2D CurrentPos { get; set; }
    public double HeadingRadians { get; set; }
    public int UnitStartIndex { get; }
    public int UnitCount { get; }
    public MovementSpeedBreakdown LastSpeed { get; set; }
    public AiOrderState AiState { get; set; } = AiOrderState.AdvancingToContact;

    public ColumnCluster(
        string id,
        int battalionIndex,
        int companyIndex,
        FactionId faction,
        UnitCategory primaryCategory,
        WorldPos2D homePos,
        double headingRadians,
        int unitStartIndex,
        int unitCount)
    {
        Id = id;
        BattalionIndex = battalionIndex;
        CompanyIndex = companyIndex;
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
/// Data-oriented Level E individual tactical unit stored in a flat array for fast updates & GPU instancing.
/// </summary>
public struct TacticalUnit
{
    public int Id;
    public FactionId Faction;
    public UnitCategory Category;
    public int DivisionIndex;
    public int BrigadeIndex;
    public int BattalionIndex;
    public int CompanyIndex;
    public int PlatoonIndex;
    public int ColumnIndex;
    public WorldPos2D OffsetInCompany;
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
