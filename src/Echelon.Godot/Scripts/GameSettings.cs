using System;
using Godot;

namespace Echelon.GodotClient;

/// <summary>
/// Persisted basic user settings (Volume & Windowed Resolution) stored in user://settings.cfg.
/// Default run mode is strictly Windowed (1280x720).
/// </summary>
public sealed class GameSettings
{
    private const string SettingsPath = "user://settings.cfg";

    public static readonly Vector2I[] SupportedResolutions =
    {
        new(1280, 720),
        new(1600, 900),
        new(1920, 1080),
        new(2560, 1440)
    };

    public float MasterVolume { get; set; } = 0.80f;
    public float MusicVolume { get; set; } = 0.65f;
    public float SfxVolume { get; set; } = 0.85f;
    public int ResolutionIndex { get; set; } = 0; // Default 1280x720 Windowed

    public Vector2I CurrentResolution => SupportedResolutions[Math.Clamp(ResolutionIndex, 0, SupportedResolutions.Length - 1)];

    public static GameSettings Load()
    {
        var s = new GameSettings();
        var cfg = new ConfigFile();
        if (cfg.Load(SettingsPath) == Error.Ok)
        {
            s.MasterVolume = (float)cfg.GetValue("audio", "master_volume", 0.80f);
            s.MusicVolume = (float)cfg.GetValue("audio", "music_volume", 0.65f);
            s.SfxVolume = (float)cfg.GetValue("audio", "sfx_volume", 0.85f);
            s.ResolutionIndex = Math.Clamp((int)cfg.GetValue("video", "resolution_index", 0), 0, SupportedResolutions.Length - 1);
        }
        return s;
    }

    public void Save()
    {
        var cfg = new ConfigFile();
        cfg.SetValue("audio", "master_volume", MasterVolume);
        cfg.SetValue("audio", "music_volume", MusicVolume);
        cfg.SetValue("audio", "sfx_volume", SfxVolume);
        cfg.SetValue("video", "resolution_index", ResolutionIndex);
        cfg.Save(SettingsPath);
    }

    public void ApplyVideo(bool skipResizeForCapture = false)
    {
        if (skipResizeForCapture) return;

        // Keep default run mode strictly Windowed per owner requirement
        DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed);

        var target = CurrentResolution;
        var screenUsable = DisplayServer.ScreenGetUsableRect(DisplayServer.WindowGetCurrentScreen());
        // Clamp safely to usable desktop bounds so window chrome is always reachable
        int w = Math.Min(target.X, Math.Max(800, screenUsable.Size.X - 40));
        int h = Math.Min(target.Y, Math.Max(600, screenUsable.Size.Y - 60));
        var finalSize = new Vector2I(w, h);

        DisplayServer.WindowSetSize(finalSize);
        var centeredPos = screenUsable.Position + (screenUsable.Size - finalSize) / 2;
        DisplayServer.WindowSetPosition(centeredPos);
    }

    public void ApplyAudio()
    {
        SetBusLinearVolume("Master", MasterVolume);
        SetBusLinearVolume("Music", MusicVolume);
        SetBusLinearVolume("SFX", SfxVolume);
    }

    private static void SetBusLinearVolume(string busName, float linear)
    {
        int idx = AudioServer.GetBusIndex(busName);
        if (idx < 0) return;
        float clamped = Math.Clamp(linear, 0.0f, 1.0f);
        AudioServer.SetBusMute(idx, clamped <= 0.001f);
        AudioServer.SetBusVolumeDb(idx, clamped <= 0.001f ? -80f : Mathf.LinearToDb(clamped));
    }
}
