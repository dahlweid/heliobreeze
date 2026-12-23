namespace HelioBreeze.Contracts;

/// <summary>A change requested from the ventilation unit.</summary>
public abstract record VentilationCommand
{
    /// <summary>Prevents subclasses outside this assembly, so every consumer can handle all commands.</summary>
    private protected VentilationCommand()
    {
    }
}

/// <summary>Switches to manual mode at a fixed fan level.</summary>
/// <param name="Level">Fan level 0-<see cref="VentilationLimits.MaxFanLevel"/>; 0 switches the fans off.</param>
public sealed record SetFanLevel(int Level) : VentilationCommand;

/// <summary>Returns control to the unit's weekly program and sensor controls.</summary>
public sealed record SetAutomaticMode : VentilationCommand;

/// <summary>Starts the party or quiet program; starting one stops the other.</summary>
/// <param name="Program">Which program.</param>
/// <param name="DurationMinutes">Run time, <see cref="VentilationLimits.MinProgramMinutes"/>-<see cref="VentilationLimits.MaxProgramMinutes"/>.</param>
public sealed record StartProgram(ProgramKind Program, int DurationMinutes) : VentilationCommand;

/// <summary>Stops a running party or quiet program.</summary>
/// <param name="Program">Which program.</param>
public sealed record StopProgram(ProgramKind Program) : VentilationCommand;

/// <summary>Confirms that the filters were changed; the unit restarts its change interval from today.</summary>
public sealed record ConfirmFilterChange : VentilationCommand;

/// <summary>Sets the filter change interval.</summary>
/// <param name="Months"><see cref="VentilationLimits.MinFilterIntervalMonths"/>-<see cref="VentilationLimits.MaxFilterIntervalMonths"/>.</param>
public sealed record SetFilterInterval(int Months) : VentilationCommand;

/// <summary>Whether reading the unit back after a command shows the requested change.</summary>
public enum CommandVerification
{
    /// <summary>The unit reports the requested state.</summary>
    Confirmed,

    /// <summary>The unit acknowledged the write but reports a different state, e.g. because it enforces a minimum fan level.</summary>
    NotApplied,

    /// <summary>The unit acknowledged the write, but reading it back failed; the actual state is unknown.</summary>
    Unverified,
}

/// <summary>Result of a command that the unit acknowledged.</summary>
/// <param name="Verification">What reading the unit back showed.</param>
/// <param name="Detail">Stable code explaining a deviation, e.g. "fan_level_not_accepted"; null when confirmed as requested.</param>
/// <param name="Status">The state read back; null when <see cref="CommandVerification.Unverified"/>.</param>
public sealed record CommandOutcome(CommandVerification Verification, string? Detail, VentilationStatus? Status);
