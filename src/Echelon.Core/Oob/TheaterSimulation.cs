using Echelon.Core.Map;
using Echelon.Core.World;
using Echelon.Core.Zoom;

namespace Echelon.Core.Oob;

/// <summary>
/// Decoupled pure-C# Order of Battle & multi-scale simulation loop.
/// Scales cleanly across thousands of individual units while materializing animations only at Levels D & E.
/// </summary>
public sealed class TheaterSimulation
{
    private readonly TheaterMap _map;
    private readonly List<DivisionNode> _divisions = new();
    private readonly List<BrigadeNode> _brigades = new();
    private readonly List<BattalionNode> _battalions = new();
    private readonly List<ColumnCluster> _columns = new();
    private TacticalUnit[] _units = Array.Empty<TacticalUnit>();
    private readonly List<ProjectileVisual> _projectiles = new();
    private readonly List<ExplosionVisual> _explosions = new();

    private DeterministicRng _rng;
    public double SimTimeSeconds { get; private set; }
    /// <summary>When true, freezes Level D/E unit movement, firing, projectiles, and explosions.</summary>
    public bool FreezeLevelEAnimations { get; set; }

    public IReadOnlyList<DivisionNode> Divisions => _divisions;
    public IReadOnlyList<BrigadeNode> Brigades => _brigades;
    public IReadOnlyList<BattalionNode> Battalions => _battalions;
    public IReadOnlyList<ColumnCluster> Columns => _columns;
    public ReadOnlySpan<TacticalUnit> Units => _units;
    public int TotalUnitCount => _units.Length;
    public IReadOnlyList<ProjectileVisual> ActiveProjectiles => _projectiles;
    public IReadOnlyList<ExplosionVisual> ActiveExplosions => _explosions;

    public TheaterSimulation(TheaterMap map, ulong seed = 0xEC4E104UL)
    {
        _map = map;
        _rng = new DeterministicRng(seed);
        BuildOrderOfBattle();
    }

    private void BuildOrderOfBattle()
    {
        var unitList = new List<TacticalUnit>(5_000);
        var fp = _map.PrimaryFlashpoint;

        // 4 Divisions (2 Valdoria, 2 Korsenia) -> 12 Brigades -> 36 Battalions -> 72 Columns -> ~4,320 Individual Units
        BuildFactionForce(FactionId.Valdoria, -1.0, fp, unitList);
        BuildFactionForce(FactionId.Korsenia, +1.0, fp, unitList);

        _units = unitList.ToArray();
    }

    private void BuildFactionForce(FactionId faction, double sideSign, WorldPos2D fp, List<TacticalUnit> unitList)
    {
        string prefix = faction == FactionId.Valdoria ? "VLD" : "KRS";
        double facing = faction == FactionId.Valdoria ? 0.0 : Math.PI; // Facing east (0) or west (PI)

        var divSpecs = new (string Desig, string Name, UnitBranch Branch, WorldPos2D Center)[]
        {
            faction == FactionId.Valdoria
                ? ("1 AD", "1st Armored Division", UnitBranch.Armor, new(fp.X - 4_200, fp.Z - 2_800))
                : ("4 GTD", "4th Guards Tank Division", UnitBranch.Armor, new(fp.X + 4_200, fp.Z - 2_600)),
            faction == FactionId.Valdoria
                ? ("2 MD", "2nd Mechanized Division", UnitBranch.MechanizedInfantry, new(fp.X - 4_600, fp.Z + 3_200))
                : ("7 MRD", "7th Motor Rifle Division", UnitBranch.MechanizedInfantry, new(fp.X + 4_600, fp.Z + 3_100))
        };

        for (int d = 0; d < divSpecs.Length; d++)
        {
            var spec = divSpecs[d];
            string divId = $"{prefix}_DIV_{d + 1}";
            var bdeIds = new List<string>();

            // 3 Brigades per Division: Frontline Vanguard, Flank Maneuver, Artillery/Support
            var bdeOffsets = new (string Label, UnitBranch Branch, double Dx, double Dz)[]
            {
                // First brigade of Div 1 deploys right at the Primary Flashpoint so Level D/E showcases live action!
                d == 0
                    ? ("1st Vanguard Bde", UnitBranch.Armor, sideSign * 260.0 - (spec.Center.X - fp.X), -40.0 - (spec.Center.Z - fp.Z))
                    : ("1st Assault Bde", UnitBranch.MechanizedInfantry, sideSign * 1_650.0, -1_200.0),
                ("2nd Maneuver Bde", UnitBranch.MechanizedInfantry, sideSign * 2_200.0, d == 0 ? -1_600.0 : 1_400.0),
                ("3rd Fires Bde", UnitBranch.Artillery, sideSign * 3_400.0, d == 0 ? 900.0 : -700.0)
            };

            for (int b = 0; b < bdeOffsets.Length; b++)
            {
                var bo = bdeOffsets[b];
                string bdeId = $"{divId}_BDE_{b + 1}";
                bdeIds.Add(bdeId);

                var bdePos = new WorldPos2D(
                    Math.Clamp(spec.Center.X + bo.Dx, 2_800.0, TheaterMap.TheaterWidthMeters - 2_800.0),
                    Math.Clamp(spec.Center.Z + bo.Dz, 2_400.0, TheaterMap.TheaterDepthMeters - 2_400.0));

                var bnIds = new List<string>();
                for (int bn = 0; bn < 3; bn++)
                {
                    string bnId = $"{bdeId}_BN_{bn + 1}";
                    bnIds.Add(bnId);

                    bool isFlashpointVanguard = (d == 0 && b == 0);
                    double bnSpreadZ = isFlashpointVanguard ? (bn - 1) * 190.0 : (bn - 1) * 650.0;
                    double bnOffsetX = isFlashpointVanguard ? sideSign * (bn == 2 ? 220.0 : 0.0) : sideSign * (bn * 280.0);

                    var bnPos = new WorldPos2D(bdePos.X + bnOffsetX, bdePos.Z + bnSpreadZ);
                    var bnBranch = bn == 2 && b == 0 ? UnitBranch.Artillery : bo.Branch;

                    _battalions.Add(new BattalionNode(bnId, $"{prefix} {bn + 1}st {bnBranch} Bn", bdeId, faction, bnBranch, bnPos));

                    // 2 Level-D Columns/Clusters per Battalion (Tank Column + Infantry/Support Cluster)
                    for (int c = 0; c < 2; c++)
                    {
                        var cat = ResolveCategory(bnBranch, c);
                        int unitStart = unitList.Count;
                        int unitsInCluster = cat == UnitCategory.InfantrySquad ? 70 : (cat == UnitCategory.Artillery ? 36 : 54);

                        double colOffsetX = isFlashpointVanguard
                            ? (c == 0 ? 0.0 : sideSign * 75.0)
                            : sideSign * (c * 140.0);
                        double colOffsetZ = isFlashpointVanguard
                            ? (c == 0 ? -25.0 : 35.0)
                            : (c == 0 ? -90.0 : 90.0);

                        var colHome = new WorldPos2D(bnPos.X + colOffsetX, bnPos.Z + colOffsetZ);

                        // Spawn individual Level E units tightly arrayed in realistic tactical formations
                        int cols = cat == UnitCategory.Tank ? 6 : 7;
                        double spacingX = isFlashpointVanguard ? 16.0 : 22.0;
                        double spacingZ = isFlashpointVanguard ? 15.0 : 20.0;

                        for (int u = 0; u < unitsInCluster; u++)
                        {
                            int row = u / cols;
                            int col = u % cols;
                            double ux = colHome.X + sideSign * (row * spacingX) + _rng.NextRange(-3.0, 3.0);
                            double uz = colHome.Z + (col - cols * 0.5) * spacingZ + _rng.NextRange(-3.0, 3.0);

                            // Keep flashpoint frontline units on their bank of the Vorn River
                            double riverX = _map.GetRiverCenterX(uz);
                            const double dryOffset = TheaterMap.RiverHalfWidthMeters + 30.0;
                            if (faction == FactionId.Valdoria && ux > riverX - dryOffset) ux = riverX - dryOffset - row * 12.0;
                            if (faction == FactionId.Korsenia && ux < riverX + dryOffset) ux = riverX + dryOffset + row * 12.0;

                            var uPos = new WorldPos2D(ux, uz);
                            unitList.Add(new TacticalUnit
                            {
                                Id = unitList.Count + 1,
                                Faction = faction,
                                Category = cat,
                                HomePos = uPos,
                                Position = uPos,
                                HeadingRadians = (float)facing,
                                TurretYawRadians = (float)facing,
                                FireCooldownSeconds = (float)_rng.NextRange(0.2, 4.5),
                                RespawnTimerSeconds = 0f,
                                IsDestroyed = false,
                                Health = 100f
                            });
                        }

                        _columns.Add(new ColumnCluster(
                            $"{bnId}_COL_{c + 1}", bnId, faction, cat, colHome, facing, unitStart, unitsInCluster));
                    }
                }

                _brigades.Add(new BrigadeNode(bdeId, $"{prefix} {bo.Label}", $"{b + 1} BDE", divId, faction, bo.Branch, bdePos, bnIds));
            }

            _divisions.Add(new DivisionNode(divId, spec.Name, spec.Desig, faction, spec.Branch, spec.Center, bdeIds));
        }
    }

    private static UnitCategory ResolveCategory(UnitBranch branch, int clusterIdx) => branch switch
    {
        UnitBranch.Armor => clusterIdx == 0 ? UnitCategory.Tank : UnitCategory.Ifv,
        UnitBranch.Artillery => clusterIdx == 0 ? UnitCategory.Artillery : UnitCategory.InfantrySquad,
        _ => clusterIdx == 0 ? UnitCategory.InfantrySquad : UnitCategory.Ifv
    };

    /// <summary>
    /// Advances simulation according to active zoom tier:
    /// - Levels A-C: zero unit animation (static strategic markers)
    /// - Level D: limited column/cluster movement along corridors
    /// - Level E: full individual unit movement, turret tracking, firing, projectiles, explosions & destruction
    /// </summary>
    public void Tick(double dtSeconds, ZoomLevel activeZoom, WorldBounds visibleBounds)
    {
        double dt = Math.Clamp(dtSeconds, 0.0, 0.1);
        SimTimeSeconds += dt;

        // Levels A, B, C have NO animations per vision spec (or animations explicitly frozen for visual pass)
        if (activeZoom < ZoomLevel.D || FreezeLevelEAnimations)
        {
            _projectiles.Clear();
            _explosions.Clear();
            return;
        }

        // Level D (and E): Gentle column/cluster advance oscillation
        for (int i = 0; i < _columns.Count; i++)
        {
            var col = _columns[i];
            col.PatrolPhase += dt * 0.35;
            double dir = col.Faction == FactionId.Valdoria ? 1.0 : -1.0;
            double surge = Math.Sin(col.PatrolPhase + i * 0.7) * 28.0;
            col.CurrentPos = col.HomePos.Offset(dir * surge, Math.Cos(col.PatrolPhase * 0.6 + i) * 6.0);
        }

        if (activeZoom < ZoomLevel.E)
        {
            _projectiles.Clear();
            _explosions.Clear();
            return;
        }

        // Level E: Full combat animations inside visible battlefield bounds (+300m margin)
        var combatBounds = visibleBounds.Expand(320.0);
        var visibleValdoria = new List<int>(128);
        var visibleKorsenia = new List<int>(128);

        for (int i = 0; i < _units.Length; i++)
        {
            ref var u = ref _units[i];
            if (!combatBounds.Contains(u.HomePos)) continue;

            if (u.IsDestroyed)
            {
                u.RespawnTimerSeconds -= (float)dt;
                if (u.RespawnTimerSeconds <= 0f)
                {
                    // Auto-reinforce in POC skeleton so Level E skirmish stays lively during inspection
                    u.IsDestroyed = false;
                    u.Health = 100f;
                    u.Position = u.HomePos;
                    u.FireCooldownSeconds = (float)_rng.NextRange(1.0, 3.5);
                }
                continue;
            }

            // Subtle tactical maneuver around home position
            double dir = u.Faction == FactionId.Valdoria ? 1.0 : -1.0;
            double swayX = Math.Sin(SimTimeSeconds * 0.45 + u.Id * 0.37) * 5.0;
            double swayZ = Math.Cos(SimTimeSeconds * 0.35 + u.Id * 0.53) * 3.0;
            u.Position = u.HomePos.Offset(dir * swayX, swayZ);

            if (u.Faction == FactionId.Valdoria) visibleValdoria.Add(i);
            else visibleKorsenia.Add(i);
        }

        // Turret tracking & weapon firing across the Line of Contact
        UpdateFactionFiring(visibleValdoria, visibleKorsenia, dt);
        UpdateFactionFiring(visibleKorsenia, visibleValdoria, dt);

        // Advance active projectiles & trigger impacts/destruction
        for (int i = _projectiles.Count - 1; i >= 0; i--)
        {
            var p = _projectiles[i];
            p.ElapsedSeconds += (float)dt;
            if (p.ElapsedSeconds >= p.DurationSeconds)
            {
                _explosions.Add(new ExplosionVisual
                {
                    Position = p.End,
                    ElevationY = p.EndY,
                    RadiusMeters = p.IsArtillery ? 14.0f : 6.5f,
                    ElapsedSeconds = 0f,
                    DurationSeconds = p.IsArtillery ? 1.15f : 0.65f
                });

                if (p.TargetUnitIndex >= 0 && p.TargetUnitIndex < _units.Length)
                {
                    ref var target = ref _units[p.TargetUnitIndex];
                    if (!target.IsDestroyed)
                    {
                        target.Health -= p.IsArtillery ? 55f : 38f;
                        if (target.Health <= 0f)
                        {
                            target.IsDestroyed = true;
                            target.RespawnTimerSeconds = (float)_rng.NextRange(10.0, 18.0);
                        }
                    }
                }
                _projectiles.RemoveAt(i);
            }
            else
            {
                _projectiles[i] = p;
            }
        }

        // Advance active explosions
        for (int i = _explosions.Count - 1; i >= 0; i--)
        {
            var ex = _explosions[i];
            ex.ElapsedSeconds += (float)dt;
            if (ex.ElapsedSeconds >= ex.DurationSeconds)
                _explosions.RemoveAt(i);
            else
                _explosions[i] = ex;
        }
    }

    private void UpdateFactionFiring(List<int> shooters, List<int> targets, double dt)
    {
        if (shooters.Count == 0 || targets.Count == 0) return;

        for (int s = 0; s < shooters.Count; s++)
        {
            int shooterIdx = shooters[s];
            ref var u = ref _units[shooterIdx];

            // Pick a deterministic-ish enemy target from visible enemies
            int targetIdx = targets[(shooterIdx * 17 + (int)(SimTimeSeconds * 0.5)) % targets.Count];
            var targetPos = _units[targetIdx].Position;

            double dx = targetPos.X - u.Position.X;
            double dz = targetPos.Z - u.Position.Z;
            double dist = Math.Sqrt(dx * dx + dz * dz);

            // Smoothly aim turret toward target
            u.TurretYawRadians = (float)Math.Atan2(dz, dx);

            u.FireCooldownSeconds -= (float)dt;
            double maxRange = u.Category == UnitCategory.Artillery ? 1_200.0 : 650.0;
            if (u.FireCooldownSeconds <= 0f && dist < maxRange && _projectiles.Count < 90)
            {
                bool isArty = u.Category == UnitCategory.Artillery;
                float startY = (float)_map.SampleElevationMeters(u.Position) + 2.2f;
                float endY = (float)_map.SampleElevationMeters(targetPos) + 1.0f;
                var impactPos = targetPos.Offset(_rng.NextRange(-6.0, 6.0), _rng.NextRange(-6.0, 6.0));

                _projectiles.Add(new ProjectileVisual
                {
                    Start = u.Position,
                    End = impactPos,
                    StartY = startY,
                    EndY = endY,
                    ArcHeightMeters = isArty ? 48.0f : 4.5f,
                    ElapsedSeconds = 0f,
                    DurationSeconds = isArty ? 1.45f : (float)Math.Clamp(dist / 360.0, 0.25, 0.95),
                    Faction = u.Faction,
                    IsArtillery = isArty,
                    TargetUnitIndex = targetIdx
                });

                u.FireCooldownSeconds = (float)(isArty ? _rng.NextRange(3.0, 5.5) : _rng.NextRange(1.4, 3.8));
            }
        }
    }

    public void QueryVisibleUnits(WorldBounds bounds, List<int> results)
    {
        results.Clear();
        for (int i = 0; i < _units.Length; i++)
        {
            if (bounds.Contains(_units[i].Position))
                results.Add(i);
        }
    }
}
