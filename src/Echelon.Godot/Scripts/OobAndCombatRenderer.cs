using System;
using System.Collections.Generic;
using Echelon.Core.Map;
using Echelon.Core.Oob;
using Echelon.Core.World;
using Echelon.Core.Zoom;
using Godot;

namespace Echelon.GodotClient;

/// <summary>
/// GPU-instanced renderer for:
/// - Level D: Large moving tank columns & infantry clusters (limited animation)
/// - Level E: Individual tanks (hull + independently aiming turret/barrel), artillery, IFVs,
///   infantry squads, projectiles/tracers, ballistic artillery arcs, explosions, and smoking wrecks!
/// </summary>
public sealed partial class OobAndCombatRenderer : Node3D
{
    private readonly TheaterMap _map;
    private readonly TheaterSimulation _sim;
    private readonly List<int> _visibleUnitScratch = new(512);

    // Level D column batches
    private MultiMeshInstance3D _columnMarkersMm = null!;

    // Level E individual unit batches
    private MultiMeshInstance3D _vehicleHullsMm = null!;
    private MultiMeshInstance3D _vehicleTurretsMm = null!;
    private MultiMeshInstance3D _vehicleBarrelsMm = null!;
    private MultiMeshInstance3D _infantryMm = null!;
    private MultiMeshInstance3D _wrecksMm = null!;

    // Level E combat VFX batches
    private MultiMeshInstance3D _projectilesMm = null!;
    private MultiMeshInstance3D _explosionsMm = null!;

    public int VisibleUnitsCount { get; private set; }
    public int DestroyedUnitsInView { get; private set; }

    public OobAndCombatRenderer(TheaterMap map, TheaterSimulation sim)
    {
        _map = map;
        _sim = sim;
        Name = "OobAndCombatRenderer";
    }

    public override void _Ready()
    {
        var litMat = new StandardMaterial3D { VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, Roughness = 0.65f, Metallic = 0.2f };
        var glowMat = new StandardMaterial3D
        {
            VertexColorUseAsAlbedo = true,
            VertexColorIsSrgb = true,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha
        };

        _columnMarkersMm = CreateBatch("LevelDColumns", new BoxMesh { Size = Vector3.One }, litMat);
        _vehicleHullsMm = CreateBatch("VehicleHulls", new BoxMesh { Size = Vector3.One }, litMat);
        _vehicleTurretsMm = CreateBatch("VehicleTurrets", new BoxMesh { Size = Vector3.One }, litMat);
        _vehicleBarrelsMm = CreateBatch("VehicleBarrels", new BoxMesh { Size = Vector3.One }, litMat);
        _infantryMm = CreateBatch("InfantrySquads", new CapsuleMesh { Radius = 0.65f, Height = 2.4f, RadialSegments = 6, Rings = 2 }, litMat);
        _wrecksMm = CreateBatch("DestroyedWrecks", new BoxMesh { Size = Vector3.One },
            new StandardMaterial3D { VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, Roughness = 0.95f });
        _projectilesMm = CreateBatch("Projectiles", new BoxMesh { Size = Vector3.One }, glowMat);
        _explosionsMm = CreateBatch("Explosions", new SphereMesh { Radius = 1.0f, Height = 2.0f, RadialSegments = 10, Rings = 6 }, glowMat);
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
        var inst = new MultiMeshInstance3D { Name = nodeName, Multimesh = mm, MaterialOverride = mat };
        AddChild(inst);
        return inst;
    }

    public void UpdateVisuals(WorldPos2D cameraOrigin, WorldBounds visibleBounds, ZoomController zoom)
    {
        // Levels A, B, C render zero 3D unit animations (strictly NATO APP-6 icons on HUD)
        if (zoom.ActiveLevel < ZoomLevel.D)
        {
            ClearAll();
            return;
        }

        if (zoom.ActiveLevel == ZoomLevel.D)
        {
            RenderLevelDColumns(cameraOrigin, visibleBounds);
            ClearLevelEBatches();
            return;
        }

        // Level E: Individual tanks, artillery, infantry, projectiles, explosions, and wrecks
        _columnMarkersMm.Multimesh.InstanceCount = 0;
        RenderLevelEBattlefield(cameraOrigin, visibleBounds);
    }

    private void RenderLevelDColumns(WorldPos2D cameraOrigin, WorldBounds visibleBounds)
    {
        var query = visibleBounds.Expand(300.0);
        var entries = new List<(Transform3D Xform, Color Col)>(256);

        foreach (var col in _sim.Columns)
        {
            if (!query.Contains(col.CurrentPos)) continue;
            var baseColor = col.Faction == FactionId.Valdoria
                ? new Color(0.22f, 0.56f, 0.95f)
                : new Color(0.92f, 0.28f, 0.24f);

            float yaw = -(float)col.HeadingRadians;
            var rot = new Basis(Vector3.Up, yaw);
            double dir = col.Faction == FactionId.Valdoria ? 1.0 : -1.0;

            if (col.PrimaryCategory == UnitCategory.InfantrySquad)
            {
                // Infantry unit cluster: 3x2 formation blocks
                for (int ix = 0; ix < 3; ix++)
                {
                    for (int iz = -1; iz <= 1; iz += 2)
                    {
                        var p = col.CurrentPos.Offset(-dir * ix * 18.0, iz * 14.0);
                        float y = TerrainAtlasRenderer.SampleVisualY(_map, p) + 3.2f;
                        var local = FloatingOrigin.ToLocal(p, cameraOrigin, y);
                        var basis = rot * Basis.FromScale(new Vector3(10.0f, 5.5f, 10.0f));
                        entries.Add((new Transform3D(basis, new Vector3(local.X, local.Y, local.Z)), baseColor.Lightened(0.15f)));
                    }
                }
            }
            else
            {
                // Armored tank/artillery column: 4 elongated convoy elements in echelon
                for (int k = 0; k < 4; k++)
                {
                    var p = col.CurrentPos.Offset(-dir * k * 24.0, (k % 2 == 0 ? -1 : 1) * 9.0);
                    float y = TerrainAtlasRenderer.SampleVisualY(_map, p) + 3.6f;
                    var local = FloatingOrigin.ToLocal(p, cameraOrigin, y);
                    var basis = rot * Basis.FromScale(new Vector3(17.0f, 6.0f, 9.5f));
                    entries.Add((new Transform3D(basis, new Vector3(local.X, local.Y, local.Z)), baseColor));
                }
            }
        }

        VisibleUnitsCount = entries.Count;
        DestroyedUnitsInView = 0;
        var mm = _columnMarkersMm.Multimesh;
        mm.InstanceCount = entries.Count;
        for (int i = 0; i < entries.Count; i++)
        {
            mm.SetInstanceTransform(i, entries[i].Xform);
            mm.SetInstanceColor(i, entries[i].Col);
        }
    }

    private void RenderLevelEBattlefield(WorldPos2D cameraOrigin, WorldBounds visibleBounds)
    {
        var query = visibleBounds.Expand(120.0);
        _sim.QueryVisibleUnits(query, _visibleUnitScratch);
        var unitsSpan = _sim.Units;

        var hulls = new List<(Transform3D Xform, Color Col)>(256);
        var turrets = new List<(Transform3D Xform, Color Col)>(256);
        var barrels = new List<(Transform3D Xform, Color Col)>(256);
        var infantry = new List<(Transform3D Xform, Color Col)>(256);
        var wrecks = new List<(Transform3D Xform, Color Col)>(64);

        int destroyedCount = 0;

        for (int idx = 0; idx < _visibleUnitScratch.Count; idx++)
        {
            ref readonly var u = ref unitsSpan[_visibleUnitScratch[idx]];
            float groundY = TerrainAtlasRenderer.SampleVisualY(_map, u.Position);

            if (u.IsDestroyed)
            {
                destroyedCount++;
                var local = FloatingOrigin.ToLocal(u.Position, cameraOrigin, groundY + 1.2f);
                var wBasis = new Basis(Vector3.Up, -u.HeadingRadians) * Basis.FromScale(new Vector3(7.4f, 2.2f, 3.8f));
                wrecks.Add((new Transform3D(wBasis, new Vector3(local.X, local.Y, local.Z)), new Color(0.14f, 0.12f, 0.11f)));
                continue;
            }

            var factionColor = u.Faction == FactionId.Valdoria
                ? new Color(0.24f, 0.56f, 0.92f)
                : new Color(0.88f, 0.27f, 0.23f);

            if (u.Category == UnitCategory.InfantrySquad)
            {
                // Render a 3-soldier infantry fireteam cluster
                for (int m = 0; m < 3; m++)
                {
                    double ox = (m == 0 ? 1.5 : -1.4);
                    double oz = (m == 0 ? 0.0 : (m == 1 ? -1.8 : 1.8));
                    var mp = u.Position.Offset(ox, oz);
                    var local = FloatingOrigin.ToLocal(mp, cameraOrigin, groundY + 1.25f);
                    infantry.Add((new Transform3D(Basis.Identity, new Vector3(local.X, local.Y, local.Z)), factionColor.Lightened(0.22f)));
                }
            }
            else
            {
                // Armored Vehicle: Tank (MBT), Artillery (SPG), or IFV
                bool isArty = u.Category == UnitCategory.Artillery;
                bool isTank = u.Category == UnitCategory.Tank;

                float hullLen = isArty ? 8.8f : (isTank ? 7.9f : 6.6f);
                float hullWid = isTank ? 3.8f : 3.3f;
                float hullHgt = isArty ? 2.4f : 1.9f;

                var localHull = FloatingOrigin.ToLocal(u.Position, cameraOrigin, groundY + hullHgt * 0.5f);
                var hullRot = new Basis(Vector3.Up, -u.HeadingRadians);
                hulls.Add((new Transform3D(hullRot * Basis.FromScale(new Vector3(hullLen, hullHgt, hullWid)),
                    new Vector3(localHull.X, localHull.Y, localHull.Z)), factionColor.Darkened(0.18f)));

                // Independently aiming Turret + Barrel!
                float turretY = groundY + hullHgt + 0.7f;
                var localTurret = FloatingOrigin.ToLocal(u.Position, cameraOrigin, turretY);
                var turretRot = new Basis(Vector3.Up, -u.TurretYawRadians);
                float turLen = isArty ? 4.4f : (isTank ? 3.9f : 2.6f);
                float turWid = isTank ? 2.7f : 2.2f;
                turrets.Add((new Transform3D(turretRot * Basis.FromScale(new Vector3(turLen, 1.3f, turWid)),
                    new Vector3(localTurret.X, localTurret.Y, localTurret.Z)), factionColor.Lightened(0.12f)));

                // Barrel pointing forward along turret yaw (elevated slightly for SPG artillery)
                float barrelLen = isArty ? 7.2f : (isTank ? 5.6f : 3.4f);
                float barrelPitch = isArty ? 0.38f : 0.03f;
                var dirVec = new Vector3(MathF.Cos(u.TurretYawRadians), MathF.Sin(barrelPitch), MathF.Sin(u.TurretYawRadians));
                var barrelPos = new Vector3(localTurret.X, localTurret.Y + 0.2f, localTurret.Z) + dirVec * (barrelLen * 0.55f);
                var barrelBasis = turretRot * new Basis(Vector3.Back, barrelPitch) * Basis.FromScale(new Vector3(barrelLen, 0.42f, 0.42f));
                barrels.Add((new Transform3D(barrelBasis, barrelPos), new Color(0.20f, 0.22f, 0.25f)));
            }
        }

        VisibleUnitsCount = _visibleUnitScratch.Count;
        DestroyedUnitsInView = destroyedCount;

        UploadBatch(_vehicleHullsMm, hulls);
        UploadBatch(_vehicleTurretsMm, turrets);
        UploadBatch(_vehicleBarrelsMm, barrels);
        UploadBatch(_infantryMm, infantry);
        UploadBatch(_wrecksMm, wrecks);

        // Live Projectiles (Direct-fire tank tracers + parabolic artillery arcs)
        var projs = _sim.ActiveProjectiles;
        var pMm = _projectilesMm.Multimesh;
        pMm.InstanceCount = projs.Count;
        for (int i = 0; i < projs.Count; i++)
        {
            var p = projs[i];
            float t = Math.Clamp(p.ElapsedSeconds / Math.Max(0.01f, p.DurationSeconds), 0f, 1f);
            var curWorld = WorldPos2D.Lerp(p.Start, p.End, t);
            float arc = 4f * t * (1f - t) * p.ArcHeightMeters;
            float y = (p.StartY + (p.EndY - p.StartY) * t) * 0.65f + arc + 1.2f;
            var local = FloatingOrigin.ToLocal(curWorld, cameraOrigin, y);

            double dx = p.End.X - p.Start.X;
            double dz = p.End.Z - p.Start.Z;
            float yaw = -(float)Math.Atan2(dz, dx);
            float tracerLen = p.IsArtillery ? 9.5f : 11.0f;
            var basis = new Basis(Vector3.Up, yaw) * Basis.FromScale(new Vector3(tracerLen, 0.9f, 0.9f));
            pMm.SetInstanceTransform(i, new Transform3D(basis, new Vector3(local.X, local.Y, local.Z)));
            pMm.SetInstanceColor(i, p.IsArtillery
                ? new Color(1.0f, 0.55f, 0.12f, 0.98f)
                : new Color(1.0f, 0.94f, 0.45f, 0.98f));
        }

        // Live Impact Explosions
        var exps = _sim.ActiveExplosions;
        var eMm = _explosionsMm.Multimesh;
        eMm.InstanceCount = exps.Count;
        for (int i = 0; i < exps.Count; i++)
        {
            var ex = exps[i];
            float t = Math.Clamp(ex.ElapsedSeconds / Math.Max(0.01f, ex.DurationSeconds), 0f, 1f);
            float radius = ex.RadiusMeters * (0.35f + 0.85f * MathF.Sin(t * MathF.PI * 0.85f));
            float y = TerrainAtlasRenderer.SampleVisualY(_map, ex.Position) + radius * 0.45f;
            var local = FloatingOrigin.ToLocal(ex.Position, cameraOrigin, y);
            eMm.SetInstanceTransform(i, new Transform3D(Basis.FromScale(Vector3.One * radius), new Vector3(local.X, local.Y, local.Z)));
            var col = new Color(1.0f, 0.62f, 0.15f, 0.92f).Lerp(new Color(0.22f, 0.20f, 0.19f, 0.15f), t);
            eMm.SetInstanceColor(i, col);
        }
    }

    private static void UploadBatch(MultiMeshInstance3D target, List<(Transform3D Xform, Color Col)> items)
    {
        var mm = target.Multimesh;
        mm.InstanceCount = items.Count;
        for (int i = 0; i < items.Count; i++)
        {
            mm.SetInstanceTransform(i, items[i].Xform);
            mm.SetInstanceColor(i, items[i].Col);
        }
    }

    private void ClearLevelEBatches()
    {
        _vehicleHullsMm.Multimesh.InstanceCount = 0;
        _vehicleTurretsMm.Multimesh.InstanceCount = 0;
        _vehicleBarrelsMm.Multimesh.InstanceCount = 0;
        _infantryMm.Multimesh.InstanceCount = 0;
        _wrecksMm.Multimesh.InstanceCount = 0;
        _projectilesMm.Multimesh.InstanceCount = 0;
        _explosionsMm.Multimesh.InstanceCount = 0;
    }

    private void ClearAll()
    {
        VisibleUnitsCount = 0;
        DestroyedUnitsInView = 0;
        _columnMarkersMm.Multimesh.InstanceCount = 0;
        ClearLevelEBatches();
    }
}
