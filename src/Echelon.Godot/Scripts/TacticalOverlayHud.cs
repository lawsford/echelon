using System;
using Echelon.Core.Map;
using Echelon.Core.Oob;
using Echelon.Core.World;
using Echelon.Core.Zoom;
using Godot;

namespace Echelon.GodotClient;

/// <summary>
/// 2D crisp vector overlay rendering:
/// - NATO APP-6 / MIL-STD-2525D markers for Divisions (A), Brigades (B), Battalions & Installations (C)
/// - Country, Major City (A), Town/Village (B), and City District (C) labels
/// - Level E tactical building feature tags (SNP / AMMO / FOB)
/// - Top-left telemetry & zoom tier HUD
/// </summary>
public sealed partial class TacticalOverlayHud : Control
{
    private readonly TheaterMap _map;
    private readonly TheaterSimulation _sim;
    private readonly ZoomController _zoom;
    private readonly ChunkStreamer _streamer;
    private readonly MicroChunkRenderer _chunks;
    private readonly OobAndCombatRenderer _combat;
    private readonly Camera3D _camera;

    private Font _font = null!;

    public TacticalOverlayHud(
        TheaterMap map,
        TheaterSimulation sim,
        ZoomController zoom,
        ChunkStreamer streamer,
        MicroChunkRenderer chunks,
        OobAndCombatRenderer combat,
        Camera3D camera)
    {
        _map = map;
        _sim = sim;
        _zoom = zoom;
        _streamer = streamer;
        _chunks = chunks;
        _combat = combat;
        _camera = camera;
        Name = "TacticalOverlayHud";
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public override void _Ready()
    {
        SetAnchorsPreset(LayoutPreset.FullRect);
        _font = ThemeDB.FallbackFont;
    }

    public override void _Draw()
    {
        var vpSize = GetViewportRect().Size;
        var level = _zoom.ActiveLevel;

        // 1. Country names at Level A & B
        if (level <= ZoomLevel.B)
        {
            foreach (var c in _map.Countries)
            {
                if (!TryProject(c.LabelCenter, 8f, vpSize, out var sp)) continue;
                var col = c.Faction == FactionId.Valdoria
                    ? new Color(0.68f, 0.88f, 1.0f, level == ZoomLevel.A ? 0.95f : 0.45f)
                    : new Color(1.0f, 0.72f, 0.68f, level == ZoomLevel.A ? 0.95f : 0.45f);
                DrawCenteredLabel(sp, c.Name.ToUpperInvariant(), 20, col, true);
            }
        }

        // 2. Settlements (Major Cities at A+, Towns & Villages at B+)
        foreach (var s in _map.Settlements)
        {
            if (s.Tier != SettlementTier.MajorCity && level < ZoomLevel.B) continue;
            if (level >= ZoomLevel.E) continue; // Keep Level E tactical viewport uncluttered
            if (!TryProject(s.Center, 6f, vpSize, out var sp)) continue;

            float dotR = s.Tier == SettlementTier.MajorCity ? 5.5f : (s.Tier == SettlementTier.Town ? 4.0f : 3.0f);
            DrawCircle(sp, dotR + 1.5f, new Color(0.05f, 0.06f, 0.08f, 0.85f));
            DrawCircle(sp, dotR, s.Tier == SettlementTier.MajorCity ? Colors.White : new Color(0.88f, 0.90f, 0.85f));
            // Place Town labels slightly below the dot at Level B so NATO Brigade markers sit cleanly above
            float labelOffsetY = (level == ZoomLevel.B && s.Tier == SettlementTier.Town && s.Owner == FactionId.Korsenia) ? 18f : -11f;
            DrawCenteredLabel(sp + new Vector2(0, labelOffsetY), s.Name, s.Tier == SettlementTier.MajorCity ? 14 : 12, Colors.White, true);
        }

        // 3. City Districts (Visible at Level C & D)
        if (level == ZoomLevel.C || level == ZoomLevel.D)
        {
            foreach (var d in _map.Districts)
            {
                if (!TryProject(d.Center, 4f, vpSize, out var sp)) continue;
                DrawCenteredLabel(sp, $"[{d.Kind.ToString().ToUpperInvariant()}] {d.Name}", 11, new Color(0.95f, 0.92f, 0.70f, 0.9f), true);
            }
        }

        // 4. Military Installations (Command Centers at A+, Airfields/Supply Camps/Depots at C+)
        foreach (var inst in _map.Installations)
        {
            bool visible = inst.Kind == InstallationKind.CommandCenter ? level <= ZoomLevel.C : (level == ZoomLevel.C || level == ZoomLevel.D);
            if (!visible) continue;
            if (!TryProject(inst.Position, 6f, vpSize, out var sp)) continue;

            DrawInstallationMarker(sp, inst);
        }

        // 5. Hierarchical NATO APP-6 Military Markers:
        //    Level A -> Divisions (XX)
        //    Level B -> Brigades (X)
        //    Level C -> Battalions (II)
        if (level == ZoomLevel.A)
        {
            foreach (var div in _sim.Divisions)
            {
                if (TryProject(div.Position, 10f, vpSize, out var sp))
                    DrawNatoSymbol(sp, div.Faction, div.Branch, "XX", div.Designation, 1.0f);
            }
        }
        else if (level == ZoomLevel.B)
        {
            foreach (var bde in _sim.Brigades)
            {
                if (TryProject(bde.Position, 8f, vpSize, out var sp))
                    DrawNatoSymbol(sp, bde.Faction, bde.Branch, "X", bde.Designation, 0.92f);
            }
        }
        else if (level == ZoomLevel.C)
        {
            foreach (var bn in _sim.Battalions)
            {
                if (TryProject(bn.Position, 6f, vpSize, out var sp))
                    DrawNatoSymbol(sp, bn.Faction, bn.Branch, "II", bn.Name, 0.80f);
            }
        }

        // 6. Level E Building Tactical Feature Legend & Callouts (Sniper Nest / Ammo Depot / FOB)
        if (level == ZoomLevel.E)
        {
            int labelBudget = 0;
            foreach (var chunk in _streamer.LoadedChunks.Values)
            {
                foreach (var b in chunk.Buildings)
                {
                    if (b.TacticalTraits == BuildingTacticalTrait.None) continue;
                    if (labelBudget >= 28) break;
                    if (!TryProject(b.Position, b.HeightMeters + 5.0f, vpSize, out var sp)) continue;
                    if (sp.X < 280 && sp.Y < 210) continue; // Don't overlap top-left HUD

                    string tag = BuildTraitTag(b.TacticalTraits);
                    DrawCenteredLabel(sp, tag, 10, new Color(0.95f, 0.98f, 1.0f, 0.95f), true);
                    labelBudget++;
                }
            }
        }

        // 7. Top-Left Tactical Telemetry Panel
        DrawTelemetryHud(vpSize);
    }

    private void DrawNatoSymbol(Vector2 pos, FactionId faction, UnitBranch branch, string echelonPips, string caption, float scale)
    {
        float w = 38f * scale;
        float h = 25f * scale;
        var rect = new Rect2(pos.X - w * 0.5f, pos.Y - h * 0.5f, w, h);

        var fill = faction == FactionId.Valdoria
            ? new Color(0.12f, 0.38f, 0.78f, 0.90f)
            : new Color(0.78f, 0.16f, 0.16f, 0.90f);
        var border = faction == FactionId.Valdoria
            ? new Color(0.75f, 0.90f, 1.0f, 0.98f)
            : new Color(1.0f, 0.80f, 0.78f, 0.98f);

        // Box frame
        DrawRect(rect, fill, true);
        DrawRect(rect, border, false, 2.0f);

        // Echelon indicator above box (XX = Division, X = Brigade, II = Battalion)
        DrawCenteredLabel(new Vector2(pos.X, rect.Position.Y - 4f), echelonPips, (int)(11 * scale), Colors.White, true);

        // Standard NATO Branch Glyph inside frame
        var tl = rect.Position + new Vector2(4, 4);
        var br = rect.End - new Vector2(4, 4);
        var tr = new Vector2(br.X, tl.Y);
        var bl = new Vector2(tl.X, br.Y);

        if (branch == UnitBranch.MechanizedInfantry || branch == UnitBranch.Recon)
        {
            DrawLine(tl, br, border, 1.6f);
            DrawLine(tr, bl, border, 1.6f);
        }
        if (branch == UnitBranch.Armor || branch == UnitBranch.MechanizedInfantry)
        {
            // Armor track oval
            var ovalW = w * 0.56f;
            var ovalH = h * 0.48f;
            DrawArc(pos, ovalH * 0.5f, MathF.PI * 0.5f, MathF.PI * 1.5f, 10, border, 1.8f);
            DrawArc(pos + new Vector2(ovalW * 0.35f, 0), ovalH * 0.5f, -MathF.PI * 0.5f, MathF.PI * 0.5f, 10, border, 1.8f);
            DrawLine(pos + new Vector2(0, -ovalH * 0.5f), pos + new Vector2(ovalW * 0.35f, -ovalH * 0.5f), border, 1.8f);
            DrawLine(pos + new Vector2(0, ovalH * 0.5f), pos + new Vector2(ovalW * 0.35f, ovalH * 0.5f), border, 1.8f);
        }
        if (branch == UnitBranch.Artillery)
        {
            DrawCircle(pos, 4.2f * scale, border);
        }

        // Caption below symbol
        DrawCenteredLabel(new Vector2(pos.X, rect.End.Y + 13f), caption, (int)(11 * scale), Colors.White, true);
    }

    private void DrawInstallationMarker(Vector2 pos, MilitaryInstallation inst)
    {
        var col = inst.Owner == FactionId.Valdoria
            ? new Color(0.25f, 0.72f, 1.0f)
            : new Color(1.0f, 0.42f, 0.36f);

        string glyph = inst.Kind switch
        {
            InstallationKind.CommandCenter => "HQ",
            InstallationKind.Airfield => "AFB",
            InstallationKind.SupplyCamp => "SUP",
            _ => "DEP"
        };

        var rect = new Rect2(pos.X - 18, pos.Y - 10, 36, 20);
        DrawRect(rect, new Color(0.08f, 0.10f, 0.13f, 0.88f), true);
        DrawRect(rect, col, false, 1.8f);
        DrawCenteredLabel(pos + new Vector2(0, 4), glyph, 11, col, false);
        DrawCenteredLabel(pos + new Vector2(0, 22), inst.Name, 11, new Color(0.92f, 0.94f, 0.96f), true);
    }

    private void DrawTelemetryHud(Vector2 vpSize)
    {
        var panel = new Rect2(14, 14, 385, 178);
        DrawRect(panel, new Color(0.05f, 0.07f, 0.10f, 0.86f), true);
        DrawRect(panel, new Color(0.32f, 0.55f, 0.78f, 0.85f), false, 1.5f);

        var level = _zoom.ActiveLevel;
        string animMode = _sim.FreezeLevelEAnimations && level >= ZoomLevel.D
            ? "FROZEN (Buildings Visual Pass)"
            : (level < ZoomLevel.D ? "NONE (Strategic Atlas)"
                : (level == ZoomLevel.D ? "LIMITED (Columns & Clusters)" : "FULL COMBAT (Units, Projectiles, Destruction)"));

        string tierDesc = level switch
        {
            ZoomLevel.A => "LEVEL A — REGIONAL ATLAS (Divisions, Cities, HQ)",
            ZoomLevel.B => "LEVEL B — SUB-REGIONAL (Towns, Villages, Brigades)",
            ZoomLevel.C => "LEVEL C — OPERATIONAL (Districts, Airfields, Supply)",
            ZoomLevel.D => "LEVEL D — SECTOR CORRIDOR (Roads, Buildings, Columns)",
            _ => "LEVEL E — TACTICAL (Tanks, Arty, Infantry, Trenches)"
        };

        float y = 36f;
        DrawString(_font, new Vector2(26, y), "ECHELON // PRE-ALPHA POC SKELETON", HorizontalAlignment.Left, -1, 14, new Color(0.45f, 0.82f, 1.0f));
        y += 22f;
        DrawString(_font, new Vector2(26, y), tierDesc, HorizontalAlignment.Left, -1, 12, Colors.White);
        y += 19f;
        DrawString(_font, new Vector2(26, y), $"Scale: {_zoom.ViewWidthMeters:N0} m wide | Pitch: {_zoom.GetCameraPitchDegrees():F1} deg (No Rot)", HorizontalAlignment.Left, -1, 11, new Color(0.82f, 0.88f, 0.92f));
        y += 18f;
        DrawString(_font, new Vector2(26, y), $"World (f64): X={_zoom.FocusWorld.X:F1}m  Z={_zoom.FocusWorld.Z:F1}m", HorizontalAlignment.Left, -1, 11, new Color(0.82f, 0.88f, 0.92f));
        y += 18f;
        DrawString(_font, new Vector2(26, y), $"Animations: {animMode}", HorizontalAlignment.Left, -1, 11, level >= ZoomLevel.D ? new Color(0.45f, 1.0f, 0.55f) : new Color(0.95f, 0.82f, 0.45f));
        y += 18f;
        DrawString(_font, new Vector2(26, y), $"Chunks: {_streamer.LoadedCount} | Bldgs: {_chunks.RenderedBuildings} | Trenches: {_chunks.RenderedTrenches}", HorizontalAlignment.Left, -1, 11, new Color(0.82f, 0.88f, 0.92f));
        y += 18f;
        DrawString(_font, new Vector2(26, y), $"OOB Total: {_sim.TotalUnitCount:N0} units | Active Proj: {_sim.ActiveProjectiles.Count} | Wrecks: {_combat.DestroyedUnitsInView}", HorizontalAlignment.Left, -1, 11, new Color(0.82f, 0.88f, 0.92f));
        y += 20f;
        DrawString(_font, new Vector2(26, y), "[Scroll] Zoom  [WASD/RMB] Pan  [1-5] A-E  [Space] Pause  [Esc] Menu", HorizontalAlignment.Left, -1, 10, new Color(0.65f, 0.72f, 0.80f));

        // Bottom-left Level E Tactical Feature Legend
        if (level == ZoomLevel.E)
        {
            var leg = new Rect2(14, vpSize.Y - 46, 440, 32);
            DrawRect(leg, new Color(0.05f, 0.07f, 0.10f, 0.86f), true);
            DrawRect(leg, new Color(0.4f, 0.5f, 0.6f, 0.7f), false, 1.0f);
            DrawCircle(new Vector2(30, vpSize.Y - 30), 5f, new Color(0.15f, 0.90f, 1.0f));
            DrawString(_font, new Vector2(40, vpSize.Y - 26), "SNP: Sniper Nest", HorizontalAlignment.Left, -1, 11, Colors.White);
            DrawCircle(new Vector2(165, vpSize.Y - 30), 5f, new Color(1.0f, 0.72f, 0.12f));
            DrawString(_font, new Vector2(175, vpSize.Y - 26), "AMMO: Ammo Depot", HorizontalAlignment.Left, -1, 11, Colors.White);
            DrawCircle(new Vector2(315, vpSize.Y - 30), 5f, new Color(0.20f, 0.95f, 0.42f));
            DrawString(_font, new Vector2(325, vpSize.Y - 26), "FOB: Forward Base", HorizontalAlignment.Left, -1, 11, Colors.White);
        }
    }

    private bool TryProject(WorldPos2D worldPos, float extraY, Vector2 vpSize, out Vector2 screenPos)
    {
        float y = TerrainAtlasRenderer.SampleVisualY(_map, worldPos) + extraY;
        var local = FloatingOrigin.ToLocal(worldPos, _zoom.FocusWorld, y);
        var pt3 = new Vector3(local.X, local.Y, local.Z);
        if (_camera.IsPositionBehind(pt3))
        {
            screenPos = Vector2.Zero;
            return false;
        }
        screenPos = _camera.UnprojectPosition(pt3);
        return screenPos.X >= -60 && screenPos.X <= vpSize.X + 60 && screenPos.Y >= -40 && screenPos.Y <= vpSize.Y + 40;
    }

    private void DrawCenteredLabel(Vector2 center, string text, int fontSize, Color color, bool withBackdrop)
    {
        var size = _font.GetStringSize(text, HorizontalAlignment.Left, -1, fontSize);
        var pos = new Vector2(center.X - size.X * 0.5f, center.Y);
        if (withBackdrop)
        {
            var bg = new Rect2(pos.X - 4, pos.Y - size.Y + 2, size.X + 8, size.Y + 3);
            DrawRect(bg, new Color(0.04f, 0.05f, 0.07f, 0.72f), true);
        }
        DrawString(_font, pos, text, HorizontalAlignment.Left, -1, fontSize, color);
    }

    private static string BuildTraitTag(BuildingTacticalTrait t)
    {
        string s = "";
        if (t.HasFlag(BuildingTacticalTrait.SniperNest)) s += "SNP ";
        if (t.HasFlag(BuildingTacticalTrait.AmmoDepot)) s += "AMMO ";
        if (t.HasFlag(BuildingTacticalTrait.ForwardBase)) s += "FOB ";
        return s.Trim();
    }
}
