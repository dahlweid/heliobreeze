using System.Globalization;
using HelioBreeze.Contracts;

namespace HelioBreeze.Device;

/// <summary>A Helios easyControls ventilation unit: reads its status and executes commands with read-back verification.</summary>
/// <remarks>
/// Commands are validated before anything is sent, written in one session, then read back and compared with the request.
/// A full status takes around ten seconds on a real unit, so once a status is known only the variables a command affects
/// are read back and merged into it; the caller refreshes the rest (temperatures, fan speeds) afterwards.
/// Commands are serialized, so the read-back of one command never shows the effect of another.
/// Reads are not retried; a failed write is never repeated automatically, because the unit may already have applied it.
/// </remarks>
/// <param name="transport">How to reach the unit: <see cref="HeliosModbusClient"/> or the simulator.</param>
/// <param name="time">Clock for <see cref="VentilationStatus.ReadAt"/>.</param>
public sealed class HeliosUnit(IHeliosTransport transport, TimeProvider time)
{
    /// <summary>Serializes commands including their read-back.</summary>
    private readonly SemaphoreSlim _commandGate = new(1, 1);

    /// <summary>Raw values of the latest full status, updated by command read-backs; null until a status was read.</summary>
    private volatile IReadOnlyDictionary<string, string>? _lastValues;

    /// <summary>The address of the unit.</summary>
    public string Host => transport.Host;

    /// <summary>Reads article and software version, confirming that a Helios unit answers.</summary>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>What the unit reports about itself.</returns>
    /// <exception cref="HeliosException">The unit is unreachable or does not speak the easyControls dialect.</exception>
    public async Task<UnitIdentity> IdentifyAsync(CancellationToken cancellationToken)
    {
        var values = await transport.ReadAsync([HeliosVariables.Article, HeliosVariables.Software], cancellationToken);
        return new UnitIdentity(transport.Host, values[HeliosVariables.Article].Trim(), values[HeliosVariables.Software].Trim());
    }

    /// <summary>Reads the full status. This takes several seconds on a real unit (two Modbus requests per variable).</summary>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The status.</returns>
    /// <exception cref="HeliosException">The unit is unreachable, times out or answers unexpectedly.</exception>
    public async Task<VentilationStatus> ReadStatusAsync(CancellationToken cancellationToken)
    {
        var values = await transport.ReadAsync(HeliosVariables.Status, cancellationToken);
        _lastValues = values;
        return HeliosStatusMapper.Map(values, time.GetUtcNow());
    }

    /// <summary>Reads what a command affects and merges it into the last status; reads everything when none is known.</summary>
    private async Task<VentilationStatus> ReadBackAsync(VentilationCommand command, CancellationToken cancellationToken)
    {
        if (_lastValues is not { } last)
            return await ReadStatusAsync(cancellationToken);

        var changed = await transport.ReadAsync(ReadBackVariables(command), cancellationToken);
        var merged = new Dictionary<string, string>(last, StringComparer.Ordinal);
        foreach (var (variable, value) in changed)
            merged[variable] = value;
        _lastValues = merged;
        return HeliosStatusMapper.Map(merged, time.GetUtcNow());
    }

    /// <summary>Executes a command and reports what the unit does afterwards.</summary>
    /// <param name="command">The requested change.</param>
    /// <param name="cancellationToken">Cancels the command.</param>
    /// <returns>
    /// The verification result and the status read back. A failed read-back is reported as
    /// <see cref="CommandVerification.Unverified"/> rather than as an error, because the write itself was acknowledged.
    /// </returns>
    /// <exception cref="HeliosException">
    /// <see cref="HeliosErrorKind.InvalidCommand"/> before anything is sent; <see cref="HeliosErrorKind.Unreachable"/> when no
    /// connection could be opened; <see cref="HeliosErrorKind.WriteUnconfirmed"/> when writing failed midway.
    /// </exception>
    public async Task<CommandOutcome> ExecuteAsync(VentilationCommand command, CancellationToken cancellationToken)
    {
        var writes = PlanWrites(command);
        await _commandGate.WaitAsync(cancellationToken);
        try
        {
            try
            {
                await transport.WriteAsync(writes, cancellationToken);
            }
            catch (HeliosException ex) when (ex.Kind != HeliosErrorKind.Unreachable)
            {
                throw new HeliosException(HeliosErrorKind.WriteUnconfirmed,
                    $"Writing to the Helios unit at {transport.Host} failed midway; the change may or may not be applied. {ex.Message}", ex);
            }

            VentilationStatus status;
            try
            {
                status = await ReadBackAsync(command, cancellationToken);
            }
            catch (HeliosException)
            {
                return new CommandOutcome(CommandVerification.Unverified, "readback_failed", null);
            }

            var deviation = Verify(command, status);
            return new CommandOutcome(deviation is null ? CommandVerification.Confirmed : CommandVerification.NotApplied, deviation, status);
        }
        finally
        {
            _commandGate.Release();
        }
    }

    /// <summary>Validates a command and translates it into variable writes in the order they must be applied.</summary>
    /// <exception cref="HeliosException">The command exceeds the unit's limits.</exception>
    private static IReadOnlyList<(string Variable, string Value)> PlanWrites(VentilationCommand command) => command switch
    {
        SetFanLevel { Level: < 0 or > VentilationLimits.MaxFanLevel } =>
            throw Invalid($"Fan level must be between 0 and {VentilationLimits.MaxFanLevel}."),
        SetFanLevel c => [(HeliosVariables.Mode, "1"), (HeliosVariables.FanLevel, Format(c.Level))],
        SetAutomaticMode => [(HeliosVariables.Mode, "0")],
        StartProgram { DurationMinutes: < VentilationLimits.MinProgramMinutes or > VentilationLimits.MaxProgramMinutes } =>
            throw Invalid($"Program duration must be between {VentilationLimits.MinProgramMinutes} and {VentilationLimits.MaxProgramMinutes} minutes."),
        StartProgram { Program: ProgramKind.Party } c =>
            [(HeliosVariables.QuietActive, "0"), (HeliosVariables.PartyDuration, Format(c.DurationMinutes)), (HeliosVariables.PartyActive, "1")],
        StartProgram { Program: ProgramKind.Quiet } c =>
            [(HeliosVariables.PartyActive, "0"), (HeliosVariables.QuietDuration, Format(c.DurationMinutes)), (HeliosVariables.QuietActive, "1")],
        StopProgram { Program: ProgramKind.Party } => [(HeliosVariables.PartyActive, "0")],
        StopProgram { Program: ProgramKind.Quiet } => [(HeliosVariables.QuietActive, "0")],
        ConfirmFilterChange => [(HeliosVariables.FilterReset, "1")],
        SetFilterInterval { Months: < VentilationLimits.MinFilterIntervalMonths or > VentilationLimits.MaxFilterIntervalMonths } =>
            throw Invalid($"Filter interval must be between {VentilationLimits.MinFilterIntervalMonths} and {VentilationLimits.MaxFilterIntervalMonths} months."),
        SetFilterInterval c => [(HeliosVariables.FilterInterval, Format(c.Months))],
        _ => throw Invalid($"Unsupported command {command.GetType().Name}."),
    };

    /// <summary>Variables a command can change, including everything <see cref="Verify"/> looks at.</summary>
    private static IReadOnlyList<string> ReadBackVariables(VentilationCommand command) => command switch
    {
        SetFanLevel or SetAutomaticMode =>
            [HeliosVariables.Mode, HeliosVariables.FanLevel, HeliosVariables.FanPercent, HeliosVariables.PartyActive, HeliosVariables.QuietActive],
        StartProgram or StopProgram =>
        [
            HeliosVariables.Mode, HeliosVariables.FanLevel, HeliosVariables.FanPercent,
            HeliosVariables.PartyActive, HeliosVariables.PartyRemaining, HeliosVariables.PartyDuration, HeliosVariables.PartyFanLevel,
            HeliosVariables.QuietActive, HeliosVariables.QuietRemaining, HeliosVariables.QuietDuration, HeliosVariables.QuietFanLevel,
        ],
        _ => [HeliosVariables.FilterRemaining, HeliosVariables.FilterInterval, HeliosVariables.Infos],
    };

    /// <summary>Compares the status read back with the command.</summary>
    /// <returns>Null when the unit shows the requested state, otherwise a code describing the deviation.</returns>
    private static string? Verify(VentilationCommand command, VentilationStatus status) => command switch
    {
        // A running program overrides the fan level, so the manual level only shows once the program ends.
        SetFanLevel when status.Party.Active || status.Quiet.Active =>
            status.Mode == OperatingMode.Manual ? null : "mode_not_accepted",
        SetFanLevel c => status.Mode != OperatingMode.Manual ? "mode_not_accepted"
            : status.FanLevel != c.Level ? "fan_level_not_accepted" : null,
        SetAutomaticMode => status.Mode == OperatingMode.Automatic ? null : "mode_not_accepted",
        StartProgram c => Program(status, c.Program).Active ? null : "program_not_started",
        StopProgram c => Program(status, c.Program).Active ? "program_still_running" : null,
        ConfirmFilterChange => status.Filter is { ChangeDue: false, RemainingDays: > 0 } ? null : "filter_change_still_due",
        SetFilterInterval c => status.Filter.IntervalMonths == c.Months ? null : "filter_interval_not_accepted",
        _ => null,
    };

    /// <summary>Selects the program state.</summary>
    private static TimedProgramState Program(VentilationStatus status, ProgramKind program) =>
        program == ProgramKind.Party ? status.Party : status.Quiet;

    /// <summary>Formats an integer for the unit.</summary>
    private static string Format(int value) => value.ToString(CultureInfo.InvariantCulture);

    /// <summary>Creates the exception for a command outside the unit's limits.</summary>
    private static HeliosException Invalid(string message) => new(HeliosErrorKind.InvalidCommand, message);
}
