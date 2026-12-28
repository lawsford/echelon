using System;
using Godot;

namespace Echelon.GodotClient;

/// <summary>
/// Code-first audio bus setup, looping music/ambience players, and throttled pooled SFX playback.
/// Loads procedural WAV clips from res://Assets/Audio/ (packed cleanly into exported .pck).
/// </summary>
public sealed partial class AudioManager : Node
{
    private AudioStreamPlayer _musicPlayer = null!;
    private AudioStreamPlayer _ambiencePlayer = null!;
    private AudioStreamPlayer[] _sfxPool = Array.Empty<AudioStreamPlayer>();
    private int _sfxCursor;

    private AudioStream? _menuTheme;
    private AudioStream? _battleAmbience;
    private AudioStream? _uiClick;
    private AudioStream? _uiHover;
    private AudioStream? _zoomTick;
    private AudioStream? _tankFire;
    private AudioStream? _explosion;

    private double _lastFireSfxTime = -10.0;
    private double _lastExplosionSfxTime = -10.0;

    public override void _Ready()
    {
        Name = "AudioManager";
        EnsureAudioBuses();

        _musicPlayer = new AudioStreamPlayer { Name = "MusicPlayer", Bus = "Music" };
        _ambiencePlayer = new AudioStreamPlayer { Name = "AmbiencePlayer", Bus = "SFX", VolumeDb = -8.0f };
        AddChild(_musicPlayer);
        AddChild(_ambiencePlayer);

        // Seamless manual loop fallback in case WAV loop flag isn't set in .import
        _musicPlayer.Finished += () => { if (_musicPlayer.Stream != null) _musicPlayer.Play(); };
        _ambiencePlayer.Finished += () => { if (_ambiencePlayer.Stream != null) _ambiencePlayer.Play(); };

        _sfxPool = new AudioStreamPlayer[10];
        for (int i = 0; i < _sfxPool.Length; i++)
        {
            _sfxPool[i] = new AudioStreamPlayer { Name = $"SfxPlayer_{i}", Bus = "SFX" };
            AddChild(_sfxPool[i]);
        }

        _menuTheme = LoadWav("res://Assets/Audio/menu_theme.wav", loop: true);
        _battleAmbience = LoadWav("res://Assets/Audio/battle_ambience.wav", loop: true);
        _uiClick = LoadWav("res://Assets/Audio/ui_click.wav", loop: false);
        _uiHover = LoadWav("res://Assets/Audio/ui_hover.wav", loop: false);
        _zoomTick = LoadWav("res://Assets/Audio/zoom_tick.wav", loop: false);
        _tankFire = LoadWav("res://Assets/Audio/tank_fire.wav", loop: false);
        _explosion = LoadWav("res://Assets/Audio/explosion.wav", loop: false);
    }

    private static void EnsureAudioBuses()
    {
        EnsureBus("Music");
        EnsureBus("SFX");
    }

    private static void EnsureBus(string name)
    {
        if (AudioServer.GetBusIndex(name) >= 0) return;
        int idx = AudioServer.BusCount;
        AudioServer.AddBus(idx);
        AudioServer.SetBusName(idx, name);
        AudioServer.SetBusSend(idx, "Master");
    }

    private static AudioStream? LoadWav(string resPath, bool loop)
    {
        if (!ResourceLoader.Exists(resPath))
        {
            GD.PushWarning($"[AudioManager] Missing audio resource: {resPath}");
            return null;
        }
        var stream = ResourceLoader.Load<AudioStream>(resPath);
        if (loop && stream is AudioStreamWav wav)
            wav.LoopMode = AudioStreamWav.LoopModeEnum.Forward;
        return stream;
    }

    public void PlayMenuAudio()
    {
        _ambiencePlayer.Stop();
        if (_menuTheme != null && (_musicPlayer.Stream != _menuTheme || !_musicPlayer.Playing))
        {
            _musicPlayer.Stream = _menuTheme;
            _musicPlayer.VolumeDb = -2.0f;
            _musicPlayer.Play();
        }
    }

    public void PlayGameplayAudio()
    {
        // Keep the tactical theme gently underneath + layer battlefield ambience
        if (_menuTheme != null)
        {
            _musicPlayer.Stream = _menuTheme;
            _musicPlayer.VolumeDb = -10.0f;
            if (!_musicPlayer.Playing) _musicPlayer.Play();
        }
        if (_battleAmbience != null && !_ambiencePlayer.Playing)
        {
            _ambiencePlayer.Stream = _battleAmbience;
            _ambiencePlayer.VolumeDb = -9.0f;
            _ambiencePlayer.Play();
        }
    }

    public void PlayUiClick() => PlaySfx(_uiClick, -4.0f, 1.0f);
    public void PlayUiHover() => PlaySfx(_uiHover, -12.0f, 1.0f);
    public void PlayZoomTick(int levelIndex) => PlaySfx(_zoomTick, -11.0f, 0.88f + levelIndex * 0.07f);

    public void TryPlayTankFire(double nowSec)
    {
        if (nowSec - _lastFireSfxTime < 0.22) return;
        _lastFireSfxTime = nowSec;
        float pitch = 0.88f + (float)((nowSec * 13.7) % 0.24);
        PlaySfx(_tankFire, -8.0f, pitch);
    }

    public void TryPlayExplosion(double nowSec)
    {
        if (nowSec - _lastExplosionSfxTime < 0.28) return;
        _lastExplosionSfxTime = nowSec;
        float pitch = 0.84f + (float)((nowSec * 9.3) % 0.28);
        PlaySfx(_explosion, -6.5f, pitch);
    }

    private void PlaySfx(AudioStream? stream, float volumeDb, float pitchScale)
    {
        if (stream == null || _sfxPool.Length == 0) return;
        var player = _sfxPool[_sfxCursor];
        _sfxCursor = (_sfxCursor + 1) % _sfxPool.Length;
        player.Stream = stream;
        player.VolumeDb = volumeDb;
        player.PitchScale = pitchScale;
        player.Play();
    }
}
