using System.Collections.Generic;
using System.Linq;
using Echelon.Core.Map;
using Echelon.Core.World;
using Echelon.Core.Zoom;
using Godot;

namespace Echelon.GodotClient;

/// <summary>
/// Builds the macro 32km x 20km map: terrain tiles, the Vorn River, highways with bridges, and strategic map lines.
/// Anchored dynamically via 64-bit Floating Origin so world coordinates stay rock-solid near (0,0,0).
/// </summary>
public sealed partial class TerrainAtlasRenderer : Node3D
{
    public const float ElevationVisualScale = 0.65f;

    private const int CellsPerTile = 125; // 4 km tiles, small enough to cull at Levels C-E
    private const float WaterMeshHalfWidth = (float)TheaterMap.RiverHalfWidthMeters + 6f;

    private readonly TheaterMap _map;
    private readonly MapMaterials _materials;
    private readonly List<MeshInstance3D> _atlasOnly = new();
    private readonly List<MeshInstance3D> _tacticalOnly = new();
    private MeshInstance3D _atlasRiver = null!;
    private MeshInstance3D _atlasBorder = null!;
    private MeshInstance3D _airfieldRunways = null!;

    public TerrainAtlasRenderer(TheaterMap map, MapMaterials materials)
    {
        _map = map;
        _materials = materials;
        Name = "TerrainAtlasRenderer";
    }

    public override void _Ready()
    {
        BuildTerrainTiles();
        AddMesh("VornRiver", RibbonMeshBuilder.BuildRiver(_map, WaterMeshHalfWidth), _materials.Water);
        BuildRoads();
        BuildAtlasLines();
    }

    /// <summary>Rendered ground height. Exactly matches the drawn terrain triangles.</summary>
    public static float SampleVisualY(TheaterMap map, WorldPos2D pos)
        => (float)map.Heightfield.SampleElevation(pos) * ElevationVisualScale;

    public void SyncOriginAndZoom(WorldPos2D cameraOrigin, ZoomController zoom)
    {
        // Floating-origin shift of the entire macro map relative to camera world focus
        var localOrigin = FloatingOrigin.ToLocal(WorldPos2D.Zero, cameraOrigin, 0.0);
        Position = new Vector3(localOrigin.X, 0f, localOrigin.Z);

        bool atlas = zoom.ActiveLevel <= ZoomLevel.C;
        foreach (var line in _atlasOnly) line.Visible = atlas;
        foreach (var mesh in _tacticalOnly) mesh.Visible = !atlas;
        _atlasRiver.Visible = zoom.ActiveLevel <= ZoomLevel.B;
        _atlasBorder.Visible = zoom.ActiveLevel <= ZoomLevel.D;
        _airfieldRunways.Visible = zoom.ActiveLevel >= ZoomLevel.C;
    }

    private void BuildTerrainTiles()
    {
        const int side = CellsPerTile + 1;
        var indices = new int[CellsPerTile * CellsPerTile * 6];
        int n = 0;
        for (int iz = 0; iz < CellsPerTile; iz++)
        {
            for (int ix = 0; ix < CellsPerTile; ix++)
            {
                int i00 = iz * side + ix;
                int i10 = i00 + 1;
                int i01 = i00 + side;
                int i11 = i01 + 1;
                indices[n++] = i00; indices[n++] = i10; indices[n++] = i11;
                indices[n++] = i00; indices[n++] = i11; indices[n++] = i01;
            }
        }

        for (int tz = 0; tz < TerrainHeightfield.Rows / CellsPerTile; tz++)
        {
            for (int tx = 0; tx < TerrainHeightfield.Columns / CellsPerTile; tx++)
            {
                var tileOrigin = TerrainHeightfield.VertexPosition(tx * CellsPerTile, tz * CellsPerTile);
                var vertices = new Vector3[side * side];
                for (int iz = 0; iz < side; iz++)
                {
                    for (int ix = 0; ix < side; ix++)
                    {
                        float y = _map.Heightfield.VertexElevation(tx * CellsPerTile + ix, tz * CellsPerTile + iz) * ElevationVisualScale;
                        vertices[iz * side + ix] = new Vector3((float)(ix * TerrainHeightfield.CellSizeMeters), y, (float)(iz * TerrainHeightfield.CellSizeMeters));
                    }
                }

                var arrays = new Godot.Collections.Array();
                arrays.Resize((int)Mesh.ArrayType.Max);
                arrays[(int)Mesh.ArrayType.Vertex] = vertices;
                arrays[(int)Mesh.ArrayType.Index] = indices;
                var mesh = new ArrayMesh();
                mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);

                var tile = AddMesh($"Terrain_{tx}_{tz}", mesh, _materials.Terrain);
                tile.Position = new Vector3((float)tileOrigin.X, 0f, (float)tileOrigin.Z);
                tile.SetInstanceShaderParameter("tile_origin", new Vector2((float)tileOrigin.X, (float)tileOrigin.Z));
            }
        }
    }

    private void BuildRoads()
    {
        foreach (var road in _map.Roads)
        {
            var buffers = new MeshBuffers();
            var kind = road.IsHighway ? RibbonMeshBuilder.RoadKind.Highway : RibbonMeshBuilder.RoadKind.MainRoad;
            RibbonMeshBuilder.AppendRoad(buffers, _map, road.Points, (float)road.WidthMeters, kind, WorldPos2D.Zero);
            _tacticalOnly.Add(AddMesh($"Road_{road.Id}", buffers.Commit(), _materials.Road));
        }

        var structureMat = new StandardMaterial3D { VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, Roughness = 0.9f };
        var (concrete, embankments) = RibbonMeshBuilder.BuildBridges(_map);
        var bridges = AddMesh("Bridges", concrete, structureMat);
        bridges.CastShadow = GeometryInstance3D.ShadowCastingSetting.On;
        _tacticalOnly.Add(bridges);

        var banks = AddMesh("BridgeEmbankments", embankments, _materials.Terrain);
        banks.SetInstanceShaderParameter("tile_origin", Vector2.Zero);
        banks.SetInstanceShaderParameter("mesh_relief", 1f);
        _tacticalOnly.Add(banks);

        var runwayMat = new StandardMaterial3D { VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, Roughness = 0.88f };
        _airfieldRunways = AddMesh("AirfieldRunways", RibbonMeshBuilder.BuildAirfieldRunways(_map), runwayMat);

        // Tactical rail track ribbon (visible at Levels D-E)
        var railMat = new StandardMaterial3D { AlbedoColor = new Color(0.28f, 0.25f, 0.22f), Roughness = 0.92f };
        foreach (var rail in _map.Rails)
        {
            var rb = new MeshBuffers();
            RibbonMeshBuilder.AppendRoad(rb, _map, rail.Points, (float)rail.WidthMeters, RibbonMeshBuilder.RoadKind.MainRoad, WorldPos2D.Zero);
            _tacticalOnly.Add(AddMesh($"Rail_{rail.Id}", rb.Commit(), railMat));
        }
    }

    private void BuildAtlasLines()
    {
        var river = RibbonMeshBuilder.BuildLine(_map, _map.Rivers.Select(r => r.Points));
        _atlasRiver = AddMesh("AtlasRiver", river, _materials.CreateAtlasLine(new Color(0.24f, 0.45f, 0.60f),
            (float)TheaterMap.RiverHalfWidthMeters, 1.9f, priority: 1));

        AddRoadLines("AtlasMainRoads", _map.Roads.Where(r => !r.IsHighway), 5f, 1.0f, new Color(0.93f, 0.90f, 0.80f), 2);
        AddRoadLines("AtlasHighways", _map.Roads.Where(r => r.IsHighway), 8f, 1.4f, new Color(0.95f, 0.78f, 0.42f), 4);

        // Strategic railway line (classic dark/light dashed rail line on Atlas Levels A-C)
        if (_map.Rails.Count > 0)
        {
            var railMesh = RibbonMeshBuilder.BuildLine(_map, _map.Rails.Select(r => r.Points));
            _atlasOnly.Add(AddMesh("AtlasRailBase", railMesh, _materials.CreateAtlasLine(new Color(0.18f, 0.19f, 0.22f), 5.5f, 1.4f, priority: 5)));
            _atlasOnly.Add(AddMesh("AtlasRailTies", railMesh, _materials.CreateAtlasLine(new Color(0.88f, 0.90f, 0.92f), 3.0f, 0.8f, priority: 6, dashPixels: 10f)));
        }

        // Outer theater boundary frame (the active combat frontline is rendered dynamically by terrain.gdshader!)
        var n = TheaterMap.NationBounds;
        var borders = new IReadOnlyList<WorldPos2D>[]
        {
            new WorldPos2D[] { new(n.MinX, n.MinZ), new(n.MaxX, n.MinZ), new(n.MaxX, n.MaxZ), new(n.MinX, n.MaxZ), new(n.MinX, n.MinZ) }
        };
        _atlasBorder = AddMesh("AtlasBorders", RibbonMeshBuilder.BuildLine(_map, borders),
            _materials.CreateAtlasLine(new Color(0.55f, 0.58f, 0.62f, 0.55f), 0f, 0.9f, priority: 6, dashPixels: 18f));
    }

    private void AddRoadLines(string name, IEnumerable<RoadPolyline> roads, float halfWidth, float minHalfPixels, Color fill, int priority)
    {
        var mesh = RibbonMeshBuilder.BuildLine(_map, roads.Select(r => r.Points));
        _atlasOnly.Add(AddMesh($"{name}Casing", mesh, _materials.CreateAtlasLine(new Color(0.27f, 0.25f, 0.22f), halfWidth * 1.35f, minHalfPixels + 0.9f, priority)));
        _atlasOnly.Add(AddMesh(name, mesh, _materials.CreateAtlasLine(fill, halfWidth, minHalfPixels, priority + 1)));
    }

    private MeshInstance3D AddMesh(string name, Mesh mesh, Material material)
    {
        var instance = new MeshInstance3D
        {
            Name = name,
            Mesh = mesh,
            MaterialOverride = material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        AddChild(instance);
        return instance;
    }
}
