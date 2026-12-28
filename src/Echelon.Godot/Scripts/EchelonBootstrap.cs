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
    private MapMaterials _materials = null!;
    private TerrainAtlasRenderer _terrain = null!;
    private MicroChunkRenderer _microChunks = null!;
    private OobAndCombatRenderer _combat = null!;
    private TacticalOverlayHud _hud = null!;
    private InspectorHud _inspector = null!;
    private StartMenuUi _startMenu = null!;

    private bool _inGame;
    private bool _dragging;
    private Vector2 _lastMousePos;
    private ZoomLevel _lastLevelForChunks = ZoomLevel.A;
    private ZoomLevel _lastAudioZoomLevel = ZoomLevel.A;
    private int _prevProjectileCount;
    private int _prevExplosionCount;

    // Automated Visual Verification Harness state (--capture-poc-views=<dir>)
    private string? _captureOutDir;
    private int _captureStage = -1;
    private int _captureWarmupFrames;
    private const int CaptureFramesPerStage = 12; // Enough for GPU timings to settle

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
        _sim = new TheaterSimulation(_map) { FreezeCombatVfx = true }; // Movement, AI & dynamic borders live; Level E explosion VFX frozen
        _zoom = new ZoomController(_map.Bounds.Center.Offset(-1_800, 1_100), 40_500.0, _map.Bounds);

        SetupEnvironmentAndLighting();
        SetupOrthographicCamera();

        _materials = new MapMaterials(_map);
        _terrain = new TerrainAtlasRenderer(_map, _materials);
        _microChunks = new MicroChunkRenderer(_map, _materials);
        _combat = new OobAndCombatRenderer(_map, _sim);
        AddChild(_terrain);
        AddChild(_microChunks);
        AddChild(_combat);

        var canvasLayer = new CanvasLayer { Name = "UiCanvasLayer" };
        _hud = new TacticalOverlayHud(_map, _sim, _zoom, _streamer, _microChunks, _combat, _camera);
        _hud.Visible = false;
        canvasLayer.AddChild(_hud);

        _inspector = new InspectorHud(_map, _sim, _audio, pos => _zoom.SetView(pos, _zoom.ViewWidthMeters));
        _inspector.Visible = false;
        canvasLayer.AddChild(_inspector);

        _startMenu = new StartMenuUi(_settings, _audio, Enter1v1Match, () => GetTree().Quit(0));
        canvasLayer.AddChild(_startMenu);
        AddChild(canvasLayer);

        EnterStartMenu();
        SyncCameraAndWorld(0.0);

        if (_captureOutDir != null)
        {
            Directory.CreateDirectory(_captureOutDir);
            RenderingServer.ViewportSetMeasureRenderTime(GetViewport().GetViewportRid(), true);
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
        _inspector.Visible = false;
        _inspector.ClearSelection();
        _startMenu.ShowMain();
        _zoom.SetView(_map.Bounds.Center.Offset(-1_800, 1_100), 40_500.0);
        if (_captureOutDir == null)
            _audio.PlayMenuAudio();
    }

    private void Enter1v1Match()
    {
        // Spin up the fixed 1v1 theater directly with no extra prompts or options
        _inGame = true;
        _sim.Clock.IsPaused = false;
        _startMenu.HideMenu();
        _hud.Visible = true;
        _inspector.Visible = true;
        _inspector.ClearSelection();
        _zoom.SetView(_map.Bounds.Center.Offset(-1_800, 1_100), 40_500.0);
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
            BackgroundColor = MapMaterials.BackdropColor,
            Sky = sky,
            AmbientLightSource = Godot.Environment.AmbientSource.Sky,
            AmbientLightSkyContribution = 1.0f,
            AmbientLightEnergy = 0.75f,
            ReflectedLightSource = Godot.Environment.ReflectionSource.Sky,
            TonemapMode = Godot.Environment.ToneMapper.Aces,
            TonemapExposure = 1.0f,
            SsaoEnabled = true,
            SsaoRadius = 2.6f,
            SsaoIntensity = 1.6f,
            SsaoPower = 1.5f
        };
        AddChild(new WorldEnvironment { Name = "TacticalEnvironment", Environment = env });

        _sun = new DirectionalLight3D
        {
            Name = "TacticalSun",
            LightEnergy = 1.35f,
            LightColor = new Color(1.0f, 0.95f, 0.87f),
            ShadowEnabled = false,
            // An orthographic view is equally detailed everywhere, so one full-resolution map beats distance splits
            DirectionalShadowMode = DirectionalLight3D.ShadowMode.Orthogonal,
            DirectionalShadowFadeStart = 1.0f,
            ShadowOpacity = 0.86f,
            ShadowBias = 0.05f,
            ShadowNormalBias = 1.2f,
            ShadowBlur = 1.0f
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
                case Key.Key1: _zoom.SetView(_map.Bounds.Center.Offset(-1_800, 1_100), 40_500.0); break;
                case Key.Key2: _zoom.SetView(_map.PrimaryFlashpoint.Offset(0, -300), 10_500.0); break;
                case Key.Key3: _zoom.SetView(_map.PrimaryFlashpoint, 3_600.0); break;
                case Key.Key4: _zoom.SetView(_map.PrimaryFlashpoint.Offset(-420, -40), 760.0); break;
                case Key.Key5: _zoom.SetView(_map.PrimaryFlashpoint.Offset(-500, -50), 210.0); break;
                case Key.Space: _sim.Clock.IsPaused = !_sim.Clock.IsPaused; _audio.PlayUiClick(); break;
                case Key.Equal: _sim.Clock.SetSpeedPreset(_sim.Clock.SpeedPresetIndex + 1); _audio.PlayUiClick(); break;
                case Key.Minus: _sim.Clock.SetSpeedPreset(_sim.Clock.SpeedPresetIndex - 1); _audio.PlayUiClick(); break;
            }
        }

        if (!_inGame) return;

        if (@event is InputEventMouseButton mb)
        {
            if (mb.ButtonIndex == MouseButton.Left && mb.Pressed && !_inspector.IsScreenPointOverUi(mb.Position))
            {
                HandleLeftClickInspect(mb.Position);
            }
            else if (mb.ButtonIndex == MouseButton.WheelUp && mb.Pressed)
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
            SyncCameraAndWorld(delta);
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

        if (curLevel == ZoomLevel.E && !_sim.Clock.IsPaused)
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
        // Sit as close as possible without clipping the bottom of the view: the shadow map has to cover this whole depth range
        bool tactical = _zoom.ActiveLevel >= ZoomLevel.D;
        float camDist = tactical
            ? _camera.Size * 0.5f / MathF.Tan(pitchRad) + 160f
            : MathF.Max(1_200f, (float)_zoom.ViewWidthMeters * 0.9f);
        _camera.Far = camDist * 2f + (tactical ? 0f : 2_000f);

        var offset = new Vector3(
            MathF.Sin(yawRad) * MathF.Cos(pitchRad),
            MathF.Sin(pitchRad),
            MathF.Cos(yawRad) * MathF.Cos(pitchRad)) * camDist;

        _camera.Position = new Vector3(0f, focusY, 0f) + offset;
        _camera.LookAt(new Vector3(0f, focusY, 0f), Vector3.Up);

        var visibleBounds = _zoom.ComputeVisibleBounds(aspect);
        _sun.ShadowEnabled = tactical;
        _sun.DirectionalShadowMaxDistance = _camera.Far;
        _materials.Sync(_zoom, (float)(_zoom.ViewWidthMeters / Math.Max(1f, vpSize.X)), _sim.Territory);
        _terrain.SyncOriginAndZoom(_zoom.FocusWorld, _zoom);

        bool chunksChanged = _streamer.Update(visibleBounds, _zoom.StreamMicroChunks);
        if (chunksChanged || _zoom.ActiveLevel != _lastLevelForChunks)
        {
            _microChunks.RebuildFromChunks(_streamer, _zoom.FocusWorld, _zoom);
            _lastLevelForChunks = _zoom.ActiveLevel;
        }
        _microChunks.SyncOrigin(_zoom.FocusWorld);

        if (dt > 0.0)
            _sim.Tick(dt, _zoom.ActiveLevel, visibleBounds);

        _combat.UpdateVisuals(_zoom.FocusWorld, visibleBounds, _zoom);
        if (_hud.Visible)
        {
            _hud.SelectedWorldPos = _inspector.GetSelectedWorldPos();
            _hud.QueueRedraw();
            _inspector.RefreshLiveReadouts();
        }
    }

    private void HandleLeftClickInspect(Vector2 screenPos)
    {
        var level = _zoom.ActiveLevel;

        // 1. Levels A-C: Pick nearest visible NATO APP-6 marker on screen
        if (level == ZoomLevel.A && TryPickClosestScreenMarker(_sim.Divisions.Count, i => _sim.Divisions[i].Position, screenPos, 34f, out int divIdx))
        {
            _audio.PlayUiClick();
            _inspector.Select(new TacticalSelection(SelectionKind.Division, divIdx));
            return;
        }
        if (level == ZoomLevel.B && TryPickClosestScreenMarker(_sim.Brigades.Count, i => _sim.Brigades[i].Position, screenPos, 30f, out int bdeIdx))
        {
            _audio.PlayUiClick();
            _inspector.Select(new TacticalSelection(SelectionKind.Brigade, bdeIdx));
            return;
        }
        if (level == ZoomLevel.C && TryPickClosestScreenMarker(_sim.Battalions.Count, i => _sim.Battalions[i].Position, screenPos, 28f, out int bnIdx))
        {
            _audio.PlayUiClick();
            _inspector.Select(new TacticalSelection(SelectionKind.Battalion, bnIdx));
            return;
        }

        // 2. Levels D-E: Pick unit/column first, then building under cursor
        var worldHit = ScreenToWorldGround(screenPos);
        if (level == ZoomLevel.D)
        {
            int bestCol = -1;
            double bestDist = 75.0;
            for (int i = 0; i < _sim.Columns.Count; i++)
            {
                double d = _sim.Columns[i].CurrentPos.DistanceTo(worldHit);
                if (d < bestDist) { bestDist = d; bestCol = i; }
            }
            if (bestCol >= 0)
            {
                _audio.PlayUiClick();
                _inspector.Select(new TacticalSelection(SelectionKind.Company, _sim.Columns[bestCol].CompanyIndex));
                return;
            }
        }
        else if (level == ZoomLevel.E)
        {
            int bestUnit = -1;
            double bestDist = 16.0;
            var units = _sim.Units;
            for (int i = 0; i < units.Length; i++)
            {
                double d = units[i].Position.DistanceTo(worldHit);
                if (d < bestDist) { bestDist = d; bestUnit = i; }
            }
            if (bestUnit >= 0)
            {
                _audio.PlayUiClick();
                _inspector.Select(new TacticalSelection(SelectionKind.Unit, bestUnit));
                return;
            }
        }

        // 3. Pick Building at Levels D & E
        if (level >= ZoomLevel.D)
        {
            BuildingInstance? bestBldg = null;
            double bestDist = 20.0;
            foreach (var chunk in _streamer.LoadedChunks.Values)
            {
                foreach (var b in chunk.Buildings)
                {
                    double d = b.Position.DistanceTo(worldHit);
                    if (d < bestDist) { bestDist = d; bestBldg = b; }
                }
            }
            if (bestBldg != null)
            {
                _audio.PlayUiClick();
                _inspector.Select(new TacticalSelection(SelectionKind.Building, -1, bestBldg));
                return;
            }
        }

        _inspector.ClearSelection();
    }

    private bool TryPickClosestScreenMarker(int count, Func<int, WorldPos2D> getPos, Vector2 screenPos, float maxPx, out int bestIndex)
    {
        bestIndex = -1;
        float best = maxPx;
        for (int i = 0; i < count; i++)
        {
            var wp = getPos(i);
            float y = TerrainAtlasRenderer.SampleVisualY(_map, wp) + 8f;
            var local = FloatingOrigin.ToLocal(wp, _zoom.FocusWorld, y);
            var pt3 = new Vector3(local.X, local.Y, local.Z);
            if (_camera.IsPositionBehind(pt3)) continue;
            var sp = _camera.UnprojectPosition(pt3);
            float d = sp.DistanceTo(screenPos);
            if (d < best) { best = d; bestIndex = i; }
        }
        return bestIndex >= 0;
    }

    private void PositionForCaptureStage(int stage)
    {
        switch (stage)
        {
            case 0: // Start Menu (Main)
                _inGame = false;
                _hud.Visible = false;
                _inspector.Visible = false;
                _startMenu.ShowMain();
                _zoom.SetView(_map.Bounds.Center.Offset(-1_800, 1_100), 40_500.0);
                break;
            case 1: // T+0h Level A: Armies & dynamic borders start at the outer theater edges!
                _inGame = true;
                _startMenu.HideMenu();
                _hud.Visible = true;
                _inspector.Visible = true;
                _inspector.ClearSelection();
                _zoom.SetView(_map.Bounds.Center.Offset(-1_800, 1_100), 40_500.0);
                break;
            case 2: // T+3h Level A: Both AI armies rolling inward across unclaimed center!
                AdvanceSimForCapture(3.0);
                _zoom.SetView(_map.Bounds.Center.Offset(-1_800, 1_100), 40_500.0);
                break;
            case 3: // T+9h Level A: Armies meet along the dynamic frontline + Unit Hierarchy Inspector open!
                AdvanceSimForCapture(6.0);
                _zoom.SetView(_map.Bounds.Center.Offset(-1_800, 1_100), 40_500.0);
                _inspector.Select(new TacticalSelection(SelectionKind.Unit, 0));
                break;
            case 4: // Level D: Advancing column on terrain/highway + Company/Unit Hierarchy Inspector open!
                _zoom.SetView(_sim.Columns[0].CurrentPos, 850.0);
                _inspector.Select(new TacticalSelection(SelectionKind.Unit, _sim.Columns[0].UnitStartIndex));
                break;
            case 5: // Level E: Bruckenfeld downtown + Building Hierarchy Inspector open (showing 7 conversion traits!)
                _zoom.SetView(_map.PrimaryFlashpoint.Offset(-500, -50), 210.0);
                SyncCameraAndWorld(0.0);
                BuildingInstance? sampleBldg = null;
                foreach (var ch in _streamer.LoadedChunks.Values)
                {
                    foreach (var b in ch.Buildings)
                    {
                        if (b.Archetype == BuildingArchetype.CivicTownHall || b.Archetype == BuildingArchetype.CornerMansardL)
                        {
                            sampleBldg = b;
                            break;
                        }
                    }
                    if (sampleBldg != null) break;
                }
                if (sampleBldg != null)
                    _inspector.Select(new TacticalSelection(SelectionKind.Building, -1, sampleBldg));
                break;
        }
        SyncCameraAndWorld(0.0);
    }

    private void AdvanceSimForCapture(double totalHours)
    {
        const double step = 0.1;
        int steps = (int)Math.Round(totalHours / step);
        for (int i = 0; i < steps; i++)
        {
            double dh = _sim.Clock.AdvanceSimulatedHours(step);
            _sim.TickSimulatedHours(dh, ZoomLevel.A, _map.Bounds);
        }
    }

    private void RunAutomatedVisualCaptureStep()
    {
        SyncCameraAndWorld(0.0);
        _captureWarmupFrames++;
        if (_captureWarmupFrames < CaptureFramesPerStage) return;

        string[] names = { "menu_main", "mech_t0_edges", "mech_t3_advancing", "mech_t9_frontline_unit_hier", "mech_levelD_march", "mech_levelE_bldg_hier" };
        string outPath = Path.Combine(_captureOutDir!, $"{names[_captureStage]}.png");
        var img = GetViewport().GetTexture().GetImage();
        img.SavePng(outPath);

        GD.Print($"[POC-CAPTURE] Saved {names[_captureStage]}.png | Clock={_sim.Clock.FormatHourlyDisplay()} | VLD={_sim.Territory.ValdoriaControlPct:F1}% | KRS={_sim.Territory.KorseniaControlPct:F1}% | Level={_zoom.ActiveLevel} | Bldgs={_microChunks.RenderedBuildings}");

        _captureStage++;
        _captureWarmupFrames = 0;

        if (_captureStage >= names.Length)
        {
            GD.Print("[POC-CAPTURE] All mechanics demo views captured successfully.");
            GetTree().Quit(0);
            return;
        }

        PositionForCaptureStage(_captureStage);
    }
}
