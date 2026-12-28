using System;
using System.Collections.Generic;
using System.Linq;
using Echelon.Core.Map;
using Echelon.Core.World;
using Echelon.Core.Zoom;
using Godot;

namespace Echelon.GodotClient;

/// <summary>
/// GPU-instanced MultiMesh renderer for streamed Level D & E chunks:
/// - Loads all 9 Central European reference building .glb models as multi-surface PBR MultiMeshes
/// - Levels every building on a stone foundation and drapes the street grid over the terrain
/// - Renders woodland and park trees, Level E tactical trait beacons, and zig-zag trenches
/// Instances are placed relative to an anchor, so panning only moves this node instead of re-uploading everything.
/// </summary>
public sealed partial class MicroChunkRenderer : Node3D
{
    private static readonly string[] ArchetypeResPaths =
    {
        "res://Assets/Buildings/bldg_01_corner_mansard.glb",
        "res://Assets/Buildings/bldg_02_gothic_church.glb",
        "res://Assets/Buildings/bldg_03_glass_office.glb",
        "res://Assets/Buildings/bldg_04_solar_apartment.glb",
        "res://Assets/Buildings/bldg_05_brick_rowhouses.glb",
        "res://Assets/Buildings/bldg_06_panel_block.glb",
        "res://Assets/Buildings/bldg_07_civic_townhall.glb",
        "res://Assets/Buildings/bldg_08_supermarket.glb",
        "res://Assets/Buildings/bldg_09_corner_limestone.glb"
    };

    private const float FoundationDepth = 5.0f;

    private readonly TheaterMap _map;
    private readonly MapMaterials _materials;

    private readonly MultiMeshInstance3D[] _archetypeBatches = new MultiMeshInstance3D[9];
    private readonly Aabb[] _archetypeBounds = new Aabb[9];
    private readonly Dictionary<ChunkCoord, MeshInstance3D> _streetMeshes = new();
    private MultiMeshInstance3D _militaryMm = null!;
    private MultiMeshInstance3D _foundationsMm = null!;
    private MultiMeshInstance3D _traitBeaconsMm = null!;
    private MultiMeshInstance3D _trenchCutsMm = null!;
    private MultiMeshInstance3D _trenchBermsMm = null!;
    private MultiMeshInstance3D _conifersMm = null!;
    private MultiMeshInstance3D _broadleafMm = null!;

    private WorldPos2D _anchor;

    public int RenderedBuildings { get; private set; }
    public int RenderedTrenches { get; private set; }

    public MicroChunkRenderer(TheaterMap map, MapMaterials materials)
    {
        _map = map;
        _materials = materials;
        Name = "MicroChunkRenderer";
    }

    public override void _Ready()
    {
        // Load all 9 multi-surface PBR reference building meshes into dedicated GPU-instanced MultiMeshes
        for (int i = 0; i < ArchetypeResPaths.Length; i++)
        {
            Mesh? loadedMesh = ExtractMeshFromGlb(ArchetypeResPaths[i]);
            if (loadedMesh == null)
            {
                GD.PushWarning($"[MicroChunkRenderer] Falling back to BoxMesh for {ArchetypeResPaths[i]}");
                loadedMesh = new BoxMesh { Size = new Vector3(20f, 14f, 18f) };
            }

            for (int s = 0; s < loadedMesh.GetSurfaceCount(); s++)
            {
                if (loadedMesh.SurfaceGetMaterial(s) is not BaseMaterial3D mat) continue;
                mat.TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic;
                mat.VertexColorUseAsAlbedo = true; // Lets the per-instance tint through on top of the PBR textures
            }

            _archetypeBounds[i] = loadedMesh.GetAabb();
            _archetypeBatches[i] = CreateColorBatch($"BuildingArchetype_{i + 1:00}", loadedMesh, null, castShadows: true);
        }

        _militaryMm = CreateColorBatch("MilitaryStructuresBatch", new BoxMesh { Size = Vector3.One }, VertexColorMaterial(0.85f), castShadows: true);
        _foundationsMm = CreateColorBatch("BuildingFoundations", new BoxMesh { Size = Vector3.One }, VertexColorMaterial(0.92f), castShadows: true);
        _trenchCutsMm = CreateColorBatch("TrenchCutsBatch", new BoxMesh { Size = Vector3.One }, VertexColorMaterial(0.98f), castShadows: false);
        _trenchBermsMm = CreateColorBatch("TrenchBermsBatch", new BoxMesh { Size = Vector3.One }, VertexColorMaterial(0.95f), castShadows: true);
        _conifersMm = CreateColorBatch("ConiferTrees", TreeMeshes.BuildConifer(), VertexColorMaterial(0.95f), castShadows: true);
        _broadleafMm = CreateColorBatch("BroadleafTrees", TreeMeshes.BuildBroadleaf(), VertexColorMaterial(0.95f), castShadows: true);

        var beaconMat = VertexColorMaterial(1f);
        beaconMat.ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded;
        _traitBeaconsMm = CreateColorBatch("TacticalTraitBeacons", new SphereMesh { Radius = 1.0f, Height = 2.0f, RadialSegments = 12, Rings = 6 }, beaconMat, castShadows: false);
    }

    private static StandardMaterial3D VertexColorMaterial(float roughness) => new()
    {
        VertexColorUseAsAlbedo = true,
        VertexColorIsSrgb = true,
        Roughness = roughness
    };

    private static Mesh? ExtractMeshFromGlb(string resPath)
    {
        if (!ResourceLoader.Exists(resPath)) return null;
        var packed = ResourceLoader.Load<PackedScene>(resPath);
        if (packed == null) return null;

        var root = packed.Instantiate();
        try
        {
            return FindFirstMesh(root);
        }
        finally
        {
            root.Free();
        }
    }

    private static Mesh? FindFirstMesh(Node node)
    {
        if (node is MeshInstance3D mi && mi.Mesh != null)
            return mi.Mesh;
        foreach (Node child in node.GetChildren())
        {
            var found = FindFirstMesh(child);
            if (found != null) return found;
        }
        return null;
    }

    private MultiMeshInstance3D CreateColorBatch(string nodeName, Mesh mesh, Material? mat, bool castShadows)
    {
        var mm = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseColors = true,
            Mesh = mesh,
            InstanceCount = 0
        };
        var inst = new MultiMeshInstance3D
        {
            Name = nodeName,
            Multimesh = mm,
            MaterialOverride = mat,
            CastShadow = castShadows
                ? GeometryInstance3D.ShadowCastingSetting.On
                : GeometryInstance3D.ShadowCastingSetting.Off
        };
        AddChild(inst);
        return inst;
    }

    /// <summary>Keeps already-uploaded instances in place while the camera moves.</summary>
    public void SyncOrigin(WorldPos2D cameraOrigin)
    {
        var local = FloatingOrigin.ToLocal(_anchor, cameraOrigin);
        Position = new Vector3(local.X, 0f, local.Z);
    }

    public void RebuildFromChunks(ChunkStreamer streamer, WorldPos2D cameraOrigin, ZoomController zoom)
    {
        _anchor = cameraOrigin;
        SyncStreets(streamer);

        if (!zoom.StreamMicroChunks || streamer.LoadedCount == 0)
        {
            ClearAll();
            return;
        }

        var perArchetype = new List<Instance>[9];
        for (int a = 0; a < 9; a++) perArchetype[a] = new List<Instance>(128);

        var military = new List<Instance>(64);
        var foundations = new List<Instance>(512);
        var beacons = new List<Instance>(256);
        var conifers = new List<Instance>(4096);
        var broadleaf = new List<Instance>(4096);
        var trenchCuts = new List<Instance>(256);
        var trenchBerms = new List<Instance>(256);

        bool showLevelEFeatures = zoom.ActiveLevel == ZoomLevel.E;
        int totalBuildings = 0;

        foreach (var chunk in streamer.LoadedChunks.Values)
        {
            foreach (var b in chunk.Buildings)
            {
                totalBuildings++;
                float baseY;
                if (b.Kind is BuildingKind.MilitaryBunker or BuildingKind.Hangar)
                {
                    baseY = TerrainAtlasRenderer.SampleVisualY(_map, b.Position);
                    var size = new Vector3(b.WidthMeters, b.HeightMeters + 3f, b.DepthMeters);
                    var col = b.Owner == FactionId.Valdoria ? new Color(0.42f, 0.49f, 0.50f) : new Color(0.52f, 0.46f, 0.39f);
                    military.Add(new(new Transform3D(new Basis(Vector3.Up, b.RotationRadians) * Basis.FromScale(size),
                        ToAnchor(b.Position, baseY + size.Y * 0.5f - 3f)), col));
                }
                else
                {
                    int archIdx = Math.Clamp((int)b.Archetype, 0, 8);
                    baseY = PlaceBuilding(b, archIdx, perArchetype[archIdx], foundations);
                }

                // Only draw conversion roof beacons once a structure is actually converted (none at game start!)
                if (showLevelEFeatures && b.ActiveConversions != BuildingConversionTrait.None)
                    AddBeacons(b, baseY, beacons);
            }

            foreach (var tree in chunk.Trees)
                AddTree(tree, conifers, broadleaf);

            if (showLevelEFeatures)
            {
                foreach (var trench in chunk.Trenches)
                    AddTrench(trench, trenchCuts, trenchBerms);
            }
        }

        RenderedBuildings = totalBuildings;
        RenderedTrenches = trenchCuts.Count;
        for (int a = 0; a < 9; a++)
            Upload(_archetypeBatches[a], perArchetype[a]);
        Upload(_militaryMm, military);
        Upload(_foundationsMm, foundations);
        Upload(_traitBeaconsMm, beacons);
        Upload(_trenchCutsMm, trenchCuts);
        Upload(_trenchBermsMm, trenchBerms);
        Upload(_conifersMm, conifers);
        Upload(_broadleafMm, broadleaf);
    }

    /// <summary>Sits the building on the highest corner of its plot and fills the gap below with a foundation.</summary>
    private float PlaceBuilding(BuildingInstance b, int archIdx, List<Instance> buildings, List<Instance> foundations)
    {
        var rot = new Basis(Vector3.Up, b.RotationRadians);
        var bounds = _archetypeBounds[archIdx];
        var center = rot * new Vector3(bounds.Position.X + bounds.Size.X * 0.5f, 0f, bounds.Position.Z + bounds.Size.Z * 0.5f);

        float baseY = float.MinValue;
        for (int corner = 0; corner < 4; corner++)
        {
            var offset = center + rot * new Vector3(
                ((corner & 1) == 0 ? -0.5f : 0.5f) * bounds.Size.X, 0f,
                ((corner & 2) == 0 ? -0.5f : 0.5f) * bounds.Size.Z);
            baseY = MathF.Max(baseY, TerrainAtlasRenderer.SampleVisualY(_map, b.Position.Offset(offset.X, offset.Z)));
        }

        // Slight brightness and warmth differences keep neighbouring copies of the same model apart
        float value = 0.88f + 0.17f * Hash01(b.Position, 1);
        float warmth = (Hash01(b.Position, 2) - 0.5f) * 0.10f;
        var tint = new Color(value * (1f + warmth), value, value * (1f - warmth));

        var origin = ToAnchor(b.Position, baseY);
        buildings.Add(new(new Transform3D(rot, origin), tint));

        var size = new Vector3(bounds.Size.X - 0.4f, FoundationDepth, bounds.Size.Z - 0.4f);
        foundations.Add(new(new Transform3D(rot * Basis.FromScale(size),
            origin + center + new Vector3(0f, 0.1f - FoundationDepth * 0.5f, 0f)), new Color(0.56f, 0.54f, 0.50f)));
        return baseY;
    }

    private void AddBeacons(BuildingInstance b, float baseY, List<Instance> beacons)
    {
        var pos = ToAnchor(b.Position, baseY + b.HeightMeters + 2.6f);
        void Add(BuildingTacticalTrait trait, Color color)
        {
            if (!b.TacticalTraits.HasFlag(trait)) return;
            beacons.Add(new(new Transform3D(Basis.FromScale(Vector3.One * 1.1f), pos), color));
            pos.X += 3.8f;
        }
        Add(BuildingTacticalTrait.SniperNest, new Color(0.15f, 0.90f, 1.0f));
        Add(BuildingTacticalTrait.AmmoDepot, new Color(1.0f, 0.72f, 0.12f));
        Add(BuildingTacticalTrait.ForwardBase, new Color(0.20f, 0.95f, 0.42f));
    }

    private void AddTree(TreeCluster tree, List<Instance> conifers, List<Instance> broadleaf)
    {
        float shade = Hash01(tree.Position, 3);
        var origin = ToAnchor(tree.Position, TerrainAtlasRenderer.SampleVisualY(_map, tree.Position) - 0.2f);
        var basis = new Basis(Vector3.Up, shade * Mathf.Tau) * Basis.FromScale(new Vector3(tree.RadiusMeters, tree.HeightMeters, tree.RadiusMeters));
        if (tree.Kind == TreeKind.Conifer)
            conifers.Add(new(new Transform3D(basis, origin), new Color(0.22f, 0.34f, 0.21f).Lerp(new Color(0.32f, 0.44f, 0.25f), shade)));
        else
            broadleaf.Add(new(new Transform3D(basis, origin), new Color(0.33f, 0.44f, 0.20f).Lerp(new Color(0.50f, 0.56f, 0.28f), shade)));
    }

    private void AddTrench(TrenchSegment tr, List<Instance> cuts, List<Instance> berms)
    {
        var mid = WorldPos2D.Lerp(tr.Start, tr.End, 0.5);
        var delta = tr.End - tr.Start;
        float len = (float)tr.Start.DistanceTo(tr.End);
        float startY = TerrainAtlasRenderer.SampleVisualY(_map, tr.Start);
        float endY = TerrainAtlasRenderer.SampleVisualY(_map, tr.End);
        var rot = new Basis(Vector3.Up, -(float)Math.Atan2(delta.Z, delta.X)) * new Basis(Vector3.Back, MathF.Atan2(endY - startY, len));
        var pos = ToAnchor(mid, (startY + endY) * 0.5f + 0.35f);

        berms.Add(new(new Transform3D(rot * Basis.FromScale(new Vector3(len + 1.2f, 1.3f, tr.WidthMeters + 2.8f)), pos), new Color(0.50f, 0.43f, 0.32f)));
        cuts.Add(new(new Transform3D(rot * Basis.FromScale(new Vector3(len + 0.6f, 1.5f, tr.WidthMeters)), pos + new Vector3(0f, 0.25f, 0f)), new Color(0.20f, 0.16f, 0.12f)));
    }

    /// <summary>Street geometry is static, so it is built once per chunk and kept until that chunk unloads.</summary>
    private void SyncStreets(ChunkStreamer streamer)
    {
        foreach (var coord in _streetMeshes.Keys.Where(c => !streamer.LoadedChunks.ContainsKey(c)).ToList())
        {
            _streetMeshes[coord].QueueFree();
            _streetMeshes.Remove(coord);
        }

        foreach (var (coord, chunk) in streamer.LoadedChunks)
        {
            if (chunk.LocalRoads.Count == 0) continue;
            var origin = new WorldPos2D(chunk.Bounds.MinX, chunk.Bounds.MinZ);
            if (!_streetMeshes.TryGetValue(coord, out var streets))
            {
                var buffers = new MeshBuffers();
                foreach (var road in chunk.LocalRoads)
                    RibbonMeshBuilder.AppendRoad(buffers, _map, new[] { road.Start, road.End }, road.WidthMeters, RibbonMeshBuilder.RoadKind.CityStreet, origin);

                streets = new MeshInstance3D
                {
                    Name = $"Streets_{coord.X}_{coord.Z}",
                    Mesh = buffers.Commit(),
                    MaterialOverride = _materials.Road,
                    CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
                };
                AddChild(streets);
                streets.SetInstanceShaderParameter("tile_origin", new Vector2((float)origin.X, (float)origin.Z));
                _streetMeshes[coord] = streets;
            }
            streets.Position = ToAnchor(origin, 0f);
        }
    }

    private Vector3 ToAnchor(WorldPos2D pos, float y)
    {
        var l = FloatingOrigin.ToLocal(pos, _anchor, y);
        return new Vector3(l.X, l.Y, l.Z);
    }

    private static float Hash01(WorldPos2D pos, ulong salt)
        => (float)DeterministicHash.ToUnitDouble(DeterministicHash.Combine(salt, (int)(pos.X * 4.0), (int)(pos.Z * 4.0)));

    private readonly record struct Instance(Transform3D Xform, Color Tint);

    private static void Upload(MultiMeshInstance3D target, List<Instance> items)
    {
        const int stride = 16; // 3x4 transform rows followed by RGBA
        var buffer = new float[items.Count * stride];
        for (int i = 0; i < items.Count; i++)
        {
            var (x, c) = items[i];
            var b = x.Basis;
            int o = i * stride;
            buffer[o] = b.X.X; buffer[o + 1] = b.Y.X; buffer[o + 2] = b.Z.X; buffer[o + 3] = x.Origin.X;
            buffer[o + 4] = b.X.Y; buffer[o + 5] = b.Y.Y; buffer[o + 6] = b.Z.Y; buffer[o + 7] = x.Origin.Y;
            buffer[o + 8] = b.X.Z; buffer[o + 9] = b.Y.Z; buffer[o + 10] = b.Z.Z; buffer[o + 11] = x.Origin.Z;
            buffer[o + 12] = c.R; buffer[o + 13] = c.G; buffer[o + 14] = c.B; buffer[o + 15] = c.A;
        }

        var mm = target.Multimesh;
        mm.InstanceCount = items.Count;
        if (items.Count > 0) mm.Buffer = buffer;
    }

    private void ClearAll()
    {
        RenderedBuildings = 0;
        RenderedTrenches = 0;
        foreach (var batch in _archetypeBatches)
            batch.Multimesh.InstanceCount = 0;
        _militaryMm.Multimesh.InstanceCount = 0;
        _foundationsMm.Multimesh.InstanceCount = 0;
        _traitBeaconsMm.Multimesh.InstanceCount = 0;
        _trenchCutsMm.Multimesh.InstanceCount = 0;
        _trenchBermsMm.Multimesh.InstanceCount = 0;
        _conifersMm.Multimesh.InstanceCount = 0;
        _broadleafMm.Multimesh.InstanceCount = 0;
    }
}
