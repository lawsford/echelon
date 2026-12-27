using System;
using System.Collections.Generic;
using Echelon.Core.Map;
using Echelon.Core.World;
using Echelon.Core.Zoom;
using Godot;

namespace Echelon.GodotClient;

/// <summary>
/// Builds and updates the macro 32km x 20km 3D terrain mesh, country borders, Vorn River, and primary highways.
/// Anchored dynamically via 64-bit Floating Origin so world coordinates stay rock-solid near (0,0,0).
/// </summary>
public sealed partial class TerrainAtlasRenderer : Node3D
{
    private readonly TheaterMap _map;
    private MeshInstance3D _terrainMesh = null!;
    private MeshInstance3D _borderMesh = null!;
    private MeshInstance3D _riverMesh = null!;
    private MeshInstance3D _highwaysMesh = null!;
    private StandardMaterial3D _borderMat = null!;
    private StandardMaterial3D _highwayMat = null!;

    private const float ElevationVisualScale = 0.65f;

    public TerrainAtlasRenderer(TheaterMap map)
    {
        _map = map;
        Name = "TerrainAtlasRenderer";
    }

    public override void _Ready()
    {
        BuildTerrainSurface();
        BuildRiverRibbon();
        BuildBorderRibbon();
        BuildHighwaysRibbon();
    }

    public static float SampleVisualY(TheaterMap map, WorldPos2D pos)
        => (float)(map.SampleElevationMeters(pos) * ElevationVisualScale);

    public void SyncOriginAndZoom(WorldPos2D cameraOrigin, ZoomController zoom)
    {
        // Floating-origin shift of the entire macro map relative to camera world focus
        var localOrigin = FloatingOrigin.ToLocal(WorldPos2D.Zero, cameraOrigin, 0.0);
        Position = new Vector3(localOrigin.X, 0f, localOrigin.Z);

        // Border line glows crisply at Levels A-C and becomes subtle at Levels D-E
        float borderAlpha = zoom.ActiveLevel <= ZoomLevel.C ? 0.92f : 0.35f;
        _borderMat.AlbedoColor = new Color(0.95f, 0.25f, 0.22f, borderAlpha);

        // Highways clearly visible from Level B down to E
        float hwyAlpha = zoom.ActiveLevel == ZoomLevel.A ? 0.45f : 0.92f;
        _highwayMat.AlbedoColor = zoom.ActiveLevel >= ZoomLevel.D
            ? new Color(0.25f, 0.26f, 0.29f, hwyAlpha)
            : new Color(0.78f, 0.73f, 0.52f, hwyAlpha);
    }

    private void BuildTerrainSurface()
    {
        const int cols = 160;
        const int rows = 100;
        double dx = TheaterMap.TheaterWidthMeters / cols;
        double dz = TheaterMap.TheaterDepthMeters / rows;

        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);

        var verts = new Vector3[cols + 1, rows + 1];
        var colors = new Color[cols + 1, rows + 1];

        for (int ix = 0; ix <= cols; ix++)
        {
            double wx = ix * dx;
            for (int iz = 0; iz <= rows; iz++)
            {
                double wz = iz * dz;
                var wp = new WorldPos2D(wx, wz);
                double elev = _map.SampleElevationMeters(wp);
                float vy = (float)(elev * ElevationVisualScale);
                verts[ix, iz] = new Vector3((float)wx, vy, (float)wz);
                colors[ix, iz] = ComputeAtlasColor(wp, elev);
            }
        }

        for (int ix = 0; ix < cols; ix++)
        {
            for (int iz = 0; iz < rows; iz++)
            {
                // Triangle 1
                AddQuadTri(st, verts[ix, iz], colors[ix, iz],
                               verts[ix + 1, iz], colors[ix + 1, iz],
                               verts[ix + 1, iz + 1], colors[ix + 1, iz + 1]);
                // Triangle 2
                AddQuadTri(st, verts[ix, iz], colors[ix, iz],
                               verts[ix + 1, iz + 1], colors[ix + 1, iz + 1],
                               verts[ix, iz + 1], colors[ix, iz + 1]);
            }
        }

        st.GenerateNormals();
        var mesh = st.Commit();

        var mat = new StandardMaterial3D
        {
            VertexColorUseAsAlbedo = true,
            Roughness = 0.92f,
            Metallic = 0.0f
        };

        _terrainMesh = new MeshInstance3D { Name = "TerrainSurface", Mesh = mesh, MaterialOverride = mat };
        AddChild(_terrainMesh);
    }

    private Color ComputeAtlasColor(WorldPos2D wp, double elev)
    {
        var owner = _map.GetTerritoryOwner(wp);
        double bx = _map.GetBorderX(wp.Z);
        double distBorder = Math.Abs(wp.X - bx);

        // Hypsometric elevation shading (valley lush green -> hills sage -> alpine stone)
        float hNorm = (float)Math.Clamp(elev / 240.0, 0.0, 1.0);
        Color baseTerrain;
        if (hNorm < 0.25f)
            baseTerrain = new Color(0.24f, 0.34f, 0.22f).Lerp(new Color(0.30f, 0.40f, 0.25f), hNorm / 0.25f);
        else if (hNorm < 0.65f)
            baseTerrain = new Color(0.30f, 0.40f, 0.25f).Lerp(new Color(0.39f, 0.41f, 0.31f), (hNorm - 0.25f) / 0.40f);
        else
            baseTerrain = new Color(0.39f, 0.41f, 0.31f).Lerp(new Color(0.56f, 0.57f, 0.58f), (hNorm - 0.65f) / 0.35f);

        // Subtle contour bands for atlas legibility
        float contour = (float)Math.Abs(Math.Sin(elev * 0.14));
        if (contour > 0.96f)
            baseTerrain = baseTerrain.Darkened(0.08f);

        // Subtle political atlas tint for Valdoria (cool blue-green) vs Korsenia (warm ochre-red tint) vs Neutral dark slate
        if (owner == FactionId.Valdoria)
            baseTerrain = baseTerrain.Lerp(new Color(0.18f, 0.32f, 0.44f), 0.19f);
        else if (owner == FactionId.Korsenia)
            baseTerrain = baseTerrain.Lerp(new Color(0.46f, 0.24f, 0.21f), 0.19f);
        else
            baseTerrain = baseTerrain.Darkened(0.35f);

        // Urban footprint concrete shading around settlements
        foreach (var s in _map.Settlements)
        {
            double d = wp.DistanceTo(s.Center);
            if (d < s.RadiusMeters)
            {
                float urbanBlend = (float)(1.0 - d / s.RadiusMeters);
                baseTerrain = baseTerrain.Lerp(new Color(0.42f, 0.43f, 0.45f), urbanBlend * 0.55f);
            }
        }

        // Riverbed darkening near Vorn River
        if (distBorder < 85.0)
            baseTerrain = baseTerrain.Lerp(new Color(0.12f, 0.23f, 0.30f), 0.65f);

        return baseTerrain;
    }

    private void BuildRiverRibbon()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        foreach (var river in _map.Rivers)
            AppendPolylineRibbon(st, SubdividePolyline(river.Points, 120.0), (float)river.WidthMeters, 3.2f);
        st.GenerateNormals();

        var mat = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.11f, 0.34f, 0.54f),
            Roughness = 0.25f,
            Metallic = 0.1f,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled
        };
        _riverMesh = new MeshInstance3D { Name = "VornRiver", Mesh = st.Commit(), MaterialOverride = mat };
        AddChild(_riverMesh);
    }

    private void BuildBorderRibbon()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);

        // Contested international border down the Vorn Valley
        AppendPolylineRibbon(st, SubdividePolyline(_map.BorderLine, 120.0), 46f, 5.2f);

        // Outer national perimeter lines for Valdoria & Korsenia
        foreach (var country in _map.Countries)
        {
            var closed = new List<WorldPos2D>(country.BorderPolygon) { country.BorderPolygon[0] };
            AppendPolylineRibbon(st, SubdividePolyline(closed, 250.0), 36f, 4.8f);
        }

        st.GenerateNormals();
        _borderMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.96f, 0.26f, 0.22f, 0.92f),
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled
        };
        _borderMesh = new MeshInstance3D { Name = "Borders", Mesh = st.Commit(), MaterialOverride = _borderMat };
        AddChild(_borderMesh);
    }

    private void BuildHighwaysRibbon()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        foreach (var road in _map.Roads)
        {
            var subdivided = SubdividePolyline(road.Points, 120.0);
            AppendPolylineRibbon(st, subdivided, (float)road.WidthMeters * 2.1f, 3.8f);
        }
        st.GenerateNormals();

        _highwayMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.76f, 0.72f, 0.54f, 0.92f),
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            Roughness = 0.85f,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled
        };
        _highwaysMesh = new MeshInstance3D { Name = "Highways", Mesh = st.Commit(), MaterialOverride = _highwayMat };
        AddChild(_highwaysMesh);
    }

    private static List<WorldPos2D> SubdividePolyline(IReadOnlyList<WorldPos2D> pts, double maxStep)
    {
        var outPts = new List<WorldPos2D>();
        for (int i = 0; i < pts.Count - 1; i++)
        {
            var a = pts[i];
            var b = pts[i + 1];
            double dist = a.DistanceTo(b);
            int steps = Math.Max(1, (int)Math.Ceiling(dist / maxStep));
            for (int s = 0; s < steps; s++)
                outPts.Add(WorldPos2D.Lerp(a, b, (double)s / steps));
        }
        if (pts.Count > 0) outPts.Add(pts[^1]);
        return outPts;
    }

    private void AppendPolylineRibbon(SurfaceTool st, IReadOnlyList<WorldPos2D> pts, float width, float yOffset)
    {
        float halfW = width * 0.5f;
        for (int i = 0; i < pts.Count - 1; i++)
        {
            var a = pts[i];
            var b = pts[i + 1];
            double dx = b.X - a.X;
            double dz = b.Z - a.Z;
            double len = Math.Sqrt(dx * dx + dz * dz);
            if (len < 1e-3) continue;

            float nx = (float)(-dz / len) * halfW;
            float nz = (float)(dx / len) * halfW;

            float ya = SampleVisualY(_map, a) + yOffset;
            float yb = SampleVisualY(_map, b) + yOffset;

            var v0 = new Vector3((float)a.X - nx, ya, (float)a.Z - nz);
            var v1 = new Vector3((float)a.X + nx, ya, (float)a.Z + nz);
            var v2 = new Vector3((float)b.X + nx, yb, (float)b.Z + nz);
            var v3 = new Vector3((float)b.X - nx, yb, (float)b.Z - nz);

            st.AddVertex(v0); st.AddVertex(v1); st.AddVertex(v2);
            st.AddVertex(v0); st.AddVertex(v2); st.AddVertex(v3);
        }
    }

    private static void AddQuadTri(SurfaceTool st, Vector3 a, Color ca, Vector3 b, Color cb, Vector3 c, Color cc)
    {
        st.SetColor(ca); st.AddVertex(a);
        st.SetColor(cb); st.AddVertex(b);
        st.SetColor(cc); st.AddVertex(c);
    }
}
