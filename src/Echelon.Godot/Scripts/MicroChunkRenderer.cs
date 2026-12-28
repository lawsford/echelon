using System;
using System.Collections.Generic;
using Echelon.Core.Map;
using Echelon.Core.World;
using Echelon.Core.Zoom;
using Godot;

namespace Echelon.GodotClient;

/// <summary>
/// GPU-instanced MultiMesh renderer for streamed Level D & E chunks:
/// - Loads all 9 Central European reference building .glb models as multi-surface PBR MultiMeshes
/// - Renders continuous urban pavement pads & street grids beneath towns
/// - Renders Level E tactical trait beacons, zig-zag trenches, and forest cover clusters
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

    private readonly TheaterMap _map;

    private readonly MultiMeshInstance3D[] _archetypeBatches = new MultiMeshInstance3D[9];
    private MultiMeshInstance3D _fallbackBuildingsMm = null!;
    private MultiMeshInstance3D _urbanPadsMm = null!;
    private MultiMeshInstance3D _traitBeaconsMm = null!;
    private MultiMeshInstance3D _trenchCutsMm = null!;
    private MultiMeshInstance3D _trenchBermsMm = null!;
    private MultiMeshInstance3D _streetsMm = null!;
    private MultiMeshInstance3D _treesMm = null!;

    public int RenderedBuildings { get; private set; }
    public int RenderedTrenches { get; private set; }

    public MicroChunkRenderer(TheaterMap map)
    {
        _map = map;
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

            var mm = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                UseColors = false, // Preserve embedded per-surface PBR Albedo/Normal/Roughness/Metallic textures!
                Mesh = loadedMesh,
                InstanceCount = 0
            };
            var inst = new MultiMeshInstance3D
            {
                Name = $"BuildingArchetype_{i + 1:00}",
                Multimesh = mm,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.On
            };
            AddChild(inst);
            _archetypeBatches[i] = inst;
        }

        _fallbackBuildingsMm = CreateColorBatch("MilitaryStructuresBatch", new BoxMesh { Size = Vector3.One },
            new StandardMaterial3D { VertexColorUseAsAlbedo = true, Roughness = 0.85f }, castShadows: true);

        _urbanPadsMm = CreateColorBatch("UrbanPavementPads", new BoxMesh { Size = Vector3.One },
            new StandardMaterial3D { AlbedoColor = new Color(0.26f, 0.27f, 0.28f), Roughness = 0.94f }, castShadows: false);

        _traitBeaconsMm = CreateColorBatch("TacticalTraitBeacons", new SphereMesh { Radius = 1.0f, Height = 2.0f, RadialSegments = 8, Rings = 4 },
            new StandardMaterial3D { VertexColorUseAsAlbedo = true, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded }, castShadows: false);

        _trenchCutsMm = CreateColorBatch("TrenchCutsBatch", new BoxMesh { Size = Vector3.One },
            new StandardMaterial3D { VertexColorUseAsAlbedo = true, Roughness = 0.98f }, castShadows: false);

        _trenchBermsMm = CreateColorBatch("TrenchBermsBatch", new BoxMesh { Size = Vector3.One },
            new StandardMaterial3D { VertexColorUseAsAlbedo = true, Roughness = 0.95f }, castShadows: true);

        _streetsMm = CreateColorBatch("LocalStreetsBatch", new BoxMesh { Size = Vector3.One },
            new StandardMaterial3D { AlbedoColor = new Color(0.20f, 0.21f, 0.23f), Roughness = 0.90f }, castShadows: false);

        _treesMm = CreateColorBatch("TreeClustersBatch", new CylinderMesh { TopRadius = 0.1f, BottomRadius = 1.0f, Height = 1.0f, RadialSegments = 6 },
            new StandardMaterial3D { VertexColorUseAsAlbedo = true, Roughness = 0.92f }, castShadows: true);
    }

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

    private MultiMeshInstance3D CreateColorBatch(string nodeName, Mesh mesh, Material mat, bool castShadows)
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

    public void RebuildFromChunks(ChunkStreamer streamer, WorldPos2D cameraOrigin, ZoomController zoom)
    {
        if (!zoom.StreamMicroChunks || streamer.LoadedCount == 0)
        {
            ClearAll();
            return;
        }

        var perArchetype = new List<Transform3D>[9];
        for (int a = 0; a < 9; a++) perArchetype[a] = new List<Transform3D>(128);

        var militaryStructs = new List<(Transform3D Xform, Color Col)>(64);
        var urbanPads = new List<Transform3D>(256);
        var trenches = new List<TrenchSegment>(256);
        var streets = new List<LocalRoadSegment>(256);
        var trees = new List<TreeCluster>(512);
        var beacons = new List<(Vector3 Pos, Color Col, float Scale)>(256);

        bool showLevelEFeatures = zoom.ActiveLevel == ZoomLevel.E;
        int totalBuildings = 0;

        foreach (var chunk in streamer.LoadedChunks.Values)
        {
            trenches.AddRange(chunk.Trenches);
            streets.AddRange(chunk.LocalRoads);
            trees.AddRange(chunk.Trees);

            foreach (var b in chunk.Buildings)
            {
                totalBuildings++;
                float y = TerrainAtlasRenderer.SampleVisualY(_map, b.Position);

                if (b.Kind == BuildingKind.MilitaryBunker || b.Kind == BuildingKind.Hangar)
                {
                    var local = FloatingOrigin.ToLocal(b.Position, cameraOrigin, y + b.HeightMeters * 0.5f);
                    var basis = new Basis(Vector3.Up, b.RotationRadians) * Basis.FromScale(new Vector3(b.WidthMeters, b.HeightMeters, b.DepthMeters));
                    var col = b.Owner == FactionId.Valdoria ? new Color(0.36f, 0.44f, 0.48f) : new Color(0.48f, 0.39f, 0.36f);
                    militaryStructs.Add((new Transform3D(basis, new Vector3(local.X, local.Y, local.Z)), col));
                }
                else
                {
                    int archIdx = Math.Clamp((int)b.Archetype, 0, 8);
                    // Sink plinth very slightly (-0.15m) into gentle hill slope so no building edge floats!
                    var local = FloatingOrigin.ToLocal(b.Position, cameraOrigin, y - 0.15f);
                    var basis = new Basis(Vector3.Up, b.RotationRadians);
                    perArchetype[archIdx].Add(new Transform3D(basis, new Vector3(local.X, local.Y, local.Z)));

                    // Continuous paved urban pad directly beneath each plot (sits cleanly over terrain)
                    var padLocal = FloatingOrigin.ToLocal(b.Position, cameraOrigin, y - 0.14f);
                    var padBasis = Basis.FromScale(new Vector3(31.5f, 0.60f, 31.5f));
                    urbanPads.Add(new Transform3D(padBasis, new Vector3(padLocal.X, padLocal.Y, padLocal.Z)));
                }

                if (showLevelEFeatures && b.TacticalTraits != BuildingTacticalTrait.None)
                {
                    var local = FloatingOrigin.ToLocal(b.Position, cameraOrigin, y + b.HeightMeters + 2.6f);
                    int offsetIdx = 0;
                    if (b.TacticalTraits.HasFlag(BuildingTacticalTrait.SniperNest))
                        beacons.Add((new Vector3(local.X + (offsetIdx++ * 3.8f), local.Y, local.Z), new Color(0.15f, 0.90f, 1.0f), 1.4f));
                    if (b.TacticalTraits.HasFlag(BuildingTacticalTrait.AmmoDepot))
                        beacons.Add((new Vector3(local.X + (offsetIdx++ * 3.8f), local.Y, local.Z), new Color(1.0f, 0.72f, 0.12f), 1.4f));
                    if (b.TacticalTraits.HasFlag(BuildingTacticalTrait.ForwardBase))
                        beacons.Add((new Vector3(local.X + (offsetIdx++ * 3.8f), local.Y, local.Z), new Color(0.20f, 0.95f, 0.42f), 1.4f));
                }
            }
        }

        // 1. Upload all 9 Reference Building MultiMeshes
        RenderedBuildings = totalBuildings;
        for (int a = 0; a < 9; a++)
        {
            var list = perArchetype[a];
            var mm = _archetypeBatches[a].Multimesh;
            mm.InstanceCount = list.Count;
            for (int i = 0; i < list.Count; i++)
                mm.SetInstanceTransform(i, list[i]);
        }

        // 1b. Military structures fallback batch
        var milMm = _fallbackBuildingsMm.Multimesh;
        milMm.InstanceCount = militaryStructs.Count;
        for (int i = 0; i < militaryStructs.Count; i++)
        {
            milMm.SetInstanceTransform(i, militaryStructs[i].Xform);
            milMm.SetInstanceColor(i, militaryStructs[i].Col);
        }

        // 1c. Continuous urban pavement pads
        var padMm = _urbanPadsMm.Multimesh;
        padMm.InstanceCount = urbanPads.Count;
        for (int i = 0; i < urbanPads.Count; i++)
        {
            padMm.SetInstanceTransform(i, urbanPads[i]);
            padMm.SetInstanceColor(i, new Color(0.30f, 0.31f, 0.32f));
        }

        // 2. Tactical Trait Beacons (Level E only)
        var tBeaconMm = _traitBeaconsMm.Multimesh;
        tBeaconMm.InstanceCount = beacons.Count;
        for (int i = 0; i < beacons.Count; i++)
        {
            var (pos, col, sc) = beacons[i];
            tBeaconMm.SetInstanceTransform(i, new Transform3D(Basis.FromScale(Vector3.One * sc), pos));
            tBeaconMm.SetInstanceColor(i, col);
        }

        // 3. Trenches (Level E only)
        RenderedTrenches = showLevelEFeatures ? trenches.Count : 0;
        var cutMm = _trenchCutsMm.Multimesh;
        var bermMm = _trenchBermsMm.Multimesh;
        if (showLevelEFeatures && trenches.Count > 0)
        {
            cutMm.InstanceCount = trenches.Count;
            bermMm.InstanceCount = trenches.Count;
            for (int i = 0; i < trenches.Count; i++)
            {
                var tr = trenches[i];
                var mid = WorldPos2D.Lerp(tr.Start, tr.End, 0.5);
                double dx = tr.End.X - tr.Start.X;
                double dz = tr.End.Z - tr.Start.Z;
                float len = (float)Math.Sqrt(dx * dx + dz * dz);
                float yaw = -(float)Math.Atan2(dz, dx);
                float y = TerrainAtlasRenderer.SampleVisualY(_map, mid);
                var local = FloatingOrigin.ToLocal(mid, cameraOrigin, y + 0.55f);

                var rot = new Basis(Vector3.Up, yaw);
                bermMm.SetInstanceTransform(i, new Transform3D(rot * Basis.FromScale(new Vector3(len + 1.2f, 1.3f, tr.WidthMeters + 2.8f)), new Vector3(local.X, local.Y, local.Z)));
                bermMm.SetInstanceColor(i, new Color(0.45f, 0.40f, 0.31f));
                cutMm.SetInstanceTransform(i, new Transform3D(rot * Basis.FromScale(new Vector3(len + 0.6f, 1.5f, tr.WidthMeters)), new Vector3(local.X, local.Y + 0.25f, local.Z)));
                cutMm.SetInstanceColor(i, new Color(0.10f, 0.08f, 0.07f));
            }
        }
        else
        {
            cutMm.InstanceCount = 0;
            bermMm.InstanceCount = 0;
        }

        // 4. Local Urban Streets
        var stMm = _streetsMm.Multimesh;
        stMm.InstanceCount = streets.Count;
        for (int i = 0; i < streets.Count; i++)
        {
            var r = streets[i];
            var mid = WorldPos2D.Lerp(r.Start, r.End, 0.5);
            double dx = r.End.X - r.Start.X;
            double dz = r.End.Z - r.Start.Z;
            float len = (float)Math.Sqrt(dx * dx + dz * dz);
            float yaw = -(float)Math.Atan2(dz, dx);
            float y = TerrainAtlasRenderer.SampleVisualY(_map, mid) + 0.12f;
            var local = FloatingOrigin.ToLocal(mid, cameraOrigin, y);
            var basis = new Basis(Vector3.Up, yaw) * Basis.FromScale(new Vector3(len, 0.28f, r.WidthMeters));
            stMm.SetInstanceTransform(i, new Transform3D(basis, new Vector3(local.X, local.Y, local.Z)));
            stMm.SetInstanceColor(i, new Color(0.20f, 0.21f, 0.23f));
        }

        // 5. Tree / Cover Clusters
        var trMm = _treesMm.Multimesh;
        trMm.InstanceCount = trees.Count;
        for (int i = 0; i < trees.Count; i++)
        {
            var tc = trees[i];
            float y = TerrainAtlasRenderer.SampleVisualY(_map, tc.Position);
            var local = FloatingOrigin.ToLocal(tc.Position, cameraOrigin, y + tc.HeightMeters * 0.5f);
            var basis = Basis.FromScale(new Vector3(tc.RadiusMeters, tc.HeightMeters, tc.RadiusMeters));
            trMm.SetInstanceTransform(i, new Transform3D(basis, new Vector3(local.X, local.Y, local.Z)));
            trMm.SetInstanceColor(i, new Color(0.18f, 0.30f, 0.17f));
        }
    }

    private void ClearAll()
    {
        RenderedBuildings = 0;
        RenderedTrenches = 0;
        for (int a = 0; a < 9; a++)
            _archetypeBatches[a].Multimesh.InstanceCount = 0;
        _fallbackBuildingsMm.Multimesh.InstanceCount = 0;
        _urbanPadsMm.Multimesh.InstanceCount = 0;
        _traitBeaconsMm.Multimesh.InstanceCount = 0;
        _trenchCutsMm.Multimesh.InstanceCount = 0;
        _trenchBermsMm.Multimesh.InstanceCount = 0;
        _streetsMm.Multimesh.InstanceCount = 0;
        _treesMm.Multimesh.InstanceCount = 0;
    }
}
