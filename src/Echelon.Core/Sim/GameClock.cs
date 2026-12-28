namespace Echelon.Core.Sim;

/// <summary>
/// Operational game clock advancing in simulated hours (displayed at hourly granularity: Day D, HH:00).
/// </summary>
public sealed class GameClock
{
    public const int StartHourOfDay = 6; // Day 1, 06:00

    public static readonly (string Label, double HoursPerRealSecond)[] SpeedPresets =
    {
        ("1x",  0.05),  // 1 sim hour per 20 real seconds
        ("4x",  0.20),  // 1 sim hour per 5 real seconds (default demo speed)
        ("12x", 0.60),  // 1 sim hour per 1.67 real seconds
        ("30x", 1.50)   // 1 sim day per 16 real seconds
    };

    public double ElapsedHours { get; private set; }
    public int SpeedPresetIndex { get; private set; } = 1; // Default 4x so armies visibly roll in
    public bool IsPaused { get; set; }

    public double HoursPerRealSecond => IsPaused ? 0.0 : SpeedPresets[SpeedPresetIndex].HoursPerRealSecond;
    public string SpeedLabel => IsPaused ? "PAUSED" : SpeedPresets[SpeedPresetIndex].Label;

    public int WholeHoursElapsed => (int)Math.Floor(ElapsedHours + 1e-6);
    public int DayNumber => 1 + (StartHourOfDay + WholeHoursElapsed) / 24;
    public int HourOfDay => (StartHourOfDay + WholeHoursElapsed) % 24;

    public string FormatHourlyDisplay() => $"DAY {DayNumber}  {HourOfDay:00}:00  (T+{WholeHoursElapsed}h)";

    public void SetSpeedPreset(int index)
        => SpeedPresetIndex = Math.Clamp(index, 0, SpeedPresets.Length - 1);

    public void CycleSpeedPreset()
        => SpeedPresetIndex = (SpeedPresetIndex + 1) % SpeedPresets.Length;

    /// <summary>Advances clock by real seconds and returns elapsed simulated hours for this tick.</summary>
    public double Advance(double dtRealSeconds)
    {
        if (IsPaused || dtRealSeconds <= 0.0) return 0.0;
        double dtHours = Math.Clamp(dtRealSeconds, 0.0, 0.1) * HoursPerRealSecond;
        ElapsedHours += dtHours;
        return dtHours;
    }

    /// <summary>Advances clock directly by a fixed number of simulated hours (used for deterministic tests/captures).</summary>
    public double AdvanceSimulatedHours(double dtHours)
    {
        if (dtHours <= 0.0) return 0.0;
        ElapsedHours += dtHours;
        return dtHours;
    }
}
