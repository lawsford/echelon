using System;
using System.Collections.Generic;
using Echelon.Core.Map;
using Echelon.Core.World;
using Godot;

namespace Echelon.GodotClient;

/// <summary>
/// Builds continuous ribbon geometry along map polylines: city streets and highways draped on the terrain,
/// the river surface, strategic map lines, and the bridges that carry roads over the Vorn River.
/// </summary>
public static class RibbonMeshBuilder
{
    public enum RoadKind { CityStreet = 0, MainRoad = 1, Highway = 2 }

    private readonly record struct PathPoint(WorldPos2D Pos, Vector2 Side, float Along)
    {
        public WorldPos2D At(float across) => Pos.Offset(Side.X * across, Side.Y * across);
    }

    private static readonly float[] LaneFractions = { -1f, -0.5f, 0f, 0.5f, 1f };
    private static readonly float[] BothSides = { -1f, 1f };

    private const float BridgeDeckClearance = 5.0f;
    private const float DeckThickness = 1.3f;
    private const double BridgeEnd = TheaterMap.RiverHalfWidthMeters + 14.0;
    private const double RampEnd = TheaterMap.RiverHalfWidthMeters + 105.0;

    public static float WaterY => (float)TheaterMap.RiverWaterLevelMeters * TerrainAtlasRenderer.ElevationVisualScale;

    /// <summary>Road surface hugging the terrain, rising onto a bridge deck wherever it crosses the river.</summary>
    public static void AppendRoad(MeshBuffers mesh, TheaterMap map, IReadOnlyList<WorldPos2D> points, float width, RoadKind kind, WorldPos2D origin)
    {
        var path = Resample(points, 8.0);
        float half = width * 0.5f;

        for (int i = 0; i < path.Count; i++)
        {
            var p = path[i];
            float lift = kind == RoadKind.CityStreet ? 0f : BridgeLift(map, p.Pos);
            float centerY = lift > 0f ? RoadY(map, p.Pos) : 0f;
            foreach (float lane in LaneFractions)
            {
                var pos = p.At(lane * half);
                float y = Mathf.Lerp(TerrainAtlasRenderer.SampleVisualY(map, pos), centerY, lift > 0f ? MathF.Min(1f, lift * 4f) : 0f);
                mesh.Add(ToLocal(pos, y, origin), Vector3.Up, new Vector2(lane * half, p.Along), new Vector2(half, (float)kind), Colors.White);
            }
            if (i > 0) mesh.ConnectRows(LaneFractions.Length);
        }
    }

    public static ArrayMesh BuildRiver(TheaterMap map, float halfWidth)
    {
        var mesh = new MeshBuffers();
        foreach (var river in map.Rivers)
        {
            var center = new List<WorldPos2D>();
            for (double z = 0.0; z <= TheaterMap.TheaterDepthMeters; z += 20.0)
                center.Add(new WorldPos2D(map.GetRiverCenterX(z), z));

            var path = Resample(center, 25.0);
            for (int i = 0; i < path.Count; i++)
            {
                var p = path[i];
                // Side is the flow direction turned 90 degrees, so turn it back
                var flow = new Color(p.Side.Y * 0.5f + 0.5f, -p.Side.X * 0.5f + 0.5f, 0f);
                foreach (float side in BothSides)
                    mesh.Add(ToLocal(p.At(side * halfWidth), WaterY, WorldPos2D.Zero), Vector3.Up, new Vector2(side * halfWidth, p.Along), Vector2.Zero, flow);
                if (i > 0) mesh.ConnectRows(2);
            }
        }
        return mesh.Commit();
    }

    /// <summary>Zero-width centerline that the atlas_line shader widens on the GPU to suit the current zoom.</summary>
    public static ArrayMesh BuildLine(TheaterMap map, IEnumerable<IReadOnlyList<WorldPos2D>> polylines)
    {
        var mesh = new MeshBuffers();
        foreach (var points in polylines)
        {
            var path = Resample(points, 60.0);
            for (int i = 0; i < path.Count; i++)
            {
                var p = path[i];
                float y = MathF.Max(WaterY, TerrainAtlasRenderer.SampleVisualY(map, p.Pos));
                var side = new Vector3(p.Side.X, 0f, p.Side.Y);
                mesh.Add(ToLocal(p.Pos, y, WorldPos2D.Zero), side, new Vector2(-1f, p.Along), Vector2.Zero, Colors.White);
                mesh.Add(ToLocal(p.Pos, y, WorldPos2D.Zero), side, new Vector2(1f, p.Along), Vector2.Zero, Colors.White);
                if (i > 0) mesh.ConnectRows(2);
            }
        }
        return mesh.Commit();
    }

    /// <summary>
    /// Structures for every road that crosses the river: concrete decks, parapets and piers, plus the earth
    /// embankments that carry the approaches up to deck height (separate so they can use the terrain material).
    /// </summary>
    public static (ArrayMesh Concrete, ArrayMesh Embankments) BuildBridges(TheaterMap map)
    {
        var concrete = new Color(0.66f, 0.64f, 0.60f);
        var concreteDark = new Color(0.50f, 0.49f, 0.46f);

        var st = BeginFlatShaded();
        var earth = BeginFlatShaded();

        foreach (var road in map.Roads)
        {
            var path = Resample(road.Points, 4.0);
            float half = (float)road.WidthMeters * 0.5f + 0.5f;
            float nextPier = float.NegativeInfinity;

            for (int i = 0; i < path.Count - 1; i++)
            {
                var a = path[i];
                var b = path[i + 1];
                double riverDist = Math.Abs(map.GetRiverSignedDistance(a.Pos));
                if (riverDist > RampEnd) continue;

                float ya = RoadY(map, a.Pos);
                float yb = RoadY(map, b.Pos);
                bool overWater = riverDist < BridgeEnd;

                foreach (float side in BothSides)
                {
                    if (overWater)
                    {
                        AddBeam(st, a, b, side * half, 0.45f, ya - DeckThickness, yb - DeckThickness, ya + 0.95f, yb + 0.95f, concrete);
                        continue;
                    }

                    // Grassy embankment sloping from the road edge down to natural ground
                    var topA = a.At(side * half);
                    var topB = b.At(side * half);
                    float groundA = TerrainAtlasRenderer.SampleVisualY(map, topA);
                    float groundB = TerrainAtlasRenderer.SampleVisualY(map, topB);
                    if (ya - groundA < 0.15f && yb - groundB < 0.15f) continue;
                    var footA = a.At(side * (half + MathF.Max(0f, ya - groundA) * 1.6f + 0.6f));
                    var footB = b.At(side * (half + MathF.Max(0f, yb - groundB) * 1.6f + 0.6f));
                    AddQuad(earth,
                        Local(topA, ya), Local(topB, yb),
                        Local(footB, TerrainAtlasRenderer.SampleVisualY(map, footB) - 0.6f),
                        Local(footA, TerrainAtlasRenderer.SampleVisualY(map, footA) - 0.6f),
                        Colors.White, flip: side < 0f);
                }

                if (overWater && riverDist < TheaterMap.RiverHalfWidthMeters - 4.0 && a.Along >= nextPier)
                {
                    nextPier = a.Along + 21f;
                    float bedY = TerrainAtlasRenderer.SampleVisualY(map, a.Pos) - 1f;
                    var pierEnd = a with { Pos = WorldPos2D.Lerp(a.Pos, b.Pos, 2.2 / Math.Max(0.1, a.Pos.DistanceTo(b.Pos))) };
                    AddBeam(st, a, pierEnd, 0f, half * 1.75f, bedY, bedY, ya - DeckThickness, ya - DeckThickness, concreteDark);
                }

                // Abutment wall closing the end of the embankment under the deck
                bool nextOverWater = Math.Abs(map.GetRiverSignedDistance(b.Pos)) < BridgeEnd;
                if (overWater != nextOverWater)
                {
                    float footY = TerrainAtlasRenderer.SampleVisualY(map, b.Pos) - 1.5f;
                    AddBeam(st, a, b, 0f, half * 2f + 1.6f, footY, footY, ya - 0.1f, yb - 0.1f, concreteDark);
                }
            }
        }

        st.GenerateNormals();
        earth.GenerateNormals();
        return (st.Commit(), earth.Commit());
    }

    /// <summary>Builds draped concrete runways, parallel taxiways, and white threshold/centerline markings for airfields.</summary>
    public static ArrayMesh BuildAirfieldRunways(TheaterMap map)
    {
        var st = BeginFlatShaded();
        var runwayAsphalt = new Color(0.24f, 0.25f, 0.27f);
        var taxiConcrete = new Color(0.42f, 0.43f, 0.44f);
        var markingWhite = new Color(0.90f, 0.90f, 0.86f);

        foreach (var inst in map.Installations)
        {
            if (inst.Kind != InstallationKind.Airfield) continue;

            double cos = Math.Cos(inst.OrientationRadians);
            double sin = Math.Sin(inst.OrientationRadians);
            WorldPos2D AirPt(double along, double across)
                => inst.Position.Offset(along * cos - across * sin, along * sin + across * cos);

            void AddDrapedStrip(double startAlong, double endAlong, double centerAcross, double halfW, float yLift, Color col, int segs)
            {
                for (int i = 0; i < segs; i++)
                {
                    double a0 = startAlong + (endAlong - startAlong) * i / segs;
                    double a1 = startAlong + (endAlong - startAlong) * (i + 1) / segs;
                    var p00 = AirPt(a0, centerAcross - halfW);
                    var p01 = AirPt(a0, centerAcross + halfW);
                    var p11 = AirPt(a1, centerAcross + halfW);
                    var p10 = AirPt(a1, centerAcross - halfW);
                    AddQuad(st,
                        Local(p00, TerrainAtlasRenderer.SampleVisualY(map, p00) + yLift),
                        Local(p01, TerrainAtlasRenderer.SampleVisualY(map, p01) + yLift),
                        Local(p11, TerrainAtlasRenderer.SampleVisualY(map, p11) + yLift),
                        Local(p10, TerrainAtlasRenderer.SampleVisualY(map, p10) + yLift),
                        col, flip: true);
                }
            }

            // Main 900m x 42m runway + parallel taxiway + connector aprons
            AddDrapedStrip(-450.0, 450.0, 0.0, 21.0, 0.55f, runwayAsphalt, 24);
            AddDrapedStrip(-410.0, 410.0, 44.0, 9.0, 0.52f, taxiConcrete, 20);
            for (double cx = -360.0; cx <= 360.0; cx += 240.0)
                AddDrapedStrip(cx - 10.0, cx + 10.0, 26.0, 14.0, 0.50f, taxiConcrete, 2);

            // White threshold piano keys on both ends
            for (double endSign = -1.0; endSign <= 1.0; endSign += 2.0)
            {
                double t0 = endSign * 405.0;
                double t1 = endSign * 435.0;
                double s0 = Math.Min(t0, t1), s1 = Math.Max(t0, t1);
                for (int k = -3; k <= 3; k++)
                {
                    if (k == 0) continue;
                    AddDrapedStrip(s0, s1, k * 4.8, 1.3, 0.72f, markingWhite, 1);
                }
            }

            // Centerline dashes
            for (double d = -360.0; d <= 340.0; d += 44.0)
                AddDrapedStrip(d, d + 22.0, 0.0, 0.9, 0.72f, markingWhite, 1);
        }

        st.GenerateNormals();
        return st.Commit();
    }

    private static SurfaceTool BeginFlatShaded()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        st.SetSmoothGroup(uint.MaxValue);
        return st;
    }

    private static float RoadY(TheaterMap map, WorldPos2D pos)
    {
        float ground = TerrainAtlasRenderer.SampleVisualY(map, pos);
        return Mathf.Lerp(ground, MathF.Max(ground, WaterY + BridgeDeckClearance), BridgeLift(map, pos));
    }

    /// <summary>0 on open ground, rising to 1 at the bridge itself.</summary>
    private static float BridgeLift(TheaterMap map, WorldPos2D pos)
        => 1f - Mathf.SmoothStep((float)BridgeEnd, (float)RampEnd, (float)Math.Abs(map.GetRiverSignedDistance(pos)));

    private static List<PathPoint> Resample(IReadOnlyList<WorldPos2D> points, double maxStep)
    {
        var dense = new List<WorldPos2D>();
        for (int i = 0; i < points.Count - 1; i++)
        {
            int steps = Math.Max(1, (int)Math.Ceiling(points[i].DistanceTo(points[i + 1]) / maxStep));
            for (int s = 0; s < steps; s++)
                dense.Add(WorldPos2D.Lerp(points[i], points[i + 1], (double)s / steps));
        }
        dense.Add(points[^1]);

        var path = new List<PathPoint>(dense.Count);
        double along = 0.0;
        for (int i = 0; i < dense.Count; i++)
        {
            if (i > 0) along += dense[i].DistanceTo(dense[i - 1]);
            var dir = dense[Math.Min(i + 1, dense.Count - 1)] - dense[Math.Max(i - 1, 0)];
            path.Add(new PathPoint(dense[i], new Vector2((float)-dir.Z, (float)dir.X).Normalized(), (float)along));
        }
        return path;
    }

    private static Vector3 ToLocal(WorldPos2D pos, float y, WorldPos2D origin)
    {
        var l = FloatingOrigin.ToLocal(pos, origin, y);
        return new Vector3(l.X, l.Y, l.Z);
    }

    private static Vector3 Local(WorldPos2D pos, float y) => ToLocal(pos, y, WorldPos2D.Zero);

    /// <summary>Box running from a to b, centered sideways on <paramref name="across"/>.</summary>
    private static void AddBeam(SurfaceTool st, PathPoint a, PathPoint b, float across, float width,
        float bottomA, float bottomB, float topA, float topB, Color color)
    {
        float l = across - width * 0.5f;
        float r = across + width * 0.5f;
        Vector3 alb = Local(a.At(l), bottomA), arb = Local(a.At(r), bottomA), alt = Local(a.At(l), topA), art = Local(a.At(r), topA);
        Vector3 blb = Local(b.At(l), bottomB), brb = Local(b.At(r), bottomB), blt = Local(b.At(l), topB), brt = Local(b.At(r), topB);
        AddQuad(st, alt, blt, brt, art, color, false);
        AddQuad(st, art, brt, brb, arb, color, false);
        AddQuad(st, blt, alt, alb, blb, color, false);
        AddQuad(st, alt, art, arb, alb, color, false);
        AddQuad(st, brt, blt, blb, brb, color, false);
    }

    private static void AddQuad(SurfaceTool st, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color color, bool flip)
    {
        st.SetColor(color);
        if (flip)
        {
            st.AddVertex(a); st.AddVertex(c); st.AddVertex(b);
            st.AddVertex(a); st.AddVertex(d); st.AddVertex(c);
        }
        else
        {
            st.AddVertex(a); st.AddVertex(b); st.AddVertex(c);
            st.AddVertex(a); st.AddVertex(c); st.AddVertex(d);
        }
    }
}

/// <summary>Growable vertex/index arrays for one indexed triangle surface.</summary>
public sealed class MeshBuffers
{
    private readonly List<Vector3> _vertices = new();
    private readonly List<Vector3> _normals = new();
    private readonly List<Vector2> _uvs = new();
    private readonly List<Vector2> _uv2s = new();
    private readonly List<Color> _colors = new();
    private readonly List<int> _indices = new();

    public void Add(Vector3 vertex, Vector3 normal, Vector2 uv, Vector2 uv2, Color color)
    {
        _vertices.Add(vertex);
        _normals.Add(normal);
        _uvs.Add(uv);
        _uv2s.Add(uv2);
        _colors.Add(color);
    }

    /// <summary>Stitches the last two rows of <paramref name="rowLength"/> vertices together, facing up.</summary>
    public void ConnectRows(int rowLength)
    {
        int next = _vertices.Count - rowLength;
        int prev = next - rowLength;
        for (int i = 0; i < rowLength - 1; i++)
        {
            _indices.Add(prev + i); _indices.Add(next + i); _indices.Add(next + i + 1);
            _indices.Add(prev + i); _indices.Add(next + i + 1); _indices.Add(prev + i + 1);
        }
    }

    public ArrayMesh Commit()
    {
        var mesh = new ArrayMesh();
        if (_indices.Count == 0) return mesh;

        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = _vertices.ToArray();
        arrays[(int)Mesh.ArrayType.Normal] = _normals.ToArray();
        arrays[(int)Mesh.ArrayType.TexUV] = _uvs.ToArray();
        arrays[(int)Mesh.ArrayType.TexUV2] = _uv2s.ToArray();
        arrays[(int)Mesh.ArrayType.Color] = _colors.ToArray();
        arrays[(int)Mesh.ArrayType.Index] = _indices.ToArray();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }
}
