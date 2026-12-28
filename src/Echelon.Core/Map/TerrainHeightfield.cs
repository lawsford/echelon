using Echelon.Core.World;

namespace Echelon.Core.Map;

/// <summary>
/// Regular elevation grid covering the whole theater. The renderer draws exactly these triangles, and
/// <see cref="SampleElevation"/> interpolates across exactly the same triangles, so buildings, roads and units
/// placed with it can never float above or sink below the visible ground.
/// </summary>
public sealed class TerrainHeightfield
{
    public const double CellSizeMeters = 32.0;
    public const int Columns = (int)(TheaterMap.TheaterWidthMeters / CellSizeMeters);
    public const int Rows = (int)(TheaterMap.TheaterDepthMeters / CellSizeMeters);

    private readonly float[] _elevations;

    private TerrainHeightfield(float[] elevations) => _elevations = elevations;

    public static TerrainHeightfield Bake(TheaterMap map)
    {
        var elevations = new float[(Columns + 1) * (Rows + 1)];
        Parallel.For(0, Rows + 1, iz =>
        {
            for (int ix = 0; ix <= Columns; ix++)
                elevations[iz * (Columns + 1) + ix] = (float)map.SampleElevationMeters(VertexPosition(ix, iz));
        });
        return new TerrainHeightfield(elevations);
    }

    public static WorldPos2D VertexPosition(int ix, int iz) => new(ix * CellSizeMeters, iz * CellSizeMeters);

    public float VertexElevation(int ix, int iz) => _elevations[iz * (Columns + 1) + ix];

    /// <summary>
    /// Elevation (meters) on the triangulated surface. Each cell is split along its (0,0)-(1,1) diagonal.
    /// </summary>
    public double SampleElevation(WorldPos2D pos)
    {
        double gx = Math.Clamp(pos.X / CellSizeMeters, 0.0, Columns);
        double gz = Math.Clamp(pos.Z / CellSizeMeters, 0.0, Rows);
        int ix = Math.Min((int)gx, Columns - 1);
        int iz = Math.Min((int)gz, Rows - 1);
        double fx = gx - ix;
        double fz = gz - iz;

        double h00 = VertexElevation(ix, iz);
        double h11 = VertexElevation(ix + 1, iz + 1);
        if (fx >= fz)
        {
            double h10 = VertexElevation(ix + 1, iz);
            return h00 + fx * (h10 - h00) + fz * (h11 - h10);
        }

        double h01 = VertexElevation(ix, iz + 1);
        return h00 + fz * (h01 - h00) + fx * (h11 - h01);
    }
}
