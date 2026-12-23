using HelioBreeze.Contracts;
using HelioBreeze.Device;
using HelioBreeze.Device.Simulation;
using Microsoft.Extensions.Time.Testing;

namespace HelioBreeze.Device.Tests;

/// <summary>Tests <see cref="HeliosUnit"/> end to end through the real Modbus client against a simulated unit.</summary>
public sealed class HeliosUnitTests : IAsyncDisposable
{
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 15, 8, 0, 0, TimeSpan.Zero));
    private readonly FakeEasyControlsServer _server;
    private readonly HeliosUnit _unit;

    public HeliosUnitTests()
    {
        _server = new FakeEasyControlsServer(new SimulatedEasyControls(_time, new Dictionary<string, string>
        {
            [HeliosVariables.OutdoorAir] = "10.0", [HeliosVariables.SupplyAir] = "22.4", [HeliosVariables.ExtractAir] = "22.7",
            [HeliosVariables.Infos] = "1", [HeliosVariables.FilterRemaining] = "0", [HeliosVariables.Holiday] = "2",
            [HeliosVariables.Co2Sensors[2]] = "650",
        }));
        _unit = new HeliosUnit(new HeliosModbusClient("127.0.0.1", new HeliosConnectionOptions(_server.Port, RequestTimeout: TimeSpan.FromSeconds(2))), _time);
    }

    public ValueTask DisposeAsync() => _server.DisposeAsync();

    [Fact]
    public async Task ReadStatus_MapsUnitState()
    {
        var status = await _unit.ReadStatusAsync(CancellationToken.None);

        Assert.Equal(_time.GetUtcNow(), status.ReadAt);
        Assert.Equal((OperatingMode.Automatic, 2, 58.0), (status.Mode, status.FanLevel, status.FanPercent));
        Assert.Equal(new AirTemperatures(10.0, 22.4, 22.7, 7.2), status.Temperatures);
        Assert.Equal(98, status.HeatRecoveryEfficiency);
        Assert.Equal(new FanSpeeds(1375, 1402), status.Fans);
        Assert.Equal(new TimedProgramState(false, null, 60, 4), status.Party);
        Assert.Equal(HolidayMode.Constant, status.Holiday.Mode);
        Assert.Equal(new FilterState(0, 6, true), status.Filter);
        Assert.Equal(new BypassSettings(23, 13) { IsOpen = false }, status.Bypass);
        Assert.Equal([new SensorReading(SensorKind.Humidity, 1, 48, "%"), new SensorReading(SensorKind.Co2, 3, 650, "ppm")], status.Sensors);
        Assert.Equal("filter_change_due", Assert.Single(status.Alerts).Code);
    }

    [Theory]
    [InlineData("1", true)]
    [InlineData("-", null)]
    [InlineData("2", null)]
    public async Task ReadStatus_UsesOnlyKnownBypassFlagValues(string reading, bool? expected)
    {
        _server.Unit.Set("v02119", reading);

        var status = await _unit.ReadStatusAsync(CancellationToken.None);

        Assert.Equal(expected, status.Bypass.IsOpen);
        Assert.Empty(_server.Unit.Writes);
    }

    [Fact]
    public async Task ReadStatus_WhenBypassFlagIsUnsupported_StillReturnsOtherValues()
    {
        _server.UnsupportedVariable = "v02119";

        var status = await _unit.ReadStatusAsync(CancellationToken.None);

        Assert.Equal(new BypassSettings(23, 13), status.Bypass);
        Assert.Equal("filter_change_due", Assert.Single(status.Alerts).Code);
    }

    [Fact]
    public async Task ReadStatus_WhenRequiredVariableIsRejected_ReportsProtocolFailure()
    {
        _server.UnsupportedVariable = HeliosVariables.Mode;

        var ex = await Assert.ThrowsAsync<HeliosException>(() => _unit.ReadStatusAsync(CancellationToken.None));

        Assert.Equal(HeliosErrorKind.Protocol, ex.Kind);
    }

    [Theory]
    [InlineData("10.0", "22.4", "12.0", null)]
    [InlineData("25.0", "23.5", "22.0", 50.0)]
    public async Task ReadStatus_EfficiencyOnlyWhenTemperaturesDifferEnough(string outdoor, string supply, string extract, double? expected)
    {
        _server.Unit.Set(HeliosVariables.OutdoorAir, outdoor);
        _server.Unit.Set(HeliosVariables.SupplyAir, supply);
        _server.Unit.Set(HeliosVariables.ExtractAir, extract);

        Assert.Equal(expected, (await _unit.ReadStatusAsync(CancellationToken.None)).HeatRecoveryEfficiency);
    }

    [Fact]
    public async Task SetFanLevel_WritesManualModeThenLevel()
    {
        var outcome = await _unit.ExecuteAsync(new SetFanLevel(0), CancellationToken.None);

        Assert.Equal(["v00101=1", "v00102=0"], _server.Unit.Writes);
        Assert.Equal(CommandVerification.Confirmed, outcome.Verification);
        Assert.Equal((OperatingMode.Manual, 0), (outcome.Status!.Mode, outcome.Status.FanLevel));
    }

    [Fact]
    public async Task SetFanLevel_AfterStatusRead_ReadsBackOnlyAffectedVariables()
    {
        var before = await _unit.ReadStatusAsync(CancellationToken.None);
        var requestsBefore = _server.Requests;

        var outcome = await _unit.ExecuteAsync(new SetFanLevel(3), CancellationToken.None);

        // Two writes plus two requests per read-back variable, instead of two per status variable.
        Assert.Equal(2 + 2 * 5, _server.Requests - requestsBefore);
        Assert.Equal(CommandVerification.Confirmed, outcome.Verification);
        Assert.Equal((OperatingMode.Manual, 3), (outcome.Status!.Mode, outcome.Status.FanLevel));
        Assert.Equal(before.Temperatures, outcome.Status.Temperatures);
    }

    [Fact]
    public async Task SetFanLevel_ReportsLevelTheUnitDidNotAccept()
    {
        _server.Unit.MinimumFanLevel = 1;

        var outcome = await _unit.ExecuteAsync(new SetFanLevel(0), CancellationToken.None);

        Assert.Equal((CommandVerification.NotApplied, "fan_level_not_accepted", 1), (outcome.Verification, outcome.Detail, outcome.Status!.FanLevel));
    }

    public static TheoryData<VentilationCommand> OutOfRange() =>
    [
        new SetFanLevel(5), new SetFanLevel(-1), new StartProgram(ProgramKind.Party, 4), new StartProgram(ProgramKind.Quiet, 181),
        new SetFilterInterval(0), new SetFilterInterval(13),
    ];

    [Theory]
    [MemberData(nameof(OutOfRange))]
    public async Task Execute_RejectsOutOfRangeWithoutContactingUnit(VentilationCommand command)
    {
        var ex = await Assert.ThrowsAsync<HeliosException>(() => _unit.ExecuteAsync(command, CancellationToken.None));

        Assert.Equal(HeliosErrorKind.InvalidCommand, ex.Kind);
        Assert.Equal(0, _server.Requests);
    }

    [Fact]
    public async Task StartParty_StopsQuietThenWritesDurationAndStarts()
    {
        var outcome = await _unit.ExecuteAsync(new StartProgram(ProgramKind.Party, 30), CancellationToken.None);

        Assert.Equal(["v00099=0", "v00091=30", "v00094=1"], _server.Unit.Writes);
        Assert.Equal(new TimedProgramState(true, 30, 30, 4), outcome.Status!.Party);
    }

    [Fact]
    public async Task SetFanLevel_DuringProgramIsConfirmedOnceManual()
    {
        await _unit.ExecuteAsync(new StartProgram(ProgramKind.Party, 30), CancellationToken.None);

        Assert.Equal(CommandVerification.Confirmed, (await _unit.ExecuteAsync(new SetFanLevel(1), CancellationToken.None)).Verification);
    }

    [Theory]
    [InlineData(true, CommandVerification.Confirmed, null)]
    [InlineData(false, CommandVerification.NotApplied, "filter_change_still_due")]
    public async Task ConfirmFilterChange_VerifiesReminderCleared(bool unitResets, CommandVerification expected, string? detail)
    {
        _server.Unit.ResetRestartsFilterInterval = unitResets;

        var outcome = await _unit.ExecuteAsync(new ConfirmFilterChange(), CancellationToken.None);

        Assert.Equal(["v01034=1"], _server.Unit.Writes);
        Assert.Equal((expected, detail), (outcome.Verification, outcome.Detail));
    }

    [Fact]
    public async Task SetFilterInterval_WritesAndConfirms()
    {
        var outcome = await _unit.ExecuteAsync(new SetFilterInterval(12), CancellationToken.None);

        Assert.Equal(["v01032=12"], _server.Unit.Writes);
        Assert.Equal((CommandVerification.Confirmed, 12), (outcome.Verification, outcome.Status!.Filter.IntervalMonths));
    }

    [Fact]
    public async Task Execute_ConnectionLostMidwayIsUnconfirmed()
    {
        _server.DropConnectionOn = text => text == "v00102=3";

        var ex = await Assert.ThrowsAsync<HeliosException>(() => _unit.ExecuteAsync(new SetFanLevel(3), CancellationToken.None));

        Assert.Equal(HeliosErrorKind.WriteUnconfirmed, ex.Kind);
        Assert.Equal(["v00101=1"], _server.Unit.Writes);
    }

    [Fact]
    public async Task Execute_FailedReadBackIsUnverified()
    {
        _server.DropConnectionOn = text => text == HeliosVariables.Mode;

        var outcome = await _unit.ExecuteAsync(new SetAutomaticMode(), CancellationToken.None);

        Assert.Equal(new CommandOutcome(CommandVerification.Unverified, "readback_failed", null), outcome);
    }

    [Fact]
    public async Task Execute_UnreachableUnitSendsNothing()
    {
        await _server.DisposeAsync();

        var ex = await Assert.ThrowsAsync<HeliosException>(() => _unit.ExecuteAsync(new SetAutomaticMode(), CancellationToken.None));

        Assert.Equal(HeliosErrorKind.Unreachable, ex.Kind);
    }

    [Fact]
    public async Task SimulatedProgram_EndsWhenItsTimeIsUp()
    {
        await _unit.ExecuteAsync(new StartProgram(ProgramKind.Quiet, 15), CancellationToken.None);
        _time.Advance(TimeSpan.FromMinutes(10));
        Assert.Equal(5, (await _unit.ReadStatusAsync(CancellationToken.None)).Quiet.RemainingMinutes);

        _time.Advance(TimeSpan.FromMinutes(5));

        Assert.False((await _unit.ReadStatusAsync(CancellationToken.None)).Quiet.Active);
    }
}
