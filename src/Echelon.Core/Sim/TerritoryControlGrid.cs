using Echelon.Core.Map;
using Echelon.Core.World;

namespace Echelon.Core.Sim;

/// <summary>
/// Dynamic 200m-resolution territorial control grid covering the entire 32km x 20km theater.
/// Values range in [-1.0 .. +1.0]: -1 = Valdoria control, 0 = Unclaimed/Neutral, +1 = Korsenia control.
/// Starts at Time 0 strictly along the outer West/East theater edges and advances dynamically with units.
/// </summary>
public sealed class TerritoryControlGrid
{
    public const int Columns = 160;
    public const int Rows = 100;
    public const double CellWidthMeters = TheaterMap.TheaterWidthMeters / Columns;  // 200 m
    public const double CellDepthMeters = TheaterMap.TheaterDepthMeters / Rows;     // 200 m

    private readonly float[] _control = new float[Columns * Rows];
    public ReadOnlySpan<float> RawValues => _control;
    public int Version { get; private set; }

    public double ValdoriaControlPct { get; private set; }
    public double KorseniaControlPct { get; private set; }
    public double UnclaimedPct => Math.Max(0.0, 100.0 - ValdoriaControlPct - KorseniaControlPct);

    public TerritoryControlGrid()
    {
        InitializeEdgeBorders();
    }

    /// <summary>
    /// Time 0 state: Valdoria controls only the western entry edge, Korsenia only the eastern entry edge.
    /// </summary>
    public void InitializeEdgeBorders()
    {
        Array.Clear(_control);
        var n = TheaterMap.NationBounds;
        const double edgeDepthMeters = 1_650.0;

        for (int iz = 0; iz < Rows; iz++)
        {
            double wz = (iz + 0.5) * CellDepthMeters;
            if (wz < n.MinZ || wz > n.MaxZ) continue;

            for (int ix = 0; ix < Columns; ix++)
            {
                double wx = (ix + 0.5) * CellWidthMeters;
                if (wx >= n.MinX && wx <= n.MinX + edgeDepthMeters)
                    _control[iz * Columns + ix] = -1.0f;
                else if (wx <= n.MaxX && wx >= n.MaxX - edgeDepthMeters)
                    _control[iz * Columns + ix] = +1.0f;
            }
        }
        RecomputeStats();
        Version++;
    }

    public float SampleControl(WorldPos2D pos)
    {
        int ix = Math.Clamp((int)(pos.X / CellWidthMeters), 0, Columns - 1);
        int iz = Math.Clamp((int)(pos.Z / CellDepthMeters), 0, Rows - 1);
        return _control[iz * Columns + ix];
    }

    public FactionId SampleOwner(WorldPos2D pos)
    {
        float v = SampleControl(pos);
        if (v <= -0.20f) return FactionId.Valdoria;
        if (v >= +0.20f) return FactionId.Korsenia;
        return FactionId.Neutral;
    }

    /// <summary>
    /// Projects a moving formation's zone of control onto the grid, expanding or contesting territory dynamically.
    /// </summary>
    public void StampControl(WorldPos2D pos, FactionId faction, double radiusMeters, float deltaStrength)
    {
        if (faction == FactionId.Neutral) return;
        float sign = faction == FactionId.Valdoria ? -1.0f : +1.0f;
        var n = TheaterMap.NationBounds;

        int minX = Math.Max(0, (int)Math.Floor((pos.X - radiusMeters) / CellWidthMeters));
        int maxX = Math.Min(Columns - 1, (int)Math.Ceiling((pos.X + radiusMeters) / CellWidthMeters));
        int minZ = Math.Max(0, (int)Math.Floor((pos.Z - radiusMeters) / CellDepthMeters));
        int maxZ = Math.Min(Rows - 1, (int)Math.Ceiling((pos.Z + radiusMeters) / CellDepthMeters));
        double rSq = radiusMeters * radiusMeters;

        bool changed = false;
        for (int iz = minZ; iz <= maxZ; iz++)
        {
            double wz = (iz + 0.5) * CellDepthMeters;
            if (wz < n.MinZ || wz > n.MaxZ) continue;

            for (int ix = minX; ix <= maxX; ix++)
            {
                double wx = (ix + 0.5) * CellWidthMeters;
                if (wx < n.MinX || wx > n.MaxX) continue;

                double dx = wx - pos.X;
                double dz = wz - pos.Z;
                double dSq = dx * dx + dz * dz;
                if (dSq > rSq) continue;

                float falloff = 1.0f - (float)(Math.Sqrt(dSq) / radiusMeters);
                int idx = iz * Columns + ix;
                float prev = _control[idx];
                float next = Math.Clamp(prev + sign * deltaStrength * (0.35f + 0.65f * falloff), -1.0f, 1.0f);
                if (MathF.Abs(next - prev) > 1e-4f)
                {
                    _control[idx] = next;
                    changed = true;
                }
            }
        }

        if (changed) Version++;
    }

    public void RecomputeStats()
    {
        var n = TheaterMap.NationBounds;
        int totalPlayable = 0;
        int vld = 0;
        int krs = 0;

        for (int iz = 0; iz < Rows; iz++)
        {
            double wz = (iz + 0.5) * CellDepthMeters;
            if (wz < n.MinZ || wz > n.MaxZ) continue;
            for (int ix = 0; ix < Columns; ix++)
            {
                double wx = (ix + 0.5) * CellWidthMeters;
                if (wx < n.MinX || wx > n.MaxX) continue;
                totalPlayable++;
                float v = _control[iz * Columns + ix];
                if (v <= -0.20f) vld++;
                else if (v >= +0.20f) krs++;
            }
        }

        if (totalPlayable == 0) return;
        ValdoriaControlPct = 100.0 * vld / totalPlayable;
        KorseniaControlPct = 100.0 * krs / totalPlayable;
    }
}
