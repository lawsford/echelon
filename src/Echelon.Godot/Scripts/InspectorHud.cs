using System;
using System.Collections.Generic;
using System.Linq;
using Echelon.Core.Map;
using Echelon.Core.Oob;
using Echelon.Core.World;
using Godot;

namespace Echelon.GodotClient;

public enum SelectionKind
{
    None,
    Division,
    Brigade,
    Battalion,
    Company,
    Platoon,
    Unit,
    Building
}

public sealed record TacticalSelection(
    SelectionKind Kind,
    int EntityIndex = -1,
    BuildingInstance? Building = null);

/// <summary>
/// Hosts the top-center Operational Clock & Time-Scale bar (Day/Hour + Pause/1x/4x/12x/30x + Territory %)
/// and the right-hand collapsible Information Expansion Inspector for clicked Units/Formations and Buildings.
/// </summary>
public sealed partial class InspectorHud : Control
{
    private readonly TheaterMap _map;
    private readonly TheaterSimulation _sim;
    private readonly AudioManager _audio;
    private readonly Action<WorldPos2D> _onFocusWorld;

    private Label _clockLabel = null!;
    private Label _territoryLabel = null!;
    private Button _pauseBtn = null!;
    private readonly Button[] _speedBtns = new Button[4];

    private PanelContainer _inspectorPanel = null!;
    private Label _inspectorTitle = null!;
    private Label _inspectorSubtitle = null!;
    private VBoxContainer _hierarchyBox = null!;
    private RichTextLabel _detailsLabel = null!;

    public TacticalSelection CurrentSelection { get; private set; } = new(SelectionKind.None);

    public InspectorHud(TheaterMap map, TheaterSimulation sim, AudioManager audio, Action<WorldPos2D> onFocusWorld)
    {
        _map = map;
        _sim = sim;
        _audio = audio;
        _onFocusWorld = onFocusWorld;
        Name = "InspectorHud";
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        BuildTopClockBar();
        BuildRightInspectorPanel();
        RefreshClockUi();
    }

    public bool IsScreenPointOverUi(Vector2 pos)
    {
        if (_inspectorPanel.Visible && _inspectorPanel.GetGlobalRect().HasPoint(pos))
            return true;
        var topBar = GetNodeOrNull<Control>("ClockBarContainer");
        if (topBar != null && topBar.GetGlobalRect().HasPoint(pos))
            return true;
        return false;
    }

    public void Select(TacticalSelection selection)
    {
        CurrentSelection = selection;
        if (selection.Kind == SelectionKind.None)
        {
            _inspectorPanel.Visible = false;
            return;
        }
        _inspectorPanel.Visible = true;
        RebuildInspectorContent();
    }

    public void ClearSelection() => Select(new TacticalSelection(SelectionKind.None));

    public WorldPos2D? GetSelectedWorldPos() => CurrentSelection.Kind switch
    {
        SelectionKind.Division when ValidIdx(CurrentSelection.EntityIndex, _sim.Divisions.Count) => _sim.Divisions[CurrentSelection.EntityIndex].Position,
        SelectionKind.Brigade when ValidIdx(CurrentSelection.EntityIndex, _sim.Brigades.Count) => _sim.Brigades[CurrentSelection.EntityIndex].Position,
        SelectionKind.Battalion when ValidIdx(CurrentSelection.EntityIndex, _sim.Battalions.Count) => _sim.Battalions[CurrentSelection.EntityIndex].Position,
        SelectionKind.Company when ValidIdx(CurrentSelection.EntityIndex, _sim.Companies.Count) => _sim.Companies[CurrentSelection.EntityIndex].Position,
        SelectionKind.Platoon when ValidIdx(CurrentSelection.EntityIndex, _sim.Platoons.Count) => _sim.Platoons[CurrentSelection.EntityIndex].Position,
        SelectionKind.Unit when ValidIdx(CurrentSelection.EntityIndex, _sim.TotalUnitCount) => _sim.Units[CurrentSelection.EntityIndex].Position,
        SelectionKind.Building when CurrentSelection.Building != null => CurrentSelection.Building.Position,
        _ => null
    };

    public void RefreshLiveReadouts()
    {
        RefreshClockUi();
        if (_inspectorPanel.Visible && CurrentSelection.Kind != SelectionKind.None)
            RefreshDynamicDetailsOnly();
    }

    private void BuildTopClockBar()
    {
        var bar = new PanelContainer { Name = "ClockBarContainer" };
        bar.SetAnchor(Side.Left, 0.5f);
        bar.SetAnchor(Side.Right, 0.5f);
        bar.SetAnchor(Side.Top, 0.0f);
        bar.OffsetLeft = -225;
        bar.OffsetRight = 245;
        bar.OffsetTop = 12;
        bar.OffsetBottom = 76;

        bar.AddThemeStyleboxOverride("panel", MakeCardStyle(new Color(0.05f, 0.08f, 0.12f, 0.90f), new Color(0.32f, 0.58f, 0.82f, 0.85f), 10, 8));
        AddChild(bar);

        var root = new VBoxContainer();
        root.AddThemeConstantOverride("separation", 4);
        bar.AddChild(root);

        var row1 = new HBoxContainer();
        row1.AddThemeConstantOverride("separation", 8);
        root.AddChild(row1);

        _clockLabel = new Label { Text = "DAY 1  06:00  (T+0h)", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _clockLabel.AddThemeFontSizeOverride("font_size", 14);
        _clockLabel.AddThemeColorOverride("font_color", new Color(0.92f, 0.96f, 1.0f));
        row1.AddChild(_clockLabel);

        _pauseBtn = MakeSmallBtn("||", () =>
        {
            _sim.Clock.IsPaused = !_sim.Clock.IsPaused;
            _audio.PlayUiClick();
            RefreshClockUi();
        });
        row1.AddChild(_pauseBtn);

        string[] labels = { "1x", "4x", "12x", "30x" };
        for (int i = 0; i < 4; i++)
        {
            int idx = i;
            _speedBtns[i] = MakeSmallBtn(labels[i], () =>
            {
                _sim.Clock.IsPaused = false;
                _sim.Clock.SetSpeedPreset(idx);
                _audio.PlayUiClick();
                RefreshClockUi();
            });
            row1.AddChild(_speedBtns[i]);
        }

        _territoryLabel = new Label
        {
            Text = "CONTROL — VLD 12% | UNCLAIMED 76% | KRS 12%",
            HorizontalAlignment = HorizontalAlignment.Center
        };
        _territoryLabel.AddThemeFontSizeOverride("font_size", 11);
        _territoryLabel.AddThemeColorOverride("font_color", new Color(0.75f, 0.84f, 0.92f));
        root.AddChild(_territoryLabel);
    }

    private void BuildRightInspectorPanel()
    {
        _inspectorPanel = new PanelContainer
        {
            Name = "HierarchyInspectorPanel",
            Visible = false
        };
        _inspectorPanel.SetAnchor(Side.Left, 1.0f);
        _inspectorPanel.SetAnchor(Side.Right, 1.0f);
        _inspectorPanel.SetAnchor(Side.Top, 0.0f);
        _inspectorPanel.SetAnchor(Side.Bottom, 1.0f);
        _inspectorPanel.OffsetLeft = -368;
        _inspectorPanel.OffsetRight = -14;
        _inspectorPanel.OffsetTop = 14;
        _inspectorPanel.OffsetBottom = -14;

        _inspectorPanel.AddThemeStyleboxOverride("panel", MakeCardStyle(new Color(0.05f, 0.08f, 0.11f, 0.93f), new Color(0.35f, 0.62f, 0.86f, 0.90f), 14, 12));
        AddChild(_inspectorPanel);

        var outer = new VBoxContainer();
        outer.AddThemeConstantOverride("separation", 8);
        _inspectorPanel.AddChild(outer);

        var header = new HBoxContainer();
        outer.AddChild(header);

        var titleCol = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        header.AddChild(titleCol);

        _inspectorTitle = new Label { Text = "INSPECTOR" };
        _inspectorTitle.AddThemeFontSizeOverride("font_size", 15);
        _inspectorTitle.AddThemeColorOverride("font_color", new Color(0.50f, 0.85f, 1.0f));
        titleCol.AddChild(_inspectorTitle);

        _inspectorSubtitle = new Label { Text = "" };
        _inspectorSubtitle.AddThemeFontSizeOverride("font_size", 11);
        _inspectorSubtitle.AddThemeColorOverride("font_color", new Color(0.74f, 0.80f, 0.86f));
        titleCol.AddChild(_inspectorSubtitle);

        var closeBtn = MakeSmallBtn("X", () => { _audio.PlayUiClick(); ClearSelection(); });
        header.AddChild(closeBtn);

        outer.AddChild(new HSeparator());

        var hierHeading = new Label { Text = "COMPLETE HIERARCHY (Click any tier to inspect)" };
        hierHeading.AddThemeFontSizeOverride("font_size", 11);
        hierHeading.AddThemeColorOverride("font_color", new Color(0.88f, 0.82f, 0.52f));
        outer.AddChild(hierHeading);

        var scroll = new ScrollContainer { CustomMinimumSize = new Vector2(0, 250), SizeFlagsVertical = SizeFlags.ExpandFill };
        outer.AddChild(scroll);

        _hierarchyBox = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _hierarchyBox.AddThemeConstantOverride("separation", 3);
        scroll.AddChild(_hierarchyBox);

        outer.AddChild(new HSeparator());

        _detailsLabel = new RichTextLabel
        {
            BbcodeEnabled = true,
            FitContent = true,
            ScrollActive = true,
            CustomMinimumSize = new Vector2(0, 180)
        };
        _detailsLabel.AddThemeFontSizeOverride("normal_font_size", 12);
        outer.AddChild(_detailsLabel);
    }

    private void RefreshClockUi()
    {
        _clockLabel.Text = $"{_sim.Clock.FormatHourlyDisplay()}  [{_sim.Clock.SpeedLabel}]";
        _territoryLabel.Text = $"CONTROL — VLD {_sim.Territory.ValdoriaControlPct:F1}%  |  UNCLAIMED {_sim.Territory.UnclaimedPct:F1}%  |  KRS {_sim.Territory.KorseniaControlPct:F1}%";

        HighlightButton(_pauseBtn, _sim.Clock.IsPaused);
        for (int i = 0; i < _speedBtns.Length; i++)
            HighlightButton(_speedBtns[i], !_sim.Clock.IsPaused && _sim.Clock.SpeedPresetIndex == i);
    }

    private void RebuildInspectorContent()
    {
        foreach (Node child in _hierarchyBox.GetChildren())
            child.QueueFree();

        if (CurrentSelection.Kind == SelectionKind.Building && CurrentSelection.Building != null)
        {
            BuildBuildingHierarchyUi(CurrentSelection.Building);
        }
        else if (CurrentSelection.Kind != SelectionKind.None)
        {
            BuildUnitHierarchyUi(CurrentSelection);
        }
        RefreshDynamicDetailsOnly();
    }

    private void BuildUnitHierarchyUi(TacticalSelection sel)
    {
        int divIdx = -1, bdeIdx = -1, bnIdx = -1, coIdx = -1, plIdx = -1, uIdx = -1;

        switch (sel.Kind)
        {
            case SelectionKind.Division:
                divIdx = sel.EntityIndex;
                break;
            case SelectionKind.Brigade:
                bdeIdx = sel.EntityIndex;
                divIdx = _sim.Brigades[bdeIdx].DivisionIndex;
                break;
            case SelectionKind.Battalion:
                bnIdx = sel.EntityIndex;
                bdeIdx = _sim.Battalions[bnIdx].BrigadeIndex;
                divIdx = _sim.Battalions[bnIdx].DivisionIndex;
                break;
            case SelectionKind.Company:
                coIdx = sel.EntityIndex;
                bnIdx = _sim.Companies[coIdx].BattalionIndex;
                bdeIdx = _sim.Companies[coIdx].BrigadeIndex;
                divIdx = _sim.Companies[coIdx].DivisionIndex;
                break;
            case SelectionKind.Platoon:
                plIdx = sel.EntityIndex;
                coIdx = _sim.Platoons[plIdx].CompanyIndex;
                bnIdx = _sim.Platoons[plIdx].BattalionIndex;
                bdeIdx = _sim.Platoons[plIdx].BrigadeIndex;
                divIdx = _sim.Platoons[plIdx].DivisionIndex;
                break;
            case SelectionKind.Unit:
                uIdx = sel.EntityIndex;
                var u = _sim.Units[uIdx];
                plIdx = u.PlatoonIndex;
                coIdx = u.CompanyIndex;
                bnIdx = u.BattalionIndex;
                bdeIdx = u.BrigadeIndex;
                divIdx = u.DivisionIndex;
                break;
        }

        if (!ValidIdx(divIdx, _sim.Divisions.Count)) return;
        var div = _sim.Divisions[divIdx];
        string nationName = div.Faction == FactionId.Valdoria ? "Republic of Valdoria (VLD)" : "Korsenian Federation (KRS)";

        _inspectorTitle.Text = sel.Kind switch
        {
            SelectionKind.Division => div.Name,
            SelectionKind.Brigade => _sim.Brigades[bdeIdx].Name,
            SelectionKind.Battalion => _sim.Battalions[bnIdx].Name,
            SelectionKind.Company => $"{_sim.Battalions[bnIdx].Name} — {_sim.Companies[coIdx].Name}",
            SelectionKind.Platoon => $"{_sim.Companies[coIdx].Name} — {_sim.Platoons[plIdx].Name}",
            SelectionKind.Unit => $"Unit #{_sim.Units[uIdx].Id} ({FormatEquipment(_sim.Units[uIdx].Faction, _sim.Units[uIdx].Category)})",
            _ => "UNIT"
        };
        _inspectorSubtitle.Text = $"{nationName}  •  {sel.Kind.ToString().ToUpperInvariant()}";

        // Always render from the very top (Nation) all the way down to Platoon/Unit!
        AddHierarchyRow(0, $"[NATION] {nationName}", false, null);
        AddHierarchyRow(1, $"[DIV] {div.Name} ({div.Designation})", sel.Kind == SelectionKind.Division,
            () => SelectAndFocus(new(SelectionKind.Division, divIdx)));

        if (sel.Kind == SelectionKind.Division)
        {
            // Expand subordinate Brigades -> Battalions summary
            foreach (int bi in div.BrigadeIndices)
            {
                var b = _sim.Brigades[bi];
                AddHierarchyRow(2, $"[BDE] {b.Name} ({b.BattalionIndices.Count} Bns)", false,
                    () => SelectAndFocus(new(SelectionKind.Brigade, bi)));
                foreach (int bni in b.BattalionIndices)
                {
                    var bn = _sim.Battalions[bni];
                    AddHierarchyRow(3, $"[BN] {bn.Name} — {bn.LastSpeed.EffectiveKmh:F1} km/h", false,
                        () => SelectAndFocus(new(SelectionKind.Battalion, bni)));
                }
            }
            return;
        }

        var bde = _sim.Brigades[bdeIdx];
        AddHierarchyRow(2, $"[BDE] {bde.Name} ({bde.Designation})", sel.Kind == SelectionKind.Brigade,
            () => SelectAndFocus(new(SelectionKind.Brigade, bdeIdx)));

        if (sel.Kind == SelectionKind.Brigade)
        {
            foreach (int bni in bde.BattalionIndices)
            {
                var bn = _sim.Battalions[bni];
                AddHierarchyRow(3, $"[BN] {bn.Name} — {bn.LastSpeed.EffectiveKmh:F1} km/h", false,
                    () => SelectAndFocus(new(SelectionKind.Battalion, bni)));
                foreach (int ci in bn.CompanyIndices)
                {
                    var co = _sim.Companies[ci];
                    AddHierarchyRow(4, $"[CO] {co.Name} ({co.PlatoonIndices.Count} Plts, {co.UnitCount} units)", false,
                        () => SelectAndFocus(new(SelectionKind.Company, ci)));
                }
            }
            return;
        }

        var bat = _sim.Battalions[bnIdx];
        AddHierarchyRow(3, $"[BN] {bat.Name}", sel.Kind == SelectionKind.Battalion,
            () => SelectAndFocus(new(SelectionKind.Battalion, bnIdx)));

        if (sel.Kind == SelectionKind.Battalion)
        {
            foreach (int ci in bat.CompanyIndices)
            {
                var co = _sim.Companies[ci];
                AddHierarchyRow(4, $"[CO] {co.Name} ({co.UnitCount} units)", false,
                    () => SelectAndFocus(new(SelectionKind.Company, ci)));
                foreach (int pi in co.PlatoonIndices)
                {
                    var pl = _sim.Platoons[pi];
                    AddHierarchyRow(5, $"[PLT] {pl.Name} ({pl.UnitCount}x {pl.Category})", false,
                        () => SelectAndFocus(new(SelectionKind.Platoon, pi)));
                }
            }
            return;
        }

        var comp = _sim.Companies[coIdx];
        AddHierarchyRow(4, $"[CO] {comp.Name} ({comp.UnitCount} units)", sel.Kind == SelectionKind.Company,
            () => SelectAndFocus(new(SelectionKind.Company, coIdx)));

        if (sel.Kind == SelectionKind.Company)
        {
            foreach (int pi in comp.PlatoonIndices)
            {
                var pl = _sim.Platoons[pi];
                AddHierarchyRow(5, $"[PLT] {pl.Name} ({pl.UnitCount}x {pl.Category})", false,
                    () => SelectAndFocus(new(SelectionKind.Platoon, pi)));
            }
            return;
        }

        var plat = _sim.Platoons[plIdx];
        AddHierarchyRow(5, $"[PLT] {plat.Name} ({plat.UnitCount}x {plat.Category})", sel.Kind == SelectionKind.Platoon,
            () => SelectAndFocus(new(SelectionKind.Platoon, plIdx)));

        if (sel.Kind == SelectionKind.Platoon)
        {
            int shown = Math.Min(plat.UnitCount, 8);
            for (int k = 0; k < shown; k++)
            {
                int ui = plat.UnitStartIndex + k;
                var tu = _sim.Units[ui];
                AddHierarchyRow(6, $"[UNIT] #{tu.Id} {FormatEquipment(tu.Faction, tu.Category)}", false,
                    () => SelectAndFocus(new(SelectionKind.Unit, ui)));
            }
            if (plat.UnitCount > shown)
                AddHierarchyRow(6, $"... +{plat.UnitCount - shown} more units in platoon", false, null);
        }
        else if (sel.Kind == SelectionKind.Unit)
        {
            var tu = _sim.Units[uIdx];
            AddHierarchyRow(6, $"[UNIT] #{tu.Id} {FormatEquipment(tu.Faction, tu.Category)}", true, null);
        }
    }

    private void BuildBuildingHierarchyUi(BuildingInstance b)
    {
        var controller = _sim.Territory.SampleOwner(b.Position);
        string ctrlText = controller switch
        {
            FactionId.Valdoria => "Republic of Valdoria (Controlled)",
            FactionId.Korsenia => "Korsenian Federation (Controlled)",
            _ => "Unclaimed / Contested Sector"
        };

        var settlement = _map.Settlements.FirstOrDefault(s => s.Id == b.SettlementId)
            ?? _map.Settlements.OrderBy(s => s.Center.DistanceTo(b.Position)).FirstOrDefault();
        var district = settlement != null
            ? _map.Districts.Where(d => d.SettlementId == settlement.Id).OrderBy(d => d.Center.DistanceTo(b.Position)).FirstOrDefault()
            : null;
        int blkX = (int)Math.Floor(b.Position.X / TheaterGenerator.CityBlockMeters);
        int blkZ = (int)Math.Floor(b.Position.Z / TheaterGenerator.CityBlockMeters);

        string archName = FormatArchetypeName(b);
        _inspectorTitle.Text = archName;
        _inspectorSubtitle.Text = $"Structure #{b.Id & 0xFFFF:X4}  •  {b.WidthMeters:F0}×{b.DepthMeters:F0}×{b.HeightMeters:F0} m";

        AddHierarchyRow(0, $"[SECTOR] {ctrlText}", false, null);
        if (settlement != null && settlement.Center.DistanceTo(b.Position) <= settlement.RadiusMeters * 1.25)
        {
            AddHierarchyRow(1, $"[{settlement.Tier.ToString().ToUpperInvariant()}] {settlement.Name} (Pop {settlement.Population:N0})", false, null);
            if (district != null)
                AddHierarchyRow(2, $"[DISTRICT] {district.Name} ({district.Kind})", false, null);
            AddHierarchyRow(3, $"[BLOCK] Urban Grid ({blkX}, {blkZ})", false, null);
        }
        else
        {
            AddHierarchyRow(1, "[SECTOR] Rural / Military Installation Zone", false, null);
        }
        AddHierarchyRow(4, $"[STRUCTURE] {archName} ({b.DamageState})", true, null);
    }

    private void RefreshDynamicDetailsOnly()
    {
        if (CurrentSelection.Kind == SelectionKind.Building && CurrentSelection.Building != null)
        {
            var b = CurrentSelection.Building;
            var activeList = FormatConversions(b.ActiveConversions);
            var eligibleList = FormatConversions(b.EligibleConversions);
            var ctrl = _sim.Territory.SampleOwner(b.Position);

            _detailsLabel.Text =
                $"[b]Current Controller:[/b] {ctrl}\n" +
                $"[b]Structural State:[/b] {b.DamageState}\n" +
                $"[b]Active Conversions:[/b] [color=#ffcc66]{(activeList.Count == 0 ? "None (Unconverted at game start)" : string.Join(", ", activeList))}[/color]\n" +
                $"[b]Convertible Into ({eligibleList.Count}):[/b]\n" +
                (eligibleList.Count == 0
                    ? "  • None"
                    : string.Join("\n", eligibleList.Select(x => $"  • [color=#88d8ff]{x}[/color] [color=#8899aa][Not Set Up][/color]")));
            return;
        }

        // Unit / Formation live operational & speed breakdown
        int bnIdx = ResolveBattalionIndex(CurrentSelection);
        if (!ValidIdx(bnIdx, _sim.Battalions.Count)) return;
        var bn = _sim.Battalions[bnIdx];
        var spd = bn.LastSpeed;
        var pos = GetSelectedWorldPos() ?? bn.Position;

        _detailsLabel.Text =
            $"[b]AI Order:[/b] [color=#77ee88]{(bn.AiState == AiOrderState.EngagedOnFrontline ? "Engaged on Dynamic Frontline" : "Advancing Toward Enemy")}[/color]\n" +
            $"[b]Terrain Surface:[/b] [color=#ffd277]{MovementModel.FormatSurfaceName(spd.Surface)}[/color]\n" +
            $"[b]Live March Speed:[/b] [color=#77ddff][b]{spd.EffectiveKmh:F1} km/h[/b][/color]\n" +
            $"  Base ({bn.PrimaryCategory}): {spd.BaseKmh:F1} km/h\n" +
            $"  Battalion Size ({bn.TotalUnitCount} units): ×{spd.FormationSizeFactor:F2}\n" +
            $"  Surface Multiplier: ×{spd.TerrainMultiplier:F2}\n" +
            $"[b]World Pos (f64):[/b] X={pos.X:F0}m, Z={pos.Z:F0}m";
    }

    private int ResolveBattalionIndex(TacticalSelection sel) => sel.Kind switch
    {
        SelectionKind.Division => _sim.Brigades[_sim.Divisions[sel.EntityIndex].BrigadeIndices[0]].BattalionIndices[0],
        SelectionKind.Brigade => _sim.Brigades[sel.EntityIndex].BattalionIndices[0],
        SelectionKind.Battalion => sel.EntityIndex,
        SelectionKind.Company => _sim.Companies[sel.EntityIndex].BattalionIndex,
        SelectionKind.Platoon => _sim.Platoons[sel.EntityIndex].BattalionIndex,
        SelectionKind.Unit => _sim.Units[sel.EntityIndex].BattalionIndex,
        _ => -1
    };

    private void SelectAndFocus(TacticalSelection next)
    {
        _audio.PlayUiClick();
        Select(next);
        var pos = GetSelectedWorldPos();
        if (pos.HasValue) _onFocusWorld(pos.Value);
    }

    private void AddHierarchyRow(int indent, string text, bool isSelected, Action? onClick)
    {
        string prefix = indent == 0 ? "" : new string(' ', (indent - 1) * 2) + "└─ ";
        if (onClick == null)
        {
            var lbl = new Label { Text = prefix + text };
            lbl.AddThemeFontSizeOverride("font_size", 11);
            lbl.AddThemeColorOverride("font_color", isSelected ? new Color(1.0f, 0.90f, 0.42f) : new Color(0.84f, 0.89f, 0.94f));
            _hierarchyBox.AddChild(lbl);
            return;
        }

        var btn = new Button
        {
            Text = prefix + text + (isSelected ? "  ◄" : ""),
            Alignment = HorizontalAlignment.Left,
            Flat = !isSelected
        };
        btn.AddThemeFontSizeOverride("font_size", 11);
        btn.AddThemeColorOverride("font_color", isSelected ? new Color(1.0f, 0.92f, 0.45f) : new Color(0.76f, 0.88f, 0.98f));
        btn.Pressed += onClick;
        _hierarchyBox.AddChild(btn);
    }

    private static List<string> FormatConversions(BuildingConversionTrait flags)
    {
        var list = new List<string>();
        if (flags.HasFlag(BuildingConversionTrait.SniperOverlook)) list.Add("Sniper Overlook");
        if (flags.HasFlag(BuildingConversionTrait.AmmoLogisticsDepot)) list.Add("Ammo & Logistics Depot");
        if (flags.HasFlag(BuildingConversionTrait.ForwardCommandPost)) list.Add("Forward Command Post (FOB)");
        if (flags.HasFlag(BuildingConversionTrait.ReinforceableShelter)) list.Add("Reinforceable Shelter");
        if (flags.HasFlag(BuildingConversionTrait.CommsAndEwRelay)) list.Add("Comms & EW Relay");
        if (flags.HasFlag(BuildingConversionTrait.VehicleConcealmentBay)) list.Add("Vehicle Concealment Bay (Recon Cover)");
        if (flags.HasFlag(BuildingConversionTrait.FieldMedicalCamp)) list.Add("Field Medical Camp");
        return list;
    }

    private static string FormatEquipment(FactionId faction, UnitCategory cat) => (faction, cat) switch
    {
        (FactionId.Valdoria, UnitCategory.Tank) => "Leopard 2A7-class MBT",
        (FactionId.Valdoria, UnitCategory.Ifv) => "CV9035-class IFV",
        (FactionId.Valdoria, UnitCategory.Artillery) => "PzH 2000-class SPG",
        (FactionId.Valdoria, UnitCategory.InfantrySquad) => "Mechanized Rifle Squad",
        (FactionId.Korsenia, UnitCategory.Tank) => "T-90M-class MBT",
        (FactionId.Korsenia, UnitCategory.Ifv) => "BMP-3M-class IFV",
        (FactionId.Korsenia, UnitCategory.Artillery) => "2S19M2-class SPG",
        (FactionId.Korsenia, UnitCategory.InfantrySquad) => "Motor Rifle Squad",
        _ => cat.ToString()
    };

    private static string FormatArchetypeName(BuildingInstance b)
    {
        if (b.Kind == BuildingKind.Hangar) return "Military Aircraft Hangar";
        if (b.Kind == BuildingKind.MilitaryBunker) return "Fortified Military Bunker";
        return b.Archetype switch
        {
            BuildingArchetype.CornerMansardL => "Corner Mansard Block",
            BuildingArchetype.GothicChurch => "Historic Gothic Church",
            BuildingArchetype.ModernGlassOffice => "Modern Glass Office Tower",
            BuildingArchetype.SolarModernApartment => "Contemporary Solar Apartment",
            BuildingArchetype.BrickRowhousePair => "Historic Brick Rowhouses",
            BuildingArchetype.PrecastPanelBlock => "Precast Concrete Panel Block",
            BuildingArchetype.CivicTownHall => "Civic Town Hall",
            BuildingArchetype.RetailSupermarket => "Commercial Supermarket",
            BuildingArchetype.CornerLimestoneBlock => "Corner Limestone Apartment",
            _ => b.Archetype.ToString()
        };
    }

    private static Button MakeSmallBtn(string text, Action onClick)
    {
        var btn = new Button { Text = text, CustomMinimumSize = new Vector2(36, 26) };
        btn.AddThemeFontSizeOverride("font_size", 11);
        btn.Pressed += onClick;
        return btn;
    }

    private static void HighlightButton(Button btn, bool active)
    {
        btn.AddThemeColorOverride("font_color", active ? new Color(1.0f, 0.90f, 0.35f) : new Color(0.80f, 0.86f, 0.92f));
    }

    private static StyleBoxFlat MakeCardStyle(Color bg, Color border, int padX, int padY) => new()
    {
        BgColor = bg,
        BorderColor = border,
        BorderWidthTop = 1,
        BorderWidthBottom = 1,
        BorderWidthLeft = 1,
        BorderWidthRight = 1,
        CornerRadiusTopLeft = 4,
        CornerRadiusTopRight = 4,
        CornerRadiusBottomLeft = 4,
        CornerRadiusBottomRight = 4,
        ContentMarginLeft = padX,
        ContentMarginRight = padX,
        ContentMarginTop = padY,
        ContentMarginBottom = padY
    };

    private static bool ValidIdx(int idx, int count) => idx >= 0 && idx < count;
}
