using System;
using System.IO;
using Echelon.Core.Map;
using Echelon.Core.Oob;
using Echelon.Core.World;
using Echelon.Core.Zoom;
using Godot;

namespace Echelon.GodotClient;

/// <summary>
/// Code-first root bootstrap for Echelon (Pre-Alpha POC Skeleton).
/// Wires Orthographic 3D camera (no rotation), 64-bit Floating Origin, Chunk Streamer,
/// OOB Simulation, NATO APP-6 HUD, interactive controls, and automated CLI visual verification mode.
/// </summary>
public partial class EchelonBootstrap : Node3D
{
    private TheaterMap _map = null!;
    private ChunkStreamer _streamer = null!;
    private TheaterSimulation _sim = null!;
    private ZoomController _zoom = null!;

    private Camera3D _camera = null!;
    private TerrainAtlasRenderer _terrain = null!;
    private MicroChunkRenderer _microChunks = null!;
    private OobAndCombatRenderer _combat = null!;
    private TacticalOverlayHud _hud = null!;

    private bool _paused;
    private bool _dragging;
    private Vector2 _lastMousePos;
    private WorldPos2D _lastOriginForChunks = new(double.NaN, double.NaN);
    private ZoomLevel _lastLevelForChunks = ZoomLevel.A;

    // Automated Visual Verification Harness state (--capture-poc-views=<dir>)
    private string? _captureOutDir;
    private int _captureStage = -1;
    private int _captureWarmupFrames;

    // Fixed isometric yaw (-45 deg = looking NE->SW, zero rotation in Build 1)
    private const float FixedIsometricYawDeg = 45.0f;

    public override void _Ready()
    {
        ParseCliArgs();

        _map = TheaterGenerator.CreateDefaultTheater();
        _streamer = new ChunkStreamer(_map);
        _sim = new TheaterSimulation(_map);
        _zoom = new ZoomController(_map.Bounds.Center, ZoomController.PresetWidthForLevel(ZoomLevel.A), _map.Bounds);

        SetupEnvironmentAndLighting();
        SetupOrthographicCamera();

        _terrain = new TerrainAtlasRenderer(_map);
        _microChunks = new MicroChunkRenderer(_map);
        _combat = new OobAndCombatRenderer(_map, _sim);
        AddChild(_terrain);
        AddChild(_microChunks);
        AddChild(_combat);

        var canvasLayer = new CanvasLayer { Name = "HudCanvasLayer" };
        _hud = new TacticalOverlayHud(_map, _sim, _zoom, _streamer, _microChunks, _combat, _camera);
        canvasLayer.AddChild(_hud);
        AddChild(canvasLayer);

        SyncCameraAndWorld(0.016);

        if (_captureOutDir != null)
        {
            Directory.CreateDirectory(_captureOutDir);
            _captureStage = 0;
            _captureWarmupFrames = 0;
            PositionCameraForCaptureStage(0);
        }
    }

    private void ParseCliArgs()
    {
        foreach (string arg in OS.GetCmdlineUserArgs())
        {
            if (arg.StartsWith("--capture-poc-views=", StringComparison.OrdinalIgnoreCase))
                _captureOutDir = arg.Substring("--capture-poc-views=".Length).Trim('"');
        }
    }

    private void SetupEnvironmentAndLighting()
    {
        var env = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Color,
            BackgroundColor = new Color(0.08f, 0.11f, 0.15f),
            AmbientLightSource = Godot.Environment.AmbientSource.Color,
            AmbientLightColor = new Color(0.75f, 0.80f, 0.88f),
            AmbientLightEnergy = 0.65f
        };
        AddChild(new WorldEnvironment { Name = "TacticalEnvironment", Environment = env });

        var sun = new DirectionalLight3D
        {
            Name = "TacticalSun",
            LightEnergy = 1.15f,
            LightColor = new Color(1.0f, 0.96f, 0.90f),
            ShadowEnabled = false // Kept clean & fast for 32km ortho POC
        };
        sun.RotationDegrees = new Vector3(-52f, 32f, 0f);
        AddChild(sun);
    }

    private void SetupOrthographicCamera()
    {
        _camera = new Camera3D
        {
            Name = "IsometricOrthoCamera",
            Projection = Camera3D.ProjectionType.Orthogonal,
            Current = true,
            Near = 1.0f,
            Far = 80_000.0f
        };
        AddChild(_camera);
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (_captureOutDir != null) return;

        if (@event is InputEventKey key && key.Pressed && !key.Echo)
        {
            switch (key.Keycode)
            {
                case Key.Key1: _zoom.JumpToLevel(ZoomLevel.A, _map.Bounds.Center); break;
                case Key.Key2: _zoom.JumpToLevel(ZoomLevel.B, _map.PrimaryFlashpoint.Offset(-600, 0)); break;
                case Key.Key3: _zoom.JumpToLevel(ZoomLevel.C, _map.PrimaryFlashpoint); break;
                case Key.Key4: _zoom.JumpToLevel(ZoomLevel.D, _map.PrimaryFlashpoint); break;
                case Key.Key5: _zoom.JumpToLevel(ZoomLevel.E, _map.PrimaryFlashpoint.Offset(-20, 0)); break;
                case Key.Space: _paused = !_paused; break;
            }
        }

        if (@event is InputEventMouseButton mb)
        {
            if (mb.ButtonIndex == MouseButton.WheelUp && mb.Pressed)
            {
                var anchor = ScreenToWorldGround(mb.Position);
                _zoom.ApplyLogarithmicZoom(1.0, anchor);
            }
            else if (mb.ButtonIndex == MouseButton.WheelDown && mb.Pressed)
            {
                var anchor = ScreenToWorldGround(mb.Position);
                _zoom.ApplyLogarithmicZoom(-1.0, anchor);
            }
            else if (mb.ButtonIndex == MouseButton.Right || mb.ButtonIndex == MouseButton.Middle)
            {
                _dragging = mb.Pressed;
                _lastMousePos = mb.Position;
            }
        }

        if (@event is InputEventMouseMotion mm && _dragging)
        {
            var delta = mm.Position - _lastMousePos;
            _lastMousePos = mm.Position;
            PanByScreenDelta(delta);
        }
    }

    public override void _Process(double delta)
    {
        if (_captureOutDir != null)
        {
            RunAutomatedVisualCaptureStep();
            return;
        }

        HandleKeyboardPan(delta);
        SyncCameraAndWorld(_paused ? 0.0 : delta);
    }

    private void HandleKeyboardPan(double delta)
    {
        Vector2 input = Vector2.Zero;
        if (Input.IsKeyPressed(Key.W) || Input.IsKeyPressed(Key.Up)) input.Y -= 1f;
        if (Input.IsKeyPressed(Key.S) || Input.IsKeyPressed(Key.Down)) input.Y += 1f;
        if (Input.IsKeyPressed(Key.A) || Input.IsKeyPressed(Key.Left)) input.X -= 1f;
        if (Input.IsKeyPressed(Key.D) || Input.IsKeyPressed(Key.Right)) input.X += 1f;

        if (input == Vector2.Zero) return;
        input = input.Normalized();
        double speed = _zoom.ViewWidthMeters * 0.65 * delta;

        // Align WASD cleanly with camera screen right/forward vectors
        var right = _camera.GlobalBasis.X;
        var fwd = -_camera.GlobalBasis.Z;
        var flatRight = new Vector2(right.X, right.Z).Normalized();
        var flatUp = new Vector2(fwd.X, fwd.Z).Normalized();

        double dx = (flatRight.X * input.X - flatUp.X * input.Y) * speed;
        double dz = (flatRight.Y * input.X - flatUp.Y * input.Y) * speed;
        _zoom.Pan(dx, dz);
    }

    private void PanByScreenDelta(Vector2 screenDelta)
    {
        var vpSize = GetViewport().GetVisibleRect().Size;
        if (vpSize.X <= 1) return;
        double metersPerPx = _zoom.ViewWidthMeters / vpSize.X;

        var right = _camera.GlobalBasis.X;
        var fwd = -_camera.GlobalBasis.Z;
        var flatRight = new Vector2(right.X, right.Z).Normalized();
        var flatUp = new Vector2(fwd.X, fwd.Z).Normalized();

        double dx = (-flatRight.X * screenDelta.X + flatUp.X * screenDelta.Y * 1.4) * metersPerPx;
        double dz = (-flatRight.Y * screenDelta.X + flatUp.Y * screenDelta.Y * 1.4) * metersPerPx;
        _zoom.Pan(dx, dz);
    }

    private WorldPos2D ScreenToWorldGround(Vector2 screenPos)
    {
        var rayOrigin = _camera.ProjectRayOrigin(screenPos);
        var rayDir = _camera.ProjectRayNormal(screenPos);
        float targetY = TerrainAtlasRenderer.SampleVisualY(_map, _zoom.FocusWorld);
        if (MathF.Abs(rayDir.Y) < 1e-4f) return _zoom.FocusWorld;
        float t = (targetY - rayOrigin.Y) / rayDir.Y;
        var hitLocal = rayOrigin + rayDir * t;
        return FloatingOrigin.ToWorld(new LocalVec3(hitLocal.X, hitLocal.Y, hitLocal.Z), _zoom.FocusWorld);
    }

    private void SyncCameraAndWorld(double dt)
    {
        var vpSize = GetViewport().GetVisibleRect().Size;
        double aspect = vpSize.Y > 1 ? vpSize.X / vpSize.Y : 16.0 / 9.0;

        // Godot Orthographic Camera.Size is vertical height when KeepAspect = KeepHeight (default).
        // Set Size so horizontal visible width equals _zoom.ViewWidthMeters!
        _camera.Size = (float)(_zoom.ViewWidthMeters / aspect);

        float pitchDeg = _zoom.GetCameraPitchDegrees();
        float yawRad = Mathf.DegToRad(FixedIsometricYawDeg);
        float pitchRad = Mathf.DegToRad(pitchDeg);

        float focusY = TerrainAtlasRenderer.SampleVisualY(_map, _zoom.FocusWorld);
        float camDist = MathF.Max(1_200f, (float)_zoom.ViewWidthMeters * 0.9f);

        // Camera orbits around Floating Origin (0, focusY, 0) at fixed yaw (no rotation)
        var offset = new Vector3(
            MathF.Sin(yawRad) * MathF.Cos(pitchRad),
            MathF.Sin(pitchRad),
            MathF.Cos(yawRad) * MathF.Cos(pitchRad)) * camDist;

        _camera.Position = new Vector3(0f, focusY, 0f) + offset;
        _camera.LookAt(new Vector3(0f, focusY, 0f), Vector3.Up);

        var visibleBounds = _zoom.ComputeVisibleBounds(aspect);
        _terrain.SyncOriginAndZoom(_zoom.FocusWorld, _zoom);

        bool chunksChanged = _streamer.Update(visibleBounds, _zoom.StreamMicroChunks);
        bool originMoved = double.IsNaN(_lastOriginForChunks.X)
            || _zoom.FocusWorld.DistanceTo(_lastOriginForChunks) > 0.25
            || _zoom.ActiveLevel != _lastLevelForChunks;

        if (chunksChanged || originMoved)
        {
            _microChunks.RebuildFromChunks(_streamer, _zoom.FocusWorld, _zoom);
            _lastOriginForChunks = _zoom.FocusWorld;
            _lastLevelForChunks = _zoom.ActiveLevel;
        }

        if (dt > 0.0)
            _sim.Tick(dt, _zoom.ActiveLevel, visibleBounds);

        _combat.UpdateVisuals(_zoom.FocusWorld, visibleBounds, _zoom);
        _hud.QueueRedraw();
    }

    private void PositionCameraForCaptureStage(int stage)
    {
        switch (stage)
        {
            case 0: // Level A: Full two-country regional atlas
                _zoom.SetView(_map.Bounds.Center.Offset(0, -1_200), 39_500.0);
                break;
            case 1: // Level B: Sub-regional valley with towns, villages & brigades
                _zoom.SetView(_map.PrimaryFlashpoint.Offset(0, -300), 10_500.0);
                break;
            case 2: // Level C: Operational flashpoint with city districts, supply camps & battalions
                _zoom.SetView(_map.PrimaryFlashpoint, 3_600.0);
                break;
            case 3: // Level D: Sector corridor with roads, buildings & moving tank columns / infantry clusters
                _zoom.SetView(_map.PrimaryFlashpoint, 1_050.0);
                break;
            case 4: // Level E: Tactical battlefield closeup straddling the Line of Contact (both armies, trenches, tactical buildings, tracers & explosions!)
                _zoom.SetView(_map.PrimaryFlashpoint.Offset(-20, 0), 395.0);
                // Pre-warm Level E combat so tracers, artillery arcs, explosions & wrecks are mid-action!
                var bounds = _zoom.ComputeVisibleBounds(16.0 / 9.0);
                for (int i = 0; i < 95; i++)
                    _sim.Tick(0.05, ZoomLevel.E, bounds);
                break;
        }
        SyncCameraAndWorld(0.016);
    }

    private void RunAutomatedVisualCaptureStep()
    {
        SyncCameraAndWorld(0.016);
        _captureWarmupFrames++;
        if (_captureWarmupFrames < 4) return;

        string[] names = { "level_A", "level_B", "level_C", "level_D", "level_E" };
        string outPath = Path.Combine(_captureOutDir!, $"{names[_captureStage]}.png");
        var img = GetViewport().GetTexture().GetImage();
        img.SavePng(outPath);

        GD.Print($"[POC-CAPTURE] Saved {names[_captureStage]}.png | Level={_zoom.ActiveLevel} | Scale={_zoom.ViewWidthMeters:F0}m | Chunks={_streamer.LoadedCount} | Bldgs={_microChunks.RenderedBuildings} | Trenches={_microChunks.RenderedTrenches} | UnitsInView={_combat.VisibleUnitsCount} | Projectiles={_sim.ActiveProjectiles.Count} | Explosions={_sim.ActiveExplosions.Count}");

        _captureStage++;
        _captureWarmupFrames = 0;

        if (_captureStage >= names.Length)
        {
            GD.Print("[POC-CAPTURE] All 5 zoom levels captured successfully.");
            GetTree().Quit(0);
            return;
        }

        PositionCameraForCaptureStage(_captureStage);
    }
}
