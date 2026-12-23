namespace HelioBreeze.Contracts;

/// <summary>The ventilation program selected on the unit, not necessarily in effect in manual mode.</summary>
/// <param name="Profile">0–2: standard programs; 3–4: custom programs; 5: off.</param>
/// <param name="ReadAt">When the entire schedule was read from the unit.</param>
/// <param name="Days">Monday through Sunday, or empty when the program is off.</param>
public sealed record WeeklySchedule(int Profile, DateTimeOffset ReadAt, IReadOnlyList<ScheduleDay> Days);

/// <summary>The configured intervals for one day.</summary>
/// <param name="Weekday">1 = Monday through 7 = Sunday.</param>
/// <param name="Intervals">Configured intervals in device slot order.</param>
public sealed record ScheduleDay(int Weekday, IReadOnlyList<ScheduleInterval> Intervals);

/// <summary>A configured ventilation interval in the unit's local time.</summary>
/// <param name="From">Start in HH:mm format.</param>
/// <param name="To">End in HH:mm format.</param>
/// <param name="FanLevel">Configured fan level, including 0 = off.</param>
public sealed record ScheduleInterval(string From, string To, int FanLevel);
