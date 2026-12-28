using Echelon.Core.Map;
using Echelon.Core.Sim;
using Echelon.Core.World;
using Echelon.Core.Zoom;

namespace Echelon.Core.Oob;

/// <summary>
/// Decoupled pure-C# Order of Battle, Hourly Game Clock, Dynamic Territory Control Grid, and Basic Advance AI.
/// At Game Time 0, both armies start deployed along the outer West/East theater edges and advance toward each
/// other at realistic speeds governed by unit type, battalion size, and underlying roads/rails/terrain.
/// </summary>
public sealed class TheaterSimulation
{
    private readonly TheaterMap _map;
    private readonly List<DivisionNode> _divisions = new();
    private readonly List<BrigadeNode> _brigades = new();
    private readonly List<BattalionNode> _battalions = new();
    private readonly List<CompanyNode> _companies = new();
    private readonly List<PlatoonNode> _platoons = new();
    private readonly List<ColumnCluster> _columns = new();
    private TacticalUnit[] _units = Array.Empty<TacticalUnit>();
    private readonly List<ProjectileVisual> _projectiles = new();
    private readonly List<ExplosionVisual> _explosions = new();

    private DeterministicRng _rng;
    private double _lastStatsUpdateHours = -1.0;

    public GameClock Clock { get; } = new();
    public TerritoryControlGrid Territory { get; } = new();

    /// <summary>When true, disables Level E projectile/explosion combat animations while keeping movement & AI active.</summary>
    public bool FreezeCombatVfx { get; set; } = true;

    public IReadOnlyList<DivisionNode> Divisions => _divisions;
    public IReadOnlyList<BrigadeNode> Brigades => _brigades;
    public IReadOnlyList<BattalionNode> Battalions => _battalions;
    public IReadOnlyList<CompanyNode> Companies => _companies;
    public IReadOnlyList<PlatoonNode> Platoons => _platoons;
    public IReadOnlyList<ColumnCluster> Columns => _columns;
    public ReadOnlySpan<TacticalUnit> Units => _units;
    public int TotalUnitCount => _units.Length;
    public IReadOnlyList<ProjectileVisual> ActiveProjectiles => _projectiles;
    public IReadOnlyList<ExplosionVisual> ActiveExplosions => _explosions;

    public TheaterSimulation(TheaterMap map, ulong seed = 0xEC4E104UL)
    {
        _map = map;
        _rng = new DeterministicRng(seed);
        BuildEdgeDeployedOrderOfBattle();
        SyncHierarchyCentroidsAndControl(initialStamp: true);
    }

    private void BuildEdgeDeployedOrderOfBattle()
    {
        var unitList = new List<TacticalUnit>(4_500);
        // Valdoria rolls in from the West Edge; Korsenia rolls in from the East Edge.
        BuildFactionForce(FactionId.Valdoria, startEdgeX: 3_150.0, advanceSign: +1.0, unitList);
        BuildFactionForce(FactionId.Korsenia, startEdgeX: 28_850.0, advanceSign: -1.0, unitList);
        _units = unitList.ToArray();
    }

    private void BuildFactionForce(FactionId faction, double startEdgeX, double advanceSign, List<TacticalUnit> unitList)
    {
        string prefix = faction == FactionId.Valdoria ? "VLD" : "KRS";
        double facing = advanceSign > 0 ? 0.0 : Math.PI;

        // 2 Divisions per nation deployed North & South along the theater edge
        var divSpecs = new (string Desig, string Name, UnitBranch Branch, double CenterZ)[]
        {
            faction == FactionId.Valdoria
                ? ("1 AD", "1st Armored Division", UnitBranch.Armor, 7_600.0)
                : ("4 GTD", "4th Guards Tank Division", UnitBranch.Armor, 7_900.0),
            faction == FactionId.Valdoria
                ? ("2 MD", "2nd Mechanized Division", UnitBranch.MechanizedInfantry, 12_800.0)
                : ("7 MRD", "7th Motor Rifle Division", UnitBranch.MechanizedInfantry, 12_500.0)
        };

        for (int d = 0; d < divSpecs.Length; d++)
        {
            var spec = divSpecs[d];
            int divIdx = _divisions.Count;
            string divId = $"{prefix}_DIV_{d + 1}";
            var bdeIndices = new List<int>();

            // 3 Brigades per Division: Light Vanguard (fast/small), Heavy Maneuver (medium), Infantry/Fires (large/slower)
            var bdeSpecs = new (string Label, UnitBranch Branch, double OffsetX, double OffsetZ)[]
            {
                ("1st Vanguard Bde", UnitBranch.Armor, advanceSign * 520.0, -1_250.0),
                ("2nd Mechanized Bde", UnitBranch.MechanizedInfantry, advanceSign * 140.0, 120.0),
                ("3rd Support/Inf Bde", d == 0 ? UnitBranch.Artillery : UnitBranch.MechanizedInfantry, -advanceSign * 340.0, 1_450.0)
            };

            for (int b = 0; b < bdeSpecs.Length; b++)
            {
                var bs = bdeSpecs[b];
                int bdeIdx = _brigades.Count;
                bdeIndices.Add(bdeIdx);
                string bdeId = $"{divId}_BDE_{b + 1}";
                var bdeBasePos = new WorldPos2D(
                    Math.Clamp(startEdgeX + bs.OffsetX, TheaterMap.NationBounds.MinX + 350.0, TheaterMap.NationBounds.MaxX - 350.0),
                    Math.Clamp(spec.CenterZ + bs.OffsetZ, TheaterMap.NationBounds.MinZ + 700.0, TheaterMap.NationBounds.MaxZ - 700.0));

                var bnIndices = new List<int>();
                // 3 Battalions per Brigade with intentionally varied sizes (24 -> 108 units) to demonstrate size-based speed!
                var bnTemplates = new (string Role, UnitCategory Cat, int UnitsPerPlatoon, double Dz)[]
                {
                    // Light fast vanguard battalion (24 units total: 2 companies x 3 platoons x 4 units)
                    ("Recon/Vanguard", bs.Branch == UnitBranch.Artillery ? UnitCategory.Artillery : UnitCategory.Ifv, 4, -460.0),
                    // Standard armored/mech battalion (54 units total: 2 companies x 3 platoons x 9 units)
                    ("Assault", bs.Branch == UnitBranch.Armor ? UnitCategory.Tank : UnitCategory.InfantrySquad, 9, 0.0),
                    // Heavy reinforced battalion (96 units total: 2 companies x 3 platoons x 16 units -> noticeably slower!)
                    ("Heavy", bs.Branch == UnitBranch.Artillery ? UnitCategory.Artillery : (b == 2 ? UnitCategory.InfantrySquad : UnitCategory.Tank), 16, +460.0)
                };

                for (int bn = 0; bn < bnTemplates.Length; bn++)
                {
                    var tpl = bnTemplates[bn];
                    int bnIdx = _battalions.Count;
                    bnIndices.Add(bnIdx);
                    string bnId = $"{bdeId}_BN_{bn + 1}";
                    var bnPos = new WorldPos2D(
                        Math.Clamp(bdeBasePos.X - advanceSign * (bn * 180.0), TheaterMap.NationBounds.MinX + 320.0, TheaterMap.NationBounds.MaxX - 320.0),
                        Math.Clamp(bdeBasePos.Z + tpl.Dz, TheaterMap.NationBounds.MinZ + 450.0, TheaterMap.NationBounds.MaxZ - 450.0));

                    var compIndices = new List<int>();
                    int totalBnUnits = 2 * 3 * tpl.UnitsPerPlatoon;

                    // 2 Companies per Battalion (each Company is a Level D ColumnCluster)
                    for (int c = 0; c < 2; c++)
                    {
                        int compIdx = _companies.Count;
                        compIndices.Add(compIdx);
                        string compId = $"{bnId}_CO_{c + 1}";
                        string compLetter = c == 0 ? "Alpha" : "Bravo";
                        var compPos = bnPos.Offset(-advanceSign * (c * 95.0), (c == 0 ? -55.0 : +55.0));

                        int compUnitStart = unitList.Count;
                        var platIndices = new List<int>();
                        int colIdx = _columns.Count;

                        // 3 Platoons per Company
                        for (int pl = 0; pl < 3; pl++)
                        {
                            int platIdx = _platoons.Count;
                            platIndices.Add(platIdx);
                            string platId = $"{compId}_PLT_{pl + 1}";
                            int platUnitStart = unitList.Count;
                            var platOffset = new WorldPos2D(-advanceSign * (pl * 28.0), (pl - 1) * 26.0);
                            var platPos = compPos + platOffset;

                            int cols = tpl.UnitsPerPlatoon <= 4 ? 2 : 4;
                            for (int u = 0; u < tpl.UnitsPerPlatoon; u++)
                            {
                                int r = u / cols;
                                int col = u % cols;
                                var localOff = platOffset.Offset(
                                    -advanceSign * (r * 13.0) + _rng.NextRange(-2.0, 2.0),
                                    (col - (cols - 1) * 0.5) * 11.0 + _rng.NextRange(-2.0, 2.0));
                                var uPos = compPos + localOff;

                                unitList.Add(new TacticalUnit
                                {
                                    Id = unitList.Count + 1,
                                    Faction = faction,
                                    Category = tpl.Cat,
                                    DivisionIndex = divIdx,
                                    BrigadeIndex = bdeIdx,
                                    BattalionIndex = bnIdx,
                                    CompanyIndex = compIdx,
                                    PlatoonIndex = platIdx,
                                    ColumnIndex = colIdx,
                                    OffsetInCompany = localOff,
                                    HomePos = uPos,
                                    Position = uPos,
                                    HeadingRadians = (float)facing,
                                    TurretYawRadians = (float)facing,
                                    FireCooldownSeconds = (float)_rng.NextRange(0.4, 3.5),
                                    RespawnTimerSeconds = 0f,
                                    IsDestroyed = false,
                                    Health = 100f
                                });
                            }

                            _platoons.Add(new PlatoonNode(
                                platId, $"{pl + 1}st Platoon", divIdx, bdeIdx, bnIdx, compIdx,
                                faction, tpl.Cat, platPos, platUnitStart, tpl.UnitsPerPlatoon));
                        }

                        int compUnitCount = unitList.Count - compUnitStart;
                        _companies.Add(new CompanyNode(
                            compId, $"{compLetter} Company", divIdx, bdeIdx, bnIdx,
                            faction, tpl.Cat, compPos, compUnitCount, platIndices));

                        var colCluster = new ColumnCluster(
                            $"{compId}_COL", bnIdx, compIdx, faction, tpl.Cat, compPos, facing, compUnitStart, compUnitCount)
                        {
                            LastSpeed = MovementModel.EvaluateSpeed(_map, compPos, tpl.Cat, totalBnUnits)
                        };
                        _columns.Add(colCluster);
                    }

                    var bnNode = new BattalionNode(
                        bnId, $"{prefix} {bn + 1}st {tpl.Role} Bn ({totalBnUnits})",
                        divIdx, bdeIdx, faction, bs.Branch, tpl.Cat, bnPos, totalBnUnits, compIndices)
                    {
                        HeadingRadians = facing,
                        LastSpeed = MovementModel.EvaluateSpeed(_map, bnPos, tpl.Cat, totalBnUnits)
                    };
                    _battalions.Add(bnNode);
                }

                _brigades.Add(new BrigadeNode(bdeId, $"{prefix} {bs.Label}", $"{b + 1} BDE", divIdx, faction, bs.Branch, bdeBasePos, bnIndices));
            }

            _divisions.Add(new DivisionNode(divId, spec.Name, spec.Desig, faction, spec.Branch, new WorldPos2D(startEdgeX, spec.CenterZ), bdeIndices));
        }
    }

    /// <summary>Advances real-time simulation using the GameClock speed scale.</summary>
    public void Tick(double dtRealSeconds, ZoomLevel activeZoom, WorldBounds visibleBounds)
    {
        double dtHours = Clock.Advance(dtRealSeconds);
        TickSimulatedHours(dtHours, activeZoom, visibleBounds);
    }

    /// <summary>Advances simulation deterministically by a given number of simulated hours.</summary>
    public void TickSimulatedHours(double dtHours, ZoomLevel activeZoom, WorldBounds visibleBounds)
    {
        if (dtHours <= 0.0) return;

        // 1. Basic Advance AI: Every Battalion's Companies move toward the nearest opposing formation,
        //    steering gently toward faster roads/rails/bridges and halting cleanly on frontline contact.
        const double engagementStandoffMeters = 420.0;
        var nationBounds = TheaterMap.NationBounds;

        for (int cIdx = 0; cIdx < _columns.Count; cIdx++)
        {
            var col = _columns[cIdx];
            var bn = _battalions[col.BattalionIndex];

            // Find nearest opposing enemy ColumnCluster
            WorldPos2D targetPos = FindNearestEnemyColumn(col, out double nearestEnemyDist);

            if (nearestEnemyDist <= engagementStandoffMeters)
            {
                col.AiState = AiOrderState.EngagedOnFrontline;
                double dxE = targetPos.X - col.CurrentPos.X;
                double dzE = targetPos.Z - col.CurrentPos.Z;
                col.HeadingRadians = Math.Atan2(dzE, dxE);
                col.LastSpeed = MovementModel.EvaluateSpeed(_map, col.CurrentPos, col.PrimaryCategory, bn.TotalUnitCount);
            }
            else
            {
                col.AiState = AiOrderState.AdvancingToContact;

                // Evaluate base direction toward enemy + gentle preference for nearby faster roads/rails/bridges
                double bestHeading = ChooseTerrainAwareHeading(col.CurrentPos, targetPos, col.PrimaryCategory, bn.TotalUnitCount);
                col.HeadingRadians = bestHeading;

                var speed = MovementModel.EvaluateSpeed(_map, col.CurrentPos, col.PrimaryCategory, bn.TotalUnitCount);
                col.LastSpeed = speed;

                // Cap single step so we never tunnel past the enemy standoff line at high clock speeds
                double maxStep = Math.Max(0.0, nearestEnemyDist - engagementStandoffMeters * 0.92);
                double stepMeters = Math.Min(maxStep, speed.EffectiveMetersPerHour * dtHours);

                double nextX = Math.Clamp(col.CurrentPos.X + Math.Cos(bestHeading) * stepMeters, nationBounds.MinX + 180.0, nationBounds.MaxX - 180.0);
                double nextZ = Math.Clamp(col.CurrentPos.Z + Math.Sin(bestHeading) * stepMeters, nationBounds.MinZ + 180.0, nationBounds.MaxZ - 180.0);
                col.CurrentPos = new WorldPos2D(nextX, nextZ);
            }

            // Propagate company position to subordinate Platoons and Individual TacticalUnits
            var company = _companies[col.CompanyIndex];
            company.Position = col.CurrentPos;

            float headingF = (float)col.HeadingRadians;
            for (int u = col.UnitStartIndex; u < col.UnitStartIndex + col.UnitCount; u++)
            {
                ref var unit = ref _units[u];
                unit.Position = col.CurrentPos + unit.OffsetInCompany;
                unit.HeadingRadians = headingF;
                unit.TurretYawRadians = headingF;
            }

            foreach (int pIdx in company.PlatoonIndices)
            {
                var plat = _platoons[pIdx];
                double sx = 0, sz = 0;
                for (int u = plat.UnitStartIndex; u < plat.UnitStartIndex + plat.UnitCount; u++)
                {
                    sx += _units[u].Position.X;
                    sz += _units[u].Position.Z;
                }
                plat.Position = new WorldPos2D(sx / Math.Max(1, plat.UnitCount), sz / Math.Max(1, plat.UnitCount));
            }
        }

        // 2. Bubble positions up to Battalion -> Brigade -> Division & stamp Dynamic Territory Control
        SyncHierarchyCentroidsAndControl(initialStamp: false, dtHours: dtHours);

        // 3. Optional Level E combat VFX (frozen when FreezeCombatVfx == true)
        if (FreezeCombatVfx || activeZoom < ZoomLevel.E)
        {
            _projectiles.Clear();
            _explosions.Clear();
        }
    }

    private WorldPos2D FindNearestEnemyColumn(ColumnCluster self, out double bestDist)
    {
        bestDist = double.MaxValue;
        WorldPos2D bestPos = _map.PrimaryFlashpoint;

        for (int i = 0; i < _columns.Count; i++)
        {
            var other = _columns[i];
            if (other.Faction == self.Faction) continue;
            double d = self.CurrentPos.DistanceTo(other.CurrentPos);
            if (d < bestDist)
            {
                bestDist = d;
                bestPos = other.CurrentPos;
            }
        }
        return bestPos;
    }

    /// <summary>
    /// Simple local lookahead steering: moves toward the enemy while slightly favoring nearby highways,
    /// rail corridors, and bridges when crossing the Vorn River valley.
    /// </summary>
    private double ChooseTerrainAwareHeading(WorldPos2D pos, WorldPos2D target, UnitCategory cat, int bnSize)
    {
        double directAngle = Math.Atan2(target.Z - pos.Z, target.X - pos.X);

        // Probe 5 forward candidate bearings (-42, -21, 0, +21, +42 deg) ~160m ahead and maximize forward velocity!
        double bestAngle = directAngle;
        double bestScore = double.NegativeInfinity;
        const double probeDist = 160.0;

        for (int k = -2; k <= 2; k++)
        {
            double delta = k * 0.36; // ~20.6 degrees
            double candAngle = directAngle + delta;
            var probe = new WorldPos2D(pos.X + Math.Cos(candAngle) * probeDist, pos.Z + Math.Sin(candAngle) * probeDist);
            var speed = MovementModel.EvaluateSpeed(_map, probe, cat, bnSize);

            // Effective forward progress toward target = speed * cos(delta)
            double score = speed.EffectiveKmh * Math.Cos(delta);
            if (score > bestScore)
            {
                bestScore = score;
                bestAngle = candAngle;
            }
        }

        return bestAngle;
    }

    private void SyncHierarchyCentroidsAndControl(bool initialStamp, double dtHours = 0.0)
    {
        // Battalions from Companies + Stamp Territory Control
        float stampStrength = initialStamp ? 0.55f : (float)Math.Clamp(dtHours * 1.4, 0.04, 0.65);

        for (int bIdx = 0; bIdx < _battalions.Count; bIdx++)
        {
            var bn = _battalions[bIdx];
            double sx = 0, sz = 0;
            bool anyEngaged = false;
            MovementSpeedBreakdown sampleSpeed = bn.LastSpeed;

            foreach (int cIdx in bn.CompanyIndices)
            {
                var comp = _companies[cIdx];
                sx += comp.Position.X;
                sz += comp.Position.Z;
                var col = _columns[cIdx];
                if (col.AiState == AiOrderState.EngagedOnFrontline) anyEngaged = true;
                sampleSpeed = col.LastSpeed;
                bn.HeadingRadians = col.HeadingRadians;

                // Each advancing company claims a ~1.45 km operational control zone around itself
                Territory.StampControl(comp.Position, comp.Faction, radiusMeters: 1_450.0, deltaStrength: stampStrength);
            }

            bn.Position = new WorldPos2D(sx / Math.Max(1, bn.CompanyIndices.Count), sz / Math.Max(1, bn.CompanyIndices.Count));
            bn.AiState = anyEngaged ? AiOrderState.EngagedOnFrontline : AiOrderState.AdvancingToContact;
            bn.LastSpeed = sampleSpeed;
        }

        // Brigades from Battalions
        foreach (var bde in _brigades)
        {
            double sx = 0, sz = 0;
            foreach (int bnIdx in bde.BattalionIndices)
            {
                sx += _battalions[bnIdx].Position.X;
                sz += _battalions[bnIdx].Position.Z;
            }
            bde.Position = new WorldPos2D(sx / Math.Max(1, bde.BattalionIndices.Count), sz / Math.Max(1, bde.BattalionIndices.Count));
        }

        // Divisions from Brigades
        foreach (var div in _divisions)
        {
            double sx = 0, sz = 0;
            foreach (int bdeIdx in div.BrigadeIndices)
            {
                sx += _brigades[bdeIdx].Position.X;
                sz += _brigades[bdeIdx].Position.Z;
            }
            div.Position = new WorldPos2D(sx / Math.Max(1, div.BrigadeIndices.Count), sz / Math.Max(1, div.BrigadeIndices.Count));
        }

        if (initialStamp || Math.Abs(Clock.ElapsedHours - _lastStatsUpdateHours) >= 0.08)
        {
            Territory.RecomputeStats();
            _lastStatsUpdateHours = Clock.ElapsedHours;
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
