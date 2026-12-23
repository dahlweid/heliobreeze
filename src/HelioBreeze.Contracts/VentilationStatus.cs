namespace HelioBreeze.Contracts;

/// <summary>Who chooses the fan level.</summary>
public enum OperatingMode
{
    /// <summary>The unit follows its weekly program and sensor controls.</summary>
    Automatic,

    /// <summary>The fan level was set by hand and stays until changed.</summary>
    Manual,
}

/// <summary>Timed programs that temporarily override the fan level.</summary>
public enum ProgramKind
{
    /// <summary>Boost ventilation, e.g. while guests are over.</summary>
    Party,

    /// <summary>Reduced ventilation, e.g. at night.</summary>
    Quiet,
}

/// <summary>Holiday program setting of the unit.</summary>
public enum HolidayMode
{
    /// <summary>Holiday program off.</summary>
    Off,

    /// <summary>The fans run at intervals during the holiday.</summary>
    Interval,

    /// <summary>The fans run constantly at the holiday fan level.</summary>
    Constant,
}

/// <summary>Kinds of external sensors that can be connected to the unit.</summary>
public enum SensorKind
{
    /// <summary>Relative humidity (KWL-FTF), in %.</summary>
    Humidity,

    /// <summary>CO₂ concentration (KWL-CO2), in ppm.</summary>
    Co2,

    /// <summary>Volatile organic compounds (KWL-VOC), in ppm.</summary>
    Voc,
}

/// <summary>How serious a unit alert is.</summary>
public enum AlertSeverity
{
    /// <summary>For information, e.g. frost protection is active.</summary>
    Info,

    /// <summary>Needs attention, e.g. the filter must be changed.</summary>
    Warning,

    /// <summary>A fault of the unit, e.g. a broken sensor.</summary>
    Error,
}

/// <summary>What the unit at an address reports about itself.</summary>
/// <param name="Host">IP address or host name the unit answered on.</param>
/// <param name="Article">Article designation, e.g. "KWL EC 500W R".</param>
/// <param name="SoftwareVersion">Software version of the base module, e.g. "2.27".</param>
public sealed record UnitIdentity(string Host, string Article, string SoftwareVersion);

/// <summary>The four air temperatures around the heat exchanger, in °C; null when the sensor is missing.</summary>
/// <param name="Outdoor">Outdoor air entering the unit (T1).</param>
/// <param name="Supply">Supply air blown into the rooms (T2).</param>
/// <param name="Extract">Extract air taken from the rooms (T3).</param>
/// <param name="Exhaust">Exhaust air leaving the house (T4).</param>
public sealed record AirTemperatures(double? Outdoor, double? Supply, double? Extract, double? Exhaust);

/// <summary>Fan speeds in revolutions per minute; null when not reported.</summary>
/// <param name="SupplyRpm">Supply air fan.</param>
/// <param name="ExtractRpm">Extract air fan.</param>
public sealed record FanSpeeds(int? SupplyRpm, int? ExtractRpm);

/// <summary>State of a timed program (party or quiet).</summary>
/// <param name="Active">Whether the program is running.</param>
/// <param name="RemainingMinutes">Minutes until it ends; null when not reported.</param>
/// <param name="DurationMinutes">Duration the program runs for when started.</param>
/// <param name="FanLevel">Fan level the unit uses while the program runs (configured on the unit).</param>
public sealed record TimedProgramState(bool Active, int? RemainingMinutes, int? DurationMinutes, int? FanLevel);

/// <summary>Holiday program as configured on the unit (read-only here).</summary>
/// <param name="Mode">Off, interval or constant.</param>
/// <param name="FanLevel">Fan level during the holiday.</param>
/// <param name="Start">First day as text in the unit's date format.</param>
/// <param name="End">Last day as text in the unit's date format.</param>
/// <param name="IntervalHours">Hours between runs in interval mode.</param>
/// <param name="SwitchOnMinutes">Run time per interval in minutes.</param>
public sealed record HolidayState(HolidayMode Mode, int? FanLevel, string? Start, string? End, int? IntervalHours, int? SwitchOnMinutes);

/// <summary>Filter maintenance state.</summary>
/// <param name="RemainingDays">Days until the next filter change, one decimal; null when not reported.</param>
/// <param name="IntervalMonths">Change interval in months; 0 means the reminder is off.</param>
/// <param name="ChangeDue">Whether the unit asks for a filter change.</param>
public sealed record FilterState(double? RemainingDays, int? IntervalMonths, bool ChangeDue);

/// <summary>Bypass state and configured temperature thresholds (read-only here).</summary>
/// <param name="RoomTemperature">Room (extract air) temperature above which the bypass may open.</param>
/// <param name="MinOutdoorTemperature">Outdoor temperature below which the bypass stays closed.</param>
public sealed record BypassSettings(int? RoomTemperature, int? MinOutdoorTemperature)
{
    /// <summary>Whether the unit reports the bypass flap open; null when the state is unavailable.</summary>
    public bool? IsOpen { get; init; }
}

/// <summary>Reading of a connected external sensor.</summary>
/// <param name="Kind">Humidity, CO₂ or VOC.</param>
/// <param name="Index">Sensor number 1-8.</param>
/// <param name="Value">Measured value.</param>
/// <param name="Unit">"%" or "ppm".</param>
public sealed record SensorReading(SensorKind Kind, int Index, double Value, string Unit);

/// <summary>An error, warning or info reported by the unit.</summary>
/// <param name="Severity">How serious it is.</param>
/// <param name="Code">Stable code for translations, e.g. "filter_change_due" or "error_10".</param>
/// <param name="Message">English description.</param>
public sealed record UnitAlert(AlertSeverity Severity, string Code, string Message);

/// <summary>Everything read from the unit at one point in time.</summary>
/// <param name="ReadAt">When the read completed.</param>
/// <param name="Mode">Automatic or manual.</param>
/// <param name="FanLevel">Current fan level 0-4.</param>
/// <param name="FanPercent">Current fan speed in percent.</param>
/// <param name="Temperatures">The four air temperatures.</param>
/// <param name="HeatRecoveryEfficiency">Supply-side temperature efficiency in whole percent; null while not meaningful.</param>
/// <param name="Fans">Fan speeds.</param>
/// <param name="Party">Party program.</param>
/// <param name="Quiet">Quiet program.</param>
/// <param name="Holiday">Holiday program.</param>
/// <param name="Filter">Filter maintenance.</param>
/// <param name="Bypass">Bypass state and thresholds.</param>
/// <param name="Sensors">Connected external sensors; absent sensors are omitted.</param>
/// <param name="Alerts">Active errors, warnings and infos.</param>
public sealed record VentilationStatus(
    DateTimeOffset ReadAt,
    OperatingMode Mode,
    int FanLevel,
    double? FanPercent,
    AirTemperatures Temperatures,
    double? HeatRecoveryEfficiency,
    FanSpeeds Fans,
    TimedProgramState Party,
    TimedProgramState Quiet,
    HolidayState Holiday,
    FilterState Filter,
    BypassSettings Bypass,
    IReadOnlyList<SensorReading> Sensors,
    IReadOnlyList<UnitAlert> Alerts);
