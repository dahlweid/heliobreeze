using System.Globalization;
using HelioBreeze.Contracts;
using HelioBreeze.UI.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace HelioBreeze.UI.Tests;

/// <summary>Tests the dashboard against a fake client, in German.</summary>
public sealed class DashboardTests : BunitContext
{
    private static readonly DateTimeOffset Now = new(2026, 12, 15, 9, 0, 0, TimeSpan.Zero);

    private readonly FakeClient _client = new();
    private readonly FakeTimeProvider _time = new(Now);

    public DashboardTests()
    {
        CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = new CultureInfo("de-DE");
        Services.AddSingleton<IVentilationClient>(_client);
        Services.AddSingleton<TimeProvider>(_time);
    }

    [Fact]
    public void ShowsTemperaturesFansLevelAndFilter()
    {
        _client.State = Online(Status());

        var page = Render<VentilationDashboard>();

        Assert.Contains("4,6 °C", page.Markup);
        Assert.Contains("21,9 °C", page.Markup);
        Assert.Contains("1.375 U/min", page.Markup);
        Assert.Contains("88 %", page.Markup);
        Assert.Equal("Stufe 2", page.Find(".level-now b").TextContent);
        Assert.Equal("99", page.Find(".filtergauge .days").TextContent);
        Assert.Contains("Verbunden", page.Find(".statusbar").TextContent);
    }

    [Fact]
    public void AirflowLab_PairsReadingsWithTheirArrows_AndMovesUnitDetailsOffOverview()
    {
        _client.State = Online(Status() with { Alerts = [new UnitAlert(AlertSeverity.Warning, "filter_change_due", "Filter")] });

        var page = Render<VentilationDashboard>(parameters => parameters.Add(p => p.AirflowLab, true));

        Assert.Equal("KWL EC 500W R", page.Find("h1").TextContent);
        Assert.Equal(["Außenluft", "Zuluft", "Fortluft", "Abluft"], page.FindAll(".lab-port .lab-label").Select(e => e.TextContent));
        Assert.Equal(["4,6 °C", "19,8 °C", "7,2 °C", "21,9 °C"], page.FindAll(".lab-port .lab-value").Select(e => e.TextContent));
        Assert.Equal(["23", "23", "173", "173"], page.FindAll(".lab-port .lab-value").Select(e => e.GetAttribute("y")));
        Assert.Equal(["1.402 U/min", "1.375 U/min"], page.FindAll(".lab-fan strong").Select(e => e.TextContent));
        Assert.Equal(["88 %", "48 %"], page.FindAll(".lab-readings dd").Select(e => e.TextContent));
        Assert.Empty(page.FindAll(".alerts, .bypass-panel, .sensors-panel, .holiday-panel"));
        Assert.DoesNotContain("2.27", page.Find("h1").TextContent);
    }

    [Fact]
    public void AirflowLab_LinksToControlsAndConfirmsFilterChangeOnlyThere()
    {
        var alerts = new[] { new UnitAlert(AlertSeverity.Error, "error_10", "Fault"), new UnitAlert(AlertSeverity.Warning, "filter_change_due", "Filter") };
        _client.State = Online(Status() with { Alerts = alerts });
        var page = Render<VentilationDashboard>(parameters => parameters.Add(p => p.AirflowLab, true));
        Assert.Empty(page.FindAll(".lab-filter-due, .alerts"));
        Assert.DoesNotContain("Gerätefehler", page.Markup);

        _client.Push(Online(Status() with { Filter = new FilterState(0, 6, ChangeDue: true), Alerts = alerts }));
        Assert.NotNull(page.Find(".lab-filter-due + .lab-flow"));
        Assert.DoesNotContain("Gerätefehler", page.Markup);

        Assert.Equal("control", page.Find(".lab-overview .lab-filter-due").GetAttribute("href"));
        Assert.Empty(page.FindAll(".lab-overview .lab-controls, .lab-control-page .lab-flow"));
        Assert.Single(page.FindAll(".lab-control-page .lab-filter"));
        page.Find(".lab-filter button").Click();
        page.Find(".lab-filter .btn:not(.primary)").Click();
        Assert.Empty(_client.Commands);
        page.Find(".lab-filter button").Click();
        page.Find(".lab-filter .btn.primary").Click();
        Assert.Equal(new ConfirmFilterChange(), Assert.Single(_client.Commands));

        page.Render(parameters => parameters.Add(p => p.Live, false));
        Assert.True(page.Find(".lab-filter button").HasAttribute("disabled"));
    }

    [Fact]
    public void AirflowLab_DisconnectKeepsReadingsAndDisablesCommands_ThenResumes()
    {
        _client.State = Online(Status());
        var page = Render<VentilationDashboard>(parameters => parameters.Add(p => p.AirflowLab, true));
        Assert.Equal(4, page.FindAll(".lab-particle").Count);
        Assert.Empty(page.FindAll(".lab-flow-notice"));

        page.Render(parameters => parameters.Add(p => p.Live, false));

        Assert.Equal("Verbindung unterbrochen", page.Find(".lab-flow.is-stale .lab-flow-notice").TextContent);
        Assert.Contains("4,6 °C", page.Find(".lab-flow.is-stale").TextContent);
        Assert.Empty(page.FindAll(".lab-particle, .lab-spin"));
        Assert.Empty(page.FindAll(".lab-controls :is(button, select):not([disabled])"));

        page.Render(parameters => parameters.Add(p => p.Live, true));
        page.FindAll(".seg")[3].Click();
        Assert.Equal(new SetFanLevel(3), Assert.Single(_client.Commands));
    }

    [Fact]
    public void AirflowLab_DoesNotAnimateStoppedFans()
    {
        _client.State = Online(Status() with { Fans = new FanSpeeds(0, 0), FanLevel = 0 });

        var page = Render<VentilationDashboard>(parameters => parameters.Add(p => p.AirflowLab, true));

        Assert.Empty(page.FindAll(".lab-particle, .lab-spin"));
        Assert.Equal(["0 U/min", "0 U/min"], page.FindAll(".lab-fan strong").Select(e => e.TextContent));
    }

    [Fact]
    public void Details_ShowBypassThresholdsAndHumidityVisual_WithIdentityOnlyInTitle()
    {
        _client.State = Online(Status());

        var page = Render<VentilationDashboard>();

        Assert.Contains("KWL EC 500W R", page.Find(".dashboard-title").TextContent);
        Assert.Contains("Software 2.27", page.Find(".dashboard-title").TextContent);
        Assert.DoesNotContain("192.168.1.50", page.Markup);
        Assert.Single(page.FindAll("h1"));
        Assert.Contains("23 °C", page.Find(".bypass-thresholds").TextContent);
        Assert.Contains("13 °C", page.Find(".bypass-thresholds").TextContent);
        Assert.Equal("48", page.Find(".humidity-meter").GetAttribute("value"));
        Assert.Contains("48 %", page.Find(".sensor-value").TextContent);
        Assert.Contains("aus", page.Find(".holiday-panel").TextContent);
    }

    [Theory]
    [InlineData(true, "Offen", "is-open")]
    [InlineData(false, "Geschlossen", "is-closed")]
    [InlineData(null, "Klappenstellung nicht verfügbar", null)]
    public void BypassDiagram_HighlightsOnlyTheReportedAirRoute(bool? isOpen, string label, string? routeClass)
    {
        var status = Status();
        _client.State = Online(status with { Bypass = status.Bypass with { IsOpen = isOpen } });

        var page = Render<VentilationDashboard>();

        Assert.Equal(label, page.Find(".bypass-panel .pill").TextContent.Trim());
        var routes = page.FindAll(".bypass-diagram.is-open, .bypass-diagram.is-closed");
        if (routeClass is null)
            Assert.Empty(routes);
        else
            Assert.Contains(routeClass, Assert.Single(routes).ClassList);
    }

    [Fact]
    public void Details_WithoutSensorsOrThresholds_ShowMissingValues()
    {
        _client.State = Online(Status() with { Sensors = [], Bypass = new BypassSettings(null, null) });

        var page = Render<VentilationDashboard>();

        Assert.Contains("Keine externen Sensoren", page.Find(".sensors-panel").TextContent);
        Assert.Empty(page.FindAll(".humidity-meter"));
        Assert.All(page.FindAll(".bypass-thresholds b"), value => Assert.Equal(Format.Missing, value.TextContent));
    }

    [Fact]
    public void Details_ShowMultipleSensors_AndUseInvariantHumidityMeterValues()
    {
        _client.State = Online(Status() with
        {
            Sensors =
            [
                new SensorReading(SensorKind.Humidity, 1, 48.5, "%"),
                new SensorReading(SensorKind.Humidity, 2, 55, "%"),
                new SensorReading(SensorKind.Co2, 1, 800, "ppm"),
            ],
        });

        var page = Render<VentilationDashboard>();

        Assert.Equal(3, page.FindAll(".sensor-reading").Count);
        Assert.Equal(["48.5", "55"], page.FindAll(".humidity-meter").Select(meter => meter.GetAttribute("value")));
        Assert.Contains("800 ppm", page.Find(".sensors-panel").TextContent);
    }

    [Fact]
    public void WithoutUnit_ShowsSetup()
    {
        _client.State = new ControllerState(ConnectionState.NotConfigured, null, null, null, 60, false, true);

        var page = Render<VentilationDashboard>();

        Assert.NotNull(page.Find(".unit-setup"));
    }

    [Fact]
    public void FanLevelButton_SendsLevel_AndReportsOutcome()
    {
        _client.State = Online(Status());

        var page = Render<VentilationDashboard>();
        page.FindAll(".seg")[3].Click();

        Assert.Equal(new SetFanLevel(3), Assert.Single(_client.Commands));
        page.WaitForAssertion(() => Assert.Contains("Übernommen", page.Find(".notice").TextContent));
    }

    [Fact]
    public void TimedPrograms_WebCardsKeepTheirDurationsIndependent()
    {
        _client.State = Online(Status());

        var page = Render<VentilationDashboard>();
        var party = page.Find(".grid2 > .panel.program[aria-label='Party']");
        var quiet = page.Find(".grid2 > .panel.program[aria-label='Ruhe']");
        party.QuerySelector(".btn.primary")!.Click();
        page.WaitForAssertion(() => Assert.Single(_client.Commands));
        party.QuerySelectorAll(".chip")[1].Click();
        quiet.QuerySelector(".btn.primary")!.Click();
        page.WaitForAssertion(() => Assert.Equal(2, _client.Commands.Count));
        party.QuerySelector(".btn.primary")!.Click();

        page.WaitForAssertion(() => Assert.Equal(
            [new StartProgram(ProgramKind.Party, 180), new StartProgram(ProgramKind.Quiet, 180), new StartProgram(ProgramKind.Party, 30)], _client.Commands));
    }

    [Fact]
    public void FilterChange_NeedsConfirmation()
    {
        _client.State = Online(Status());

        var page = Render<VentilationDashboard>();
        page.Find(".filter-confirm .btn").Click();
        Assert.Empty(_client.Commands);
        page.Find(".filter-confirm .btn.primary").Click();

        page.WaitForAssertion(() => Assert.Equal(new ConfirmFilterChange(), Assert.Single(_client.Commands)));
    }

    [Fact]
    public void FailedCommand_ShowsTranslatedError()
    {
        _client.State = Online(Status());
        _client.Failure = new VentilationClientException("unreachable", "The ventilation unit is unreachable.");

        var page = Render<VentilationDashboard>();
        page.Find(".seg.auto").Click();

        page.WaitForAssertion(() => Assert.Contains("nicht erreichbar", page.Find(".notice").TextContent));
    }

    [Fact]
    public void OfflineServer_ShowsLastErrorAndStaleData()
    {
        var error = new ControllerError("Timeout", "The unit did not answer.", Now);
        _client.State = Online(Status()) with { Connection = ConnectionState.Offline, LastError = error };

        var page = Render<VentilationDashboard>();

        Assert.Contains("antwortet nicht", page.Find(".hint.error").TextContent);
        Assert.Contains("Daten veraltet", page.Find(".statusbar").TextContent);
    }

    [Fact]
    public void PushedState_UpdatesThePage()
    {
        _client.State = Online(Status());
        var page = Render<VentilationDashboard>();

        _client.Push(Online(Status() with { FanLevel = 4 }));

        page.WaitForAssertion(() => Assert.Equal("Stufe 4", page.Find(".level-now b").TextContent));
    }

    [Fact]
    public async Task StatePushedFromAnotherCulture_KeepsThePageLanguage()
    {
        _client.State = Online(Status());
        var page = Render<VentilationDashboard>();

        // The polling worker raises updates with the container's invariant culture.
        await Task.Run(() =>
        {
            CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;
            _client.Push(Online(Status() with { FanLevel = 4 }));
        });

        page.WaitForAssertion(() => Assert.Equal("Stufe 4", page.Find(".level-now b").TextContent));
        Assert.Contains("4,6 °C", page.Markup);
    }

    [Fact]
    public void Setup_UsesFoundUnit()
    {
        _client.State = new ControllerState(ConnectionState.NotConfigured, null, null, null, 60, false, true);
        _client.Found = [new UnitIdentity("192.168.1.50", "KWL EC 500W R", "2.27")];

        var page = Render<UnitSetup>();
        page.Find(".btn").Click();
        page.WaitForAssertion(() => page.Find("table.found .btn").Click());

        page.WaitForAssertion(() => Assert.Contains("192.168.1.50", page.Find(".hint.success").TextContent));
        Assert.Equal(["192.168.1.50"], _client.Configured);
    }

    [Fact]
    public void Setup_ExplainsWhyNoUnitCanBeSelectedInSimulatorMode()
    {
        _client.State = Online(Status()) with { Simulated = true, UnitConfigurable = false };

        var page = Render<UnitSetup>();

        Assert.Contains("simulierte Lüftungsanlage", page.Find(".hint").TextContent);
        Assert.Empty(page.FindAll(".btn"));
    }

    [Fact]
    public void TodaySchedule_WebShowsTheRingAndMarksTheTimeEvenInAGap()
    {
        _client.State = Online(Status() with { Mode = OperatingMode.Manual });
        ScheduleInterval[] tuesday = [
            new("13:00", "23:59", 2), new("00:00", "05:30", 0), new("05:30", "09:00", 2), new("09:30", "13:00", 1)
        ];
        _client.Schedule = new WeeklySchedule(3, Now, [new ScheduleDay(1, [new("00:00", "23:59", 4)]), new ScheduleDay(2, tuesday)]);

        var page = Render<VentilationDashboard>();

        var card = page.Find(".today-schedule.panel");
        Assert.Equal("Benutzerdefiniert 1", card.QuerySelector("b")?.TextContent);
        Assert.Equal("Gilt nur im Automatikbetrieb.", card.QuerySelector(".schedule-badge")?.GetAttribute("title"));
        Assert.Equal(4, card.QuerySelectorAll(".schedulering circle.slot").Length);
        Assert.Equal(Format.Missing, page.Find(".schedulering .level").TextContent);
        Assert.Contains("Jetzt: 09:00", page.Find(".schedulering desc").TextContent);
        Assert.Contains("13:00–24:00, Stufe 2", page.Find(".schedulering desc").TextContent);
        var markerX = page.Find(".schedulering circle.now").GetAttribute("cx");
        Assert.Equal("102.77", markerX);

        _time.Advance(TimeSpan.FromMinutes(1));

        page.WaitForAssertion(() =>
        {
            Assert.Contains("Jetzt: 09:01", page.Find(".schedulering desc").TextContent);
            Assert.NotEqual(markerX, page.Find(".schedulering circle.now").GetAttribute("cx"));
        });
    }

    [Fact]
    public void TodaySchedule_AppKeepsTheRingAndMarksTheCurrentInterval()
    {
        _client.State = Online(Status());
        ScheduleInterval[] tuesday = [new("00:00", "05:30", 0), new("05:30", "09:00", 2), new("09:00", "13:00", 1), new("13:00", "23:59", 2)];
        _client.Schedule = new WeeklySchedule(3, Now, [new ScheduleDay(1, [new("00:00", "23:59", 4)]), new ScheduleDay(2, tuesday)]);

        var page = Render<VentilationDashboard>(parameters => parameters.Add(p => p.AirflowLab, true));

        var card = Assert.Single(page.FindAll(".lab-overview .today-schedule"));
        Assert.Contains("lab-schedule", card.ClassList);
        Assert.Empty(page.FindAll(".schedule-timeline, .slots, .schedule-badge"));
        Assert.Equal("Benutzerdefiniert 1", page.Find(".today-schedule b").TextContent);
        Assert.Equal(["3", "9", "5.5", "9"], page.FindAll(".schedulering circle.slot").Select(c => c.GetAttribute("stroke-width")));
        Assert.Equal("1", page.Find(".schedulering .level").TextContent);
        Assert.Contains("bis 13:00 Uhr", page.Find(".schedulering svg").TextContent);
        Assert.Equal(["05:30", "09:00", "13:00"], page.FindAll(".schedulering .switch text").Select(t => t.TextContent));
        Assert.Contains("09:00–13:00, Stufe 1", page.Find(".schedulering desc").TextContent);
        Assert.Equal(["Aus", "1", "2", "3 unused", "4 unused"],
            page.FindAll(".schedulering .legend li").Select(li => li.ClassList.Contains("unused") ? $"{li.TextContent} unused" : li.TextContent));
        Assert.Empty(page.FindAll(".today-schedule p"));
    }

    [Fact]
    public void TodaySchedule_AppLabelsOnlySwitchTimesWithRoomAndBadgesManualMode()
    {
        _client.State = Online(Status() with { Mode = OperatingMode.Manual });
        ScheduleInterval[] tuesday = [new("06:00", "06:30", 3), new("06:30", "22:00", 1), new("22:00", "23:00", 2)];
        _client.Schedule = new WeeklySchedule(0, Now, [new ScheduleDay(2, tuesday)]);

        var page = Render<VentilationDashboard>(parameters => parameters.Add(p => p.AirflowLab, true));

        Assert.Equal(4, page.FindAll(".schedulering .switch line").Count);
        Assert.Equal(["06:00", "22:00"], page.FindAll(".schedulering .switch text").Select(t => t.TextContent));
        var badge = page.Find(".lab-schedule .schedule-badge");
        Assert.Equal("nur Automatik", badge.TextContent);
        Assert.Equal("Gilt nur im Automatikbetrieb.", badge.GetAttribute("title"));
    }

    [Fact]
    public void TodaySchedule_IsHiddenWithoutProgram_AndNotesManualMode()
    {
        _client.State = Online(Status());
        var page = Render<VentilationDashboard>();
        Assert.Empty(page.FindAll(".today-schedule"));

        _client.Schedule = new WeeklySchedule(5, Now, []);
        _client.State = Online(Status() with { Mode = OperatingMode.Manual });
        page = Render<VentilationDashboard>();
        Assert.Equal("Aus", page.Find(".today-schedule b").TextContent);
        Assert.Equal("nur Automatik", page.Find(".today-schedule .schedule-badge").TextContent);
        Assert.Contains("Heute keine Schaltzeiten", page.Find(".today-schedule").TextContent);
        Assert.Empty(page.FindAll(".schedulering circle.slot"));
        Assert.Single(page.FindAll(".schedulering circle.now"));
    }

    private static ControllerState Online(VentilationStatus status) =>
        new(ConnectionState.Online, new UnitIdentity("192.168.1.50", "KWL EC 500W R", "2.27"), status, null, 60, false, true);

    private static VentilationStatus Status() => new(
        Now,
        OperatingMode.Automatic,
        2,
        58,
        new AirTemperatures(4.6, 19.8, 21.9, 7.2),
        88,
        new FanSpeeds(1375, 1402),
        new TimedProgramState(false, null, 60, 4),
        new TimedProgramState(false, null, 60, 1),
        new HolidayState(HolidayMode.Off, 1, "01.01.2026", "01.01.2026", 3, 30),
        new FilterState(99.4, 6, false),
        new BypassSettings(23, 13),
        [new SensorReading(SensorKind.Humidity, 1, 48, "%")],
        []);

    /// <summary>Records commands and answers them as confirmed, or fails when <see cref="Failure"/> is set.</summary>
    private sealed class FakeClient : IVentilationClient
    {
        public ControllerState? State { get; set; }

        public List<VentilationCommand> Commands { get; } = [];

        public VentilationClientException? Failure { get; set; }

        public event Action<ControllerState>? StateChanged;

        public void Push(ControllerState state)
        {
            State = state;
            StateChanged?.Invoke(state);
        }

        public Task<CommandOutcome> ExecuteAsync(VentilationCommand command, CancellationToken cancellationToken = default)
        {
            Commands.Add(command);
            return Failure is { } failure
                ? Task.FromException<CommandOutcome>(failure)
                : Task.FromResult(new CommandOutcome(CommandVerification.Confirmed, null, State?.Status));
        }

        public Task<IReadOnlyList<UnitIdentity>> DiscoverAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(Found);

        public IReadOnlyList<UnitIdentity> Found { get; set; } = [];

        public List<string> Configured { get; } = [];

        public Task<UnitIdentity> ConfigureUnitAsync(string host, CancellationToken cancellationToken = default)
        {
            Configured.Add(host);
            return Task.FromResult(new UnitIdentity(host, "KWL EC 500W R", "2.27"));
        }

        public WeeklySchedule? Schedule { get; set; }

        public Task<WeeklySchedule?> GetScheduleAsync(CancellationToken cancellationToken = default) => Task.FromResult(Schedule);
    }
}
