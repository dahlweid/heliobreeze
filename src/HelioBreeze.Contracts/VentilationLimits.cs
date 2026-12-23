namespace HelioBreeze.Contracts;

/// <summary>Limits the unit accepts and the choices offered in the user interfaces.</summary>
public static class VentilationLimits
{
    /// <summary>Highest fan level; 0 switches the fans off.</summary>
    public const int MaxFanLevel = 4;

    /// <summary>Shortest party or quiet program.</summary>
    public const int MinProgramMinutes = 5;

    /// <summary>Longest party or quiet program.</summary>
    public const int MaxProgramMinutes = 180;

    /// <summary>Shortest filter change interval that can be set. 0 (reminder off) is deliberately not offered.</summary>
    public const int MinFilterIntervalMonths = 1;

    /// <summary>Longest filter change interval.</summary>
    public const int MaxFilterIntervalMonths = 12;

    /// <summary>Program durations offered in the user interfaces.</summary>
    public static readonly IReadOnlyList<int> ProgramPresetMinutes = [15, 30, 60, 120, 180];

    /// <summary>Program duration preselected in the user interfaces.</summary>
    public const int DefaultProgramMinutes = 180;
}
