using System;
using Godot;

namespace Echelon.GodotClient;

/// <summary>
/// Clean, tactical Start Menu (Play, Settings, Exit only) + basic Settings panel (Volume & Resolution only).
/// Overlaid atop the live Level A strategic theater backdrop.
/// </summary>
public sealed partial class StartMenuUi : Control
{
    private readonly GameSettings _settings;
    private readonly AudioManager _audio;
    private readonly Action _onPlay;
    private readonly Action _onExit;

    private Control _mainPanel = null!;
    private Control _settingsPanel = null!;

    private Label _masterValLabel = null!;
    private Label _musicValLabel = null!;
    private Label _sfxValLabel = null!;
    private OptionButton _resDropdown = null!;

    public StartMenuUi(GameSettings settings, AudioManager audio, Action onPlay, Action onExit)
    {
        _settings = settings;
        _audio = audio;
        _onPlay = onPlay;
        _onExit = onExit;
        Name = "StartMenuUi";
    }

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        // Subtle dark vignette over the live Level A theater backdrop
        var backdrop = new ColorRect
        {
            Color = new Color(0.03f, 0.05f, 0.08f, 0.62f),
            MouseFilter = MouseFilterEnum.Stop
        };
        backdrop.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(backdrop);

        BuildMainPanel();
        BuildSettingsPanel();
        ShowMain();
    }

    public void ShowMain()
    {
        Visible = true;
        _mainPanel.Visible = true;
        _settingsPanel.Visible = false;
    }

    public void ShowSettings()
    {
        Visible = true;
        _mainPanel.Visible = false;
        _settingsPanel.Visible = true;
    }

    public void HideMenu()
    {
        Visible = false;
    }

    private void BuildMainPanel()
    {
        var center = new CenterContainer();
        center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(center);
        _mainPanel = center;

        var card = CreateStyledCard(420);
        center.AddChild(card);

        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 14);
        card.AddChild(vbox);

        var title = new Label
        {
            Text = "ECHELON",
            HorizontalAlignment = HorizontalAlignment.Center
        };
        title.AddThemeFontSizeOverride("font_size", 42);
        title.AddThemeColorOverride("font_color", new Color(0.86f, 0.94f, 1.0f));
        vbox.AddChild(title);

        var subtitle = new Label
        {
            Text = "MODERN ALL-OUT WARFARE  //  PRE-ALPHA POC",
            HorizontalAlignment = HorizontalAlignment.Center
        };
        subtitle.AddThemeFontSizeOverride("font_size", 12);
        subtitle.AddThemeColorOverride("font_color", new Color(0.45f, 0.72f, 0.92f));
        vbox.AddChild(subtitle);

        vbox.AddChild(new HSeparator());

        // Strictly Play, Settings, and Exit only
        var playBtn = CreateMenuButton("PLAY", primary: true);
        playBtn.Pressed += () =>
        {
            _audio.PlayUiClick();
            _onPlay();
        };
        vbox.AddChild(playBtn);

        var settingsBtn = CreateMenuButton("SETTINGS", primary: false);
        settingsBtn.Pressed += () =>
        {
            _audio.PlayUiClick();
            ShowSettings();
        };
        vbox.AddChild(settingsBtn);

        var exitBtn = CreateMenuButton("EXIT", primary: false);
        exitBtn.Pressed += () =>
        {
            _audio.PlayUiClick();
            _onExit();
        };
        vbox.AddChild(exitBtn);

        var footer = new Label
        {
            Text = "1v1 Theater: Valdoria vs Korsenia  |  Levels A–E  |  Windowed",
            HorizontalAlignment = HorizontalAlignment.Center
        };
        footer.AddThemeFontSizeOverride("font_size", 11);
        footer.AddThemeColorOverride("font_color", new Color(0.56f, 0.64f, 0.72f));
        vbox.AddChild(footer);
    }

    private void BuildSettingsPanel()
    {
        var center = new CenterContainer();
        center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(center);
        _settingsPanel = center;

        var card = CreateStyledCard(460);
        center.AddChild(card);

        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 14);
        card.AddChild(vbox);

        var heading = new Label
        {
            Text = "SETTINGS",
            HorizontalAlignment = HorizontalAlignment.Center
        };
        heading.AddThemeFontSizeOverride("font_size", 26);
        heading.AddThemeColorOverride("font_color", new Color(0.86f, 0.94f, 1.0f));
        vbox.AddChild(heading);
        vbox.AddChild(new HSeparator());

        // Volume sliders (Master, Music, SFX)
        _masterValLabel = AddVolumeRow(vbox, "Master Volume", _settings.MasterVolume, val =>
        {
            _settings.MasterVolume = val;
            _settings.ApplyAudio();
            _settings.Save();
        });

        _musicValLabel = AddVolumeRow(vbox, "Music Volume", _settings.MusicVolume, val =>
        {
            _settings.MusicVolume = val;
            _settings.ApplyAudio();
            _settings.Save();
        });

        _sfxValLabel = AddVolumeRow(vbox, "SFX Volume", _settings.SfxVolume, val =>
        {
            _settings.SfxVolume = val;
            _settings.ApplyAudio();
            _settings.Save();
            _audio.PlayUiHover();
        });

        vbox.AddChild(new HSeparator());

        // Resolution selector (Windowed mode)
        var resRow = new HBoxContainer();
        resRow.AddThemeConstantOverride("separation", 12);
        var resLabel = new Label
        {
            Text = "Resolution (Windowed)",
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        resLabel.AddThemeFontSizeOverride("font_size", 14);
        resRow.AddChild(resLabel);

        _resDropdown = new OptionButton { CustomMinimumSize = new Vector2(180, 34) };
        foreach (var r in GameSettings.SupportedResolutions)
            _resDropdown.AddItem($"{r.X} x {r.Y}");
        _resDropdown.Selected = _settings.ResolutionIndex;
        _resDropdown.ItemSelected += idx =>
        {
            _audio.PlayUiClick();
            _settings.ResolutionIndex = (int)idx;
            _settings.ApplyVideo();
            _settings.Save();
        };
        resRow.AddChild(_resDropdown);
        vbox.AddChild(resRow);

        vbox.AddChild(new HSeparator());

        var backBtn = CreateMenuButton("BACK", primary: true);
        backBtn.Pressed += () =>
        {
            _audio.PlayUiClick();
            ShowMain();
        };
        vbox.AddChild(backBtn);
    }

    private Label AddVolumeRow(VBoxContainer parent, string labelText, float initial, Action<float> onChanged)
    {
        var row = new VBoxContainer();
        row.AddThemeConstantOverride("separation", 4);

        var header = new HBoxContainer();
        var nameLbl = new Label { Text = labelText, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        nameLbl.AddThemeFontSizeOverride("font_size", 14);
        var valLbl = new Label { Text = $"{Mathf.RoundToInt(initial * 100)}%" };
        valLbl.AddThemeFontSizeOverride("font_size", 14);
        valLbl.AddThemeColorOverride("font_color", new Color(0.55f, 0.85f, 1.0f));
        header.AddChild(nameLbl);
        header.AddChild(valLbl);
        row.AddChild(header);

        var slider = new HSlider
        {
            MinValue = 0.0,
            MaxValue = 1.0,
            Step = 0.05,
            Value = initial,
            CustomMinimumSize = new Vector2(0, 24)
        };
        slider.ValueChanged += v =>
        {
            float fv = (float)v;
            valLbl.Text = $"{Mathf.RoundToInt(fv * 100)}%";
            onChanged(fv);
        };
        row.AddChild(slider);
        parent.AddChild(row);
        return valLbl;
    }

    private PanelContainer CreateStyledCard(float minWidth)
    {
        var panel = new PanelContainer { CustomMinimumSize = new Vector2(minWidth, 0) };
        var sb = new StyleBoxFlat
        {
            BgColor = new Color(0.06f, 0.09f, 0.13f, 0.94f),
            BorderColor = new Color(0.32f, 0.58f, 0.82f, 0.90f),
            BorderWidthTop = 2,
            BorderWidthBottom = 2,
            BorderWidthLeft = 2,
            BorderWidthRight = 2,
            CornerRadiusTopLeft = 6,
            CornerRadiusTopRight = 6,
            CornerRadiusBottomLeft = 6,
            CornerRadiusBottomRight = 6,
            ContentMarginLeft = 28,
            ContentMarginRight = 28,
            ContentMarginTop = 24,
            ContentMarginBottom = 24
        };
        panel.AddThemeStyleboxOverride("panel", sb);
        return panel;
    }

    private Button CreateMenuButton(string text, bool primary)
    {
        var btn = new Button
        {
            Text = text,
            CustomMinimumSize = new Vector2(0, 44)
        };
        btn.AddThemeFontSizeOverride("font_size", 16);

        var normal = new StyleBoxFlat
        {
            BgColor = primary ? new Color(0.14f, 0.38f, 0.64f, 0.95f) : new Color(0.11f, 0.16f, 0.22f, 0.95f),
            BorderColor = primary ? new Color(0.45f, 0.78f, 1.0f, 0.95f) : new Color(0.30f, 0.42f, 0.54f, 0.85f),
            BorderWidthTop = 1,
            BorderWidthBottom = 1,
            BorderWidthLeft = 1,
            BorderWidthRight = 1,
            CornerRadiusTopLeft = 4,
            CornerRadiusTopRight = 4,
            CornerRadiusBottomLeft = 4,
            CornerRadiusBottomRight = 4
        };
        var hover = (StyleBoxFlat)normal.Duplicate();
        hover.BgColor = primary ? new Color(0.20f, 0.48f, 0.78f, 1.0f) : new Color(0.17f, 0.24f, 0.33f, 1.0f);

        btn.AddThemeStyleboxOverride("normal", normal);
        btn.AddThemeStyleboxOverride("hover", hover);
        btn.AddThemeStyleboxOverride("pressed", hover);
        btn.MouseEntered += () => _audio.PlayUiHover();
        return btn;
    }
}
