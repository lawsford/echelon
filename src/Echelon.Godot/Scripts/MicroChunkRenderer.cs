using System;
using System.Collections.Generic;
using Echelon.Core.Map;
using Echelon.Core.World;
using Echelon.Core.Zoom;
using Godot;

namespace Echelon.GodotClient;

/// <summary>
/// GPU-instanced MultiMesh renderer for streamed Level D & E chunks:
/// individual buildings, Level E tactical trait beacons (Sniper Nest / Ammo Depot / FOB),
/// zig-zag fortifications/trenches, urban street grids, and forest cover clusters.
/// </summary>
public sealed partial class MicroChunkRenderer : Node3D
{
    private readonly TheaterMap _map;

    private MultiMeshInstance3D _buildingsMm = null!;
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
        _buildingsMm = CreateBatch("BuildingsBatch", new BoxMesh { Size = Vector3.One },
            new StandardMaterial3D { VertexColorUseAsAlbedo = true, Roughness = 0.85f });

        _traitBeaconsMm = CreateBatch("TacticalTraitBeacons", new SphereMesh { Radius = 1.0f, Height = 2.0f, RadialSegments = 8, Rings = 4 },
            new StandardMaterial3D { VertexColorUseAsAlbedo = true, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded });

        _trenchCutsMm = CreateBatch("TrenchCutsBatch", new BoxMesh { Size = Vector3.One },
            new StandardMaterial3D { VertexColorUseAsAlbedo = true, Roughness = 0.98f });

        _trenchBermsMm = CreateBatch("TrenchBermsBatch", new BoxMesh { Size = Vector3.One },
            new StandardMaterial3D { VertexColorUseAsAlbedo = true, Roughness = 0.95f });

        _streetsMm = CreateBatch("LocalStreetsBatch", new BoxMesh { Size = Vector3.One },
            new StandardMaterial3D { AlbedoColor = new Color(0.28f, 0.29f, 0.31f), Roughness = 0.9f });

        _treesMm = CreateBatch("TreeClustersBatch", new CylinderMesh { TopRadius = 0.1f, BottomRadius = 1.0f, Height = 1.0f, RadialSegments = 6 },
            new StandardMaterial3D { VertexColorUseAsAlbedo = true, Roughness = 0.9f });
    }

    private MultiMeshInstance3D CreateBatch(string nodeName, Mesh mesh, Material mat)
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
            MaterialOverride = mat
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

        var buildings = new List<BuildingInstance>(1024);
        var trenches = new List<TrenchSegment>(256);
        var streets = new List<LocalRoadSegment>(256);
        var trees = new List<TreeCluster>(512);

        foreach (var chunk in streamer.LoadedChunks.Values)
        {
            buildings.AddRange(chunk.Buildings);
            trenches.AddRange(chunk.Trenches);
            streets.AddRange(chunk.LocalRoads);
            trees.AddRange(chunk.Trees);
        }

        bool showLevelEFeatures = zoom.ActiveLevel == ZoomLevel.E;

        // 1. Buildings
        RenderedBuildings = buildings.Count;
        var bMm = _buildingsMm.Multimesh;
        bMm.InstanceCount = buildings.Count;

        var beacons = new List<(Vector3 Pos, Color Col, float Scale)>(256);
        for (int i = 0; i < buildings.Count; i++)
        {
            var b = buildings[i];
            float y = TerrainAtlasRenderer.SampleVisualY(_map, b.Position);
            var local = FloatingOrigin.ToLocal(b.Position, cameraOrigin, y + b.HeightMeters * 0.5f);
            var basis = Basis.FromScale(new Vector3(b.WidthMeters, b.HeightMeters, b.DepthMeters));
            bMm.SetInstanceTransform(i, new Transform3D(basis, new Vector3(local.X, local.Y, local.Z)));
            bMm.SetInstanceColor(i, GetBuildingColor(b));

            // Level E Tactical Feature Beacons floating right over building roof!
            if (showLevelEFeatures && b.TacticalTraits != BuildingTacticalTrait.None)
            {
                float roofY = y + b.HeightMeters + 2.6f;
                int offsetIdx = 0;
                if (b.TacticalTraits.HasFlag(BuildingTacticalTrait.SniperNest))
                    beacons.Add((new Vector3(local.X + (offsetIdx++ * 3.8f), roofY, local.Z), new Color(0.15f, 0.90f, 1.0f), 1.7f));
                if (b.TacticalTraits.HasFlag(BuildingTacticalTrait.AmmoDepot))
                    beacons.Add((new Vector3(local.X + (offsetIdx++ * 3.8f), roofY, local.Z), new Color(1.0f, 0.72f, 0.12f), 1.7f));
                if (b.TacticalTraits.HasFlag(BuildingTacticalTrait.ForwardBase))
                    beacons.Add((new Vector3(local.X + (offsetIdx++ * 3.8f), roofY, local.Z), new Color(0.20f, 0.95f, 0.42f), 1.7f));
            }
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

        // 3. Trenches (Visible strictly at Level E!)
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
                // Outer raised soil/sandbag parapet berm
                var bermBasis = rot * Basis.FromScale(new Vector3(len + 1.2f, 1.3f, tr.WidthMeters + 2.8f));
                bermMm.SetInstanceTransform(i, new Transform3D(bermBasis, new Vector3(local.X, local.Y, local.Z)));
                bermMm.SetInstanceColor(i, tr.Owner == FactionId.Valdoria
                    ? new Color(0.46f, 0.42f, 0.32f)
                    : new Color(0.48f, 0.38f, 0.30f));

                // Inner dark recessed trench channel
                var cutBasis = rot * Basis.FromScale(new Vector3(len + 0.6f, 1.5f, tr.WidthMeters));
                cutMm.SetInstanceTransform(i, new Transform3D(cutBasis, new Vector3(local.X, local.Y + 0.25f, local.Z)));
                cutMm.SetInstanceColor(i, new Color(0.11f, 0.09f, 0.07f));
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
            float y = TerrainAtlasRenderer.SampleVisualY(_map, mid) + 0.45f;
            var local = FloatingOrigin.ToLocal(mid, cameraOrigin, y);
            var basis = new Basis(Vector3.Up, yaw) * Basis.FromScale(new Vector3(len, 0.35f, r.WidthMeters));
            stMm.SetInstanceTransform(i, new Transform3D(basis, new Vector3(local.X, local.Y, local.Z)));
            stMm.SetInstanceColor(i, new Color(0.28f, 0.29f, 0.32f));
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
            trMm.SetInstanceColor(i, new Color(0.16f, 0.30f, 0.16f));
        }
    }

    private void ClearAll()
    {
        RenderedBuildings = 0;
        RenderedTrenches = 0;
        _buildingsMm.Multimesh.InstanceCount = 0;
        _traitBeaconsMm.Multimesh.InstanceCount = 0;
        _trenchCutsMm.Multimesh.InstanceCount = 0;
        _trenchBermsMm.Multimesh.InstanceCount = 0;
        _streetsMm.Multimesh.InstanceCount = 0;
        _treesMm.Multimesh.InstanceCount = 0;
    }

    private static Color GetBuildingColor(BuildingInstance b) => b.Kind switch
    {
        BuildingKind.HighRise => new Color(0.58f, 0.66f, 0.74f),
        BuildingKind.Warehouse => new Color(0.62f, 0.54f, 0.44f),
        BuildingKind.Industrial => new Color(0.50f, 0.52f, 0.55f),
        BuildingKind.MilitaryBunker => b.Owner == FactionId.Valdoria
            ? new Color(0.36f, 0.44f, 0.48f)
            : new Color(0.48f, 0.39f, 0.36f),
        BuildingKind.Hangar => new Color(0.44f, 0.48f, 0.52f),
        _ => new Color(0.70f, 0.68f, 0.63f)
    };
}
