using Echelon.Core.World;

namespace Echelon.Core.Zoom;

/// <summary>
/// Five discrete strategic-to-tactical zoom layers defined in the Echelon vision.
/// </summary>
public enum ZoomLevel
{
    /// <summary>Regional/National Atlas (Divisions, key cities, borders; no animations).</summary>
    A = 0,
    /// <summary>Sub-regional/Provincial (Towns/villages, Brigades; no animations).</summary>
    B = 1,
    /// <summary>Operational/Municipal (City districts, airfields, supply camps, Battalions; no animations).</summary>
    C = 2,
    /// <summary>Operational-Tactical Corridor (Roads, buildings, tank columns, infantry clusters; limited animations).</summary>
    D = 3,
    /// <summary>Tactical Battlefield (Individual tanks/artillery/infantry, trenches, sniper/ammo/FOB traits; full animations).</summary>
    E = 4
}

/// <summary>
/// Continuous logarithmic orthographic camera state mapped cleanly onto Levels A through E.
/// </summary>
public sealed class ZoomController
{
    public const double MinViewWidthMeters = 75.0;      // Tight Level E tactical closeup
    public const double MaxViewWidthMeters = 42_000.0;  // Full Level A two-country atlas
    public const double LevelABoundary = 14_000.0;
    public const double LevelBBoundary = 5_000.0;
    public const double LevelCBoundary = 1_800.0;
    public const double LevelDBoundary = 450.0;

    public WorldPos2D FocusWorld { get; private set; }
    public double ViewWidthMeters { get; private set; }
    public WorldBounds ClampBounds { get; }

    public ZoomController(WorldPos2D initialFocus, double initialViewWidthMeters, WorldBounds clampBounds)
    {
        ClampBounds = clampBounds;
        ViewWidthMeters = Math.Clamp(initialViewWidthMeters, MinViewWidthMeters, MaxViewWidthMeters);
        FocusWorld = ClampFocus(initialFocus);
    }

    public ZoomLevel ActiveLevel => Classify(ViewWidthMeters);

    public bool AnimationsEnabled => ActiveLevel >= ZoomLevel.D;
    public bool FullCombatAnimationsEnabled => ActiveLevel == ZoomLevel.E;
    public bool StreamMicroChunks => ViewWidthMeters <= LevelCBoundary * 1.15;

    public static ZoomLevel Classify(double viewWidthMeters)
    {
        if (viewWidthMeters >= LevelABoundary) return ZoomLevel.A;
        if (viewWidthMeters >= LevelBBoundary) return ZoomLevel.B;
        if (viewWidthMeters >= LevelCBoundary) return ZoomLevel.C;
        if (viewWidthMeters >= LevelDBoundary) return ZoomLevel.D;
        return ZoomLevel.E;
    }

    /// <summary>
    /// Preset orthographic width (meters) for instant jump/capture of a given level.
    /// </summary>
    public static double PresetWidthForLevel(ZoomLevel level) => level switch
    {
        ZoomLevel.A => 32_000.0,
        ZoomLevel.B => 9_000.0,
        ZoomLevel.C => 3_000.0,
        ZoomLevel.D => 950.0,
        ZoomLevel.E => 220.0,
        _ => 32_000.0
    };

    /// <summary>
    /// Computes smooth 0..1 visibility alpha for a specific zoom layer to avoid harsh pop-in.
    /// </summary>
    public float GetLayerAlpha(ZoomLevel layer)
    {
        double w = ViewWidthMeters;
        return layer switch
        {
            ZoomLevel.A => SmoothStep(11_000.0, 15_500.0, w),
            ZoomLevel.B => SmoothBand(w, 4_200.0, 5_500.0, 12_500.0, 16_000.0),
            ZoomLevel.C => SmoothBand(w, 1_450.0, 2_000.0, 4_400.0, 5_800.0),
            ZoomLevel.D => SmoothBand(w, 360.0, 520.0, 1_550.0, 2_100.0),
            ZoomLevel.E => 1.0f - SmoothStep(380.0, 540.0, w),
            _ => 0.0f
        };
    }

    /// <summary>
    /// Smoothly blends camera elevation pitch from steeper top-down Atlas (A-C) to classic isometric (D-E).
    /// Returns degrees from horizontal (e.g. 68 deg at Level A -> 35.264 deg true isometric at Levels D-E).
    /// </summary>
    public float GetCameraPitchDegrees()
    {
        // Blend between 35.264 deg (classic isometric at Level D/E) and 62 deg (readable atlas at Level A/B)
        float t = SmoothStep(1_600.0, 12_000.0, ViewWidthMeters);
        return 35.264f + (62.0f - 35.264f) * t;
    }

    public void SetView(WorldPos2D focus, double viewWidthMeters)
    {
        ViewWidthMeters = Math.Clamp(viewWidthMeters, MinViewWidthMeters, MaxViewWidthMeters);
        FocusWorld = ClampFocus(focus);
    }

    public void JumpToLevel(ZoomLevel level, WorldPos2D? targetFocus = null)
    {
        ViewWidthMeters = PresetWidthForLevel(level);
        if (targetFocus.HasValue)
            FocusWorld = ClampFocus(targetFocus.Value);
    }

    public void Pan(double deltaWorldX, double deltaWorldZ)
    {
        FocusWorld = ClampFocus(FocusWorld.Offset(deltaWorldX, deltaWorldZ));
    }

    /// <summary>
    /// Logarithmic zoom anchored to an arbitrary world point (such as the mouse cursor ground hit).
    /// Positive steps zoom IN (reduce ViewWidthMeters); negative steps zoom OUT.
    /// </summary>
    public void ApplyLogarithmicZoom(double scrollSteps, WorldPos2D cursorAnchorWorld, double factorPerStep = 1.18)
    {
        double oldWidth = ViewWidthMeters;
        double scale = Math.Pow(factorPerStep, -scrollSteps);
        double newWidth = Math.Clamp(oldWidth * scale, MinViewWidthMeters, MaxViewWidthMeters);
        if (Math.Abs(newWidth - oldWidth) < 1e-9)
            return;

        double ratio = newWidth / oldWidth;
        // Keep cursorAnchorWorld pinned at the exact same normalized screen offset.
        double newFocusX = cursorAnchorWorld.X + (FocusWorld.X - cursorAnchorWorld.X) * ratio;
        double newFocusZ = cursorAnchorWorld.Z + (FocusWorld.Z - cursorAnchorWorld.Z) * ratio;

        ViewWidthMeters = newWidth;
        FocusWorld = ClampFocus(new WorldPos2D(newFocusX, newFocusZ));
    }

    public WorldBounds ComputeVisibleBounds(double aspectRatio)
    {
        double safeAspect = Math.Max(0.5, aspectRatio);
        double heightMeters = ViewWidthMeters / safeAspect;
        // Account for isometric foreshortening (camera pitch) on Z span
        double pitchRad = GetCameraPitchDegrees() * Math.PI / 180.0;
        double groundDepth = heightMeters / Math.Max(0.45, Math.Sin(pitchRad));
        return WorldBounds.FromCenterAndSize(FocusWorld, ViewWidthMeters * 1.15, groundDepth * 1.15);
    }

    private WorldPos2D ClampFocus(WorldPos2D p)
        => new(Math.Clamp(p.X, ClampBounds.MinX, ClampBounds.MaxX),
               Math.Clamp(p.Z, ClampBounds.MinZ, ClampBounds.MaxZ));

    private static float SmoothStep(double edge0, double edge1, double x)
    {
        double t = Math.Clamp((x - edge0) / (edge1 - edge0), 0.0, 1.0);
        return (float)(t * t * (3.0 - 2.0 * t));
    }

    private static float SmoothBand(double x, double fadeIn0, double fadeIn1, double fadeOut0, double fadeOut1)
    {
        float up = SmoothStep(fadeIn0, fadeIn1, x);
        float down = 1.0f - SmoothStep(fadeOut0, fadeOut1, x);
        return up * down;
    }
}
