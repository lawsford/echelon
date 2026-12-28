using System;
using System.IO;
using Echelon.Core.Map;
using Echelon.Core.Oob;
using Echelon.Core.World;
using Echelon.Core.Zoom;
using Godot;

namespace Echelon.GodotClient;

/// <summary>
/// Code-first root bootstrap for Echelon (Pre-Alpha POC).
/// Boots into the Start Menu (Play / Settings / Exit) over the live Level A theater backdrop,
/// spins up the fixed 1v1 Valdoria vs Korsenia theater directly on Play, and supports
/// automated CLI visual verification (--capture-poc-views=<dir>).
/// </summary>
public partial class EchelonBootstrap : Node3D
{
    private TheaterMap _map = null!;
    private ChunkStreamer _streamer = null!;
    private TheaterSimulation _sim = null!;
    private ZoomController _zoom = null!;
    private GameSettings _settings = null!;
    private AudioManager _audio = null!;

    private Camera3D _camera = null!;
    private DirectionalLight3D _sun = null!;
    private TerrainAtlasRenderer _terrain = null!;
    private MicroChunkRenderer _microChunks = null!;
    private OobAndCombatRenderer _combat = null!;
    private TacticalOverlayHud _hud = null!;
    private StartMenuUi _startMenu = null!;

    private bool _inGame;
    private bool _paused;
    private bool _dragging;
    private Vector2 _lastMousePos;
    private WorldPos2D _lastOriginForChunks = new(double.NaN, double.NaN);
    private ZoomLevel _lastLevelForChunks = ZoomLevel.A;
    private ZoomLevel _lastAudioZoomLevel = ZoomLevel.A;
    private int _prevProjectileCount;
    private int _prevExplosionCount;

    // Automated Visual Verification Harness state (--capture-poc-views=<dir>)
    private string? _captureOutDir;
    private int _captureStage = -1;
    private int _captureWarmupFrames;

    // Fixed isometric yaw (45 deg, zero rotation in Build 1)
    private const float FixedIsometricYawDeg = 45.0f;

    public override void _Ready()
    {
        ParseCliArgs();

        _settings = GameSettings.Load();
        _settings.ApplyVideo(skipResizeForCapture: _captureOutDir != null);

        _audio = new AudioManager();
        AddChild(_audio);
        _settings.ApplyAudio();

        _map = TheaterGenerator.CreateDefaultTheater();
        _streamer = new ChunkStreamer(_map);
        _sim = new TheaterSimulation(_map) { FreezeLevelEAnimations = true }; // Level E combat anims frozen for buildings visual pass
        _zoom = new ZoomController(_map.Bounds.Center.Offset(0, -1_200), 39_500.0, _map.Bounds);

        SetupEnvironmentAndLighting();
        SetupOrthographicCamera();

        _terrain = new TerrainAtlasRenderer(_map);
        _microChunks = new MicroChunkRenderer(_map);
        _combat = new OobAndCombatRenderer(_map, _sim);
        AddChild(_terrain);
        AddChild(_microChunks);
        AddChild(_combat);

        var canvasLayer = new CanvasLayer { Name = "UiCanvasLayer" };
        _hud = new TacticalOverlayHud(_map, _sim, _zoom, _streamer, _microChunks, _combat, _camera);
        _hud.Visible = false;
        canvasLayer.AddChild(_hud);

        _startMenu = new StartMenuUi(_settings, _audio, Enter1v1Match, () => GetTree().Quit(0));
        canvasLayer.AddChild(_startMenu);
        AddChild(canvasLayer);

        EnterStartMenu();
        SyncCameraAndWorld(0.0);

        if (_captureOutDir != null)
        {
            Directory.CreateDirectory(_captureOutDir);
            _captureStage = 0;
            _captureWarmupFrames = 0;
            PositionForCaptureStage(0);
        }
    }

    private void EnterStartMenu()
    {
        _inGame = false;
        _dragging = false;
        _hud.Visible = false;
        _startMenu.ShowMain();
        _zoom.SetView(_map.Bounds.Center.Offset(0, -1_200), 39_500.0);
        if (_captureOutDir == null)
            _audio.PlayMenuAudio();
    }

    private void Enter1v1Match()
    {
        // Spin up the fixed 1v1 theater directly with no extra prompts or options
        _inGame = true;
        _paused = false;
        _startMenu.HideMenu();
        _hud.Visible = true;
        _zoom.SetView(_map.Bounds.Center.Offset(0, -1_200), 39_500.0);
        _lastAudioZoomLevel = _zoom.ActiveLevel;
        if (_captureOutDir == null)
            _audio.PlayGameplayAudio();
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
        var skyMat = new ProceduralSkyMaterial
        {
            SkyTopColor = new Color(0.32f, 0.46f, 0.64f),
            SkyHorizonColor = new Color(0.66f, 0.72f, 0.78f),
            GroundBottomColor = new Color(0.18f, 0.20f, 0.22f),
            GroundHorizonColor = new Color(0.45f, 0.48f, 0.50f)
        };
        var sky = new Sky { SkyMaterial = skyMat };

        var env = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Color,
            BackgroundColor = new Color(0.08f, 0.11f, 0.15f),
            Sky = sky,
            AmbientLightSource = Godot.Environment.AmbientSource.Sky,
            AmbientLightSkyContribution = 0.65f,
            AmbientLightEnergy = 0.42f,
            ReflectedLightSource = Godot.Environment.ReflectionSource.Sky,
            TonemapMode = Godot.Environment.ToneMapper.Aces,
            TonemapExposure = 0.76f,
            SsaoEnabled = true,
            SsaoRadius = 3.2f,
            SsaoIntensity = 2.1f,
            SsaoPower = 1.5f
        };
        AddChild(new WorldEnvironment { Name = "TacticalEnvironment", Environment = env });

        _sun = new DirectionalLight3D
        {
            Name = "TacticalSun",
            LightEnergy = 1.25f,
            LightColor = new Color(1.0f, 0.94f, 0.85f),
            ShadowEnabled = false,
            DirectionalShadowMode = DirectionalLight3D.ShadowMode.Parallel4Splits,
            DirectionalShadowMaxDistance = 1_400f,
            ShadowBias = 0.06f,
            ShadowNormalBias = 1.35f,
            ShadowBlur = 1.5f
        };
        _sun.RotationDegrees = new Vector3(-48f, 28f, 0f);
        AddChild(_sun);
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
            if (key.Keycode == Key.Escape)
            {
                _audio.PlayUiClick();
                if (_inGame)
                    EnterStartMenu();
                else
                    _startMenu.ShowMain();
                return;
            }

            if (!_inGame) return;

            switch (key.Keycode)
            {
                case Key.Key1: _zoom.SetView(_map.Bounds.Center.Offset(0, -1_200), 39_500.0); break;
                case Key.Key2: _zoom.SetView(_map.PrimaryFlashpoint.Offset(0, -300), 10_500.0); break;
                case Key.Key3: _zoom.SetView(_map.PrimaryFlashpoint, 3_600.0); break;
                case Key.Key4: _zoom.SetView(_map.PrimaryFlashpoint.Offset(-420, -40), 760.0); break;
                case Key.Key5: _zoom.SetView(_map.PrimaryFlashpoint.Offset(-500, -50), 210.0); break;
                case Key.Space: _paused = !_paused; _audio.PlayUiClick(); break;
            }
        }

        if (!_inGame) return;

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

        if (_inGame)
        {
            HandleKeyboardPan(delta);
            SyncCameraAndWorld(_paused ? 0.0 : delta);
            UpdateGameplayAudioFeedback();
        }
        else
        {
            SyncCameraAndWorld(0.0);
        }
    }

    private void UpdateGameplayAudioFeedback()
    {
        var curLevel = _zoom.ActiveLevel;
        if (curLevel != _lastAudioZoomLevel)
        {
            _lastAudioZoomLevel = curLevel;
            _audio.PlayZoomTick((int)curLevel);
        }

        if (curLevel == ZoomLevel.E && !_paused)
        {
            double now = Time.GetTicksMsec() * 0.001;
            int projCount = _sim.ActiveProjectiles.Count;
            int expCount = _sim.ActiveExplosions.Count;
            if (projCount > _prevProjectileCount)
                _audio.TryPlayTankFire(now);
            if (expCount > _prevExplosionCount)
                _audio.TryPlayExplosion(now);
            _prevProjectileCount = projCount;
            _prevExplosionCount = expCount;
        }
        else
        {
            _prevProjectileCount = 0;
            _prevExplosionCount = 0;
        }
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

        _camera.Size = (float)(_zoom.ViewWidthMeters / aspect);

        float pitchDeg = _zoom.GetCameraPitchDegrees();
        float yawRad = Mathf.DegToRad(FixedIsometricYawDeg);
        float pitchRad = Mathf.DegToRad(pitchDeg);

        float focusY = TerrainAtlasRenderer.SampleVisualY(_map, _zoom.FocusWorld);
        float camDist = MathF.Max(1_200f, (float)_zoom.ViewWidthMeters * 0.9f);

        var offset = new Vector3(
            MathF.Sin(yawRad) * MathF.Cos(pitchRad),
            MathF.Sin(pitchRad),
            MathF.Cos(yawRad) * MathF.Cos(pitchRad)) * camDist;

        _camera.Position = new Vector3(0f, focusY, 0f) + offset;
        _camera.LookAt(new Vector3(0f, focusY, 0f), Vector3.Up);

        var visibleBounds = _zoom.ComputeVisibleBounds(aspect);
        _sun.ShadowEnabled = _zoom.ActiveLevel >= ZoomLevel.D;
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
        if (_hud.Visible)
            _hud.QueueRedraw();
    }

    private void PositionForCaptureStage(int stage)
    {
        switch (stage)
        {
            case 0: // Start Menu (Main)
                _inGame = false;
                _hud.Visible = false;
                _startMenu.ShowMain();
                _zoom.SetView(_map.Bounds.Center.Offset(0, -1_200), 39_500.0);
                break;
            case 1: // Start Menu (Settings)
                _inGame = false;
                _hud.Visible = false;
                _startMenu.ShowSettings();
                _zoom.SetView(_map.Bounds.Center.Offset(0, -1_200), 39_500.0);
                break;
            case 2: // Level A
                _inGame = true;
                _startMenu.HideMenu();
                _hud.Visible = true;
                _zoom.SetView(_map.Bounds.Center.Offset(0, -1_200), 39_500.0);
                break;
            case 3: // Level B
                _zoom.SetView(_map.PrimaryFlashpoint.Offset(0, -300), 10_500.0);
                break;
            case 4: // Level C
                _zoom.SetView(_map.PrimaryFlashpoint, 3_600.0);
                break;
            case 5: // Level D: Bruckenfeld European urban blocks + river crossing
                _zoom.SetView(_map.PrimaryFlashpoint.Offset(-420, -40), 760.0);
                break;
            case 6: // Level E: Close-up of Bruckenfeld town center showcasing all 9 PBR reference buildings + shadows + SSAO
                _zoom.SetView(_map.PrimaryFlashpoint.Offset(-500, -50), 210.0);
                break;
        }
        SyncCameraAndWorld(0.016);
    }

    private void RunAutomatedVisualCaptureStep()
    {
        SyncCameraAndWorld(0.016);
        _captureWarmupFrames++;
        if (_captureWarmupFrames < 4) return;

        string[] names = { "menu_main", "menu_settings", "level_A", "level_B", "level_C", "level_D", "level_E" };
        string outPath = Path.Combine(_captureOutDir!, $"{names[_captureStage]}.png");
        var img = GetViewport().GetTexture().GetImage();
        img.SavePng(outPath);

        GD.Print($"[POC-CAPTURE] Saved {names[_captureStage]}.png | InGame={_inGame} | Level={_zoom.ActiveLevel} | Scale={_zoom.ViewWidthMeters:F0}m | Chunks={_streamer.LoadedCount} | Bldgs={_microChunks.RenderedBuildings} | Trenches={_microChunks.RenderedTrenches} | Proj={_sim.ActiveProjectiles.Count}");

        _captureStage++;
        _captureWarmupFrames = 0;

        if (_captureStage >= names.Length)
        {
            GD.Print("[POC-CAPTURE] All menu and zoom level captures completed successfully.");
            GetTree().Quit(0);
            return;
        }

        PositionForCaptureStage(_captureStage);
    }
}
