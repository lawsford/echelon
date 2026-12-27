namespace Echelon.Core.World;

/// <summary>
/// Canonical 64-bit world position in meters (X = East, Z = South).
/// Guarantees sub-millimeter precision from Liechtenstein (32 km) to Europe (4,000+ km).
/// </summary>
public readonly record struct WorldPos2D(double X, double Z)
{
    public static WorldPos2D Zero => new(0.0, 0.0);

    public double DistanceTo(WorldPos2D other)
    {
        double dx = X - other.X;
        double dz = Z - other.Z;
        return Math.Sqrt(dx * dx + dz * dz);
    }

    public double DistanceSquaredTo(WorldPos2D other)
    {
        double dx = X - other.X;
        double dz = Z - other.Z;
        return dx * dx + dz * dz;
    }

    public WorldPos2D Offset(double dx, double dz) => new(X + dx, Z + dz);

    public static WorldPos2D Lerp(WorldPos2D a, WorldPos2D b, double t)
        => new(a.X + (b.X - a.X) * t, a.Z + (b.Z - a.Z) * t);

    public static WorldPos2D operator +(WorldPos2D a, WorldPos2D b) => new(a.X + b.X, a.Z + b.Z);
    public static WorldPos2D operator -(WorldPos2D a, WorldPos2D b) => new(a.X - b.X, a.Z - b.Z);
    public static WorldPos2D operator *(WorldPos2D a, double s) => new(a.X * s, a.Z * s);
}

/// <summary>
/// Camera-relative single-precision 3D coordinate ready for GPU/Godot transforms.
/// </summary>
public readonly record struct LocalVec3(float X, float Y, float Z);

/// <summary>
/// Axis-aligned bounding box in 64-bit world meters.
/// </summary>
public readonly record struct WorldBounds(double MinX, double MaxX, double MinZ, double MaxZ)
{
    public double Width => MaxX - MinX;
    public double Depth => MaxZ - MinZ;
    public WorldPos2D Center => new((MinX + MaxX) * 0.5, (MinZ + MaxZ) * 0.5);

    public bool Contains(WorldPos2D pos)
        => pos.X >= MinX && pos.X <= MaxX && pos.Z >= MinZ && pos.Z <= MaxZ;

    public bool Intersects(WorldBounds other)
        => MinX <= other.MaxX && MaxX >= other.MinX && MinZ <= other.MaxZ && MaxZ >= other.MinZ;

    public WorldBounds Expand(double marginMeters)
        => new(MinX - marginMeters, MaxX + marginMeters, MinZ - marginMeters, MaxZ + marginMeters);

    public static WorldBounds FromCenterAndSize(WorldPos2D center, double width, double depth)
        => new(center.X - width * 0.5, center.X + width * 0.5, center.Z - depth * 0.5, center.Z + depth * 0.5);
}

/// <summary>
/// Integer coordinate of a square spatial streaming chunk.
/// </summary>
public readonly record struct ChunkCoord(int X, int Z)
{
    public WorldBounds ToWorldBounds(double chunkSizeMeters)
        => new(X * chunkSizeMeters, (X + 1) * chunkSizeMeters, Z * chunkSizeMeters, (Z + 1) * chunkSizeMeters);

    public static ChunkCoord FromWorldPos(WorldPos2D pos, double chunkSizeMeters)
        => new((int)Math.Floor(pos.X / chunkSizeMeters), (int)Math.Floor(pos.Z / chunkSizeMeters));
}

/// <summary>
/// Floating-origin conversion helpers keeping all GPU coordinates near (0, 0, 0).
/// </summary>
public static class FloatingOrigin
{
    public static LocalVec3 ToLocal(WorldPos2D worldPos, WorldPos2D origin, double elevationY = 0.0)
        => new((float)(worldPos.X - origin.X), (float)elevationY, (float)(worldPos.Z - origin.Z));

    public static WorldPos2D ToWorld(LocalVec3 localPos, WorldPos2D origin)
        => new(origin.X + localPos.X, origin.Z + localPos.Z);
}
