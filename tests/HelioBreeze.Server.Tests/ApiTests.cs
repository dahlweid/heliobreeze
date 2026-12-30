using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using HelioBreeze.Contracts;
using HelioBreeze.Device.Simulation;
using HelioBreeze.Device.Tests;
using HelioBreeze.Server.Hosting;
using HelioBreeze.Server.Pairing;
using HelioBreeze.Server.Unit;
using HelioBreeze.UI;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;

namespace HelioBreeze.Server.Tests;

/// <summary>Server with a temporary data directory and a fake clock; the simulator unless settings say otherwise.</summary>
internal sealed class ServerFactory(Dictionary<string, string?>? settings = null, string? dataDirectory = null) : WebApplicationFactory<Program>
{
    public string DataDirectory { get; } = dataDirectory ?? Directory.CreateTempSubdirectory("heliobreeze-server-tests").FullName;

    public FakeTimeProvider Time { get; } = new(new DateTimeOffset(2026, 12, 15, 8, 0, 0, TimeSpan.Zero));

    public PairingService Pairing => Services.GetRequiredService<PairingService>();

    /// <summary>Pairs a device and returns a client sending its token.</summary>
    public async Task<HttpClient> PairedClientAsync()
    {
        var client = CreateClient();
        var response = await client.PostAsJsonAsync("/api/v1/pairing", new PairingRequest(Pairing.CreateInvitation().Code, "Test phone"));
        response.EnsureSuccessStatusCode();
        var paired = (await response.Content.ReadFromJsonAsync<PairingResponse>(ContractJson.Options))!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", paired.Token);
        return client;
    }

    /// <summary>Polls the state until it matches.</summary>
    public static async Task<ControllerState> WaitForStateAsync(HttpClient client, Func<ControllerState, bool> predicate)
    {
        var deadline = DateTime.UtcNow.AddSeconds(15);
        while (true)
        {
            var state = (await client.GetFromJsonAsync<ControllerState>("/api/v1/state", ContractJson.Options))!;
            if (predicate(state) || DateTime.UtcNow > deadline)
                return state;
            await Task.Delay(50);
        }
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("Controller:DataDirectory", DataDirectory);
        builder.UseSetting("Controller:Simulator", "true");
        builder.UseSetting("Controller:PublicUrl", "https://heliobreeze.example.com");
        foreach (var (key, value) in settings ?? [])
            builder.UseSetting(key, value);
        builder.ConfigureTestServices(services => services.Replace(ServiceDescriptor.Singleton<TimeProvider>(Time)));
    }
}

public sealed class ApiTests : IAsyncDisposable
{
    private readonly List<ServerFactory> _factories = [];

    public async ValueTask DisposeAsync()
    {
        foreach (var factory in _factories)
            await factory.DisposeAsync();
        foreach (var directory in _factories.Select(f => f.DataDirectory).Distinct())
            Directory.Delete(directory, recursive: true);
    }

    [Fact]
    public async Task Api_RequiresDeviceToken()
    {
        var client = Factory().CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/state")).StatusCode);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "guessed");
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/state")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/schedule")).StatusCode);
    }

    [Fact]
    public async Task Schedule_IsOptIn()
    {
        var client = await Factory().PairedClientAsync();

        await AssertProblemAsync(await client.GetAsync("/api/v1/schedule"), 409, "schedule_not_configured");
    }

    [Fact]
    public async Task Schedule_PasswordFromWebUiIsStoredOnlyWhenTheUnitAcceptsIt()
    {
        var logins = 0;
        await using var web = await StartScheduleWebAsync(async context =>
        {
            using var body = new StreamReader(context.Request.Body);
            var content = await body.ReadToEndAsync();
            if (context.Request.Path == "/info.htm")
            {
                logins++;
                return content == "v00402=right" ? Results.Ok() : Results.StatusCode(403);
            }
            return Results.Text("<R><ID>v00901</ID><VA>5</VA></R>", "application/xml");
        });
        var factory = Factory(ScheduleSettings(web));
        using var client = await factory.PairedClientAsync();
        var schedule = factory.Services.GetRequiredService<WeeklyScheduleCache>();
        var file = Path.Combine(factory.DataDirectory, "schedule.json");
        await AssertProblemAsync(await client.GetAsync("/api/v1/schedule"), 409, "schedule_not_configured");

        var rejected = await Assert.ThrowsAsync<ControllerException>(() => schedule.SavePasswordAsync("wrong", CancellationToken.None));
        Assert.Equal(ControllerException.ScheduleLoginFailed, rejected.Code);
        Assert.False(File.Exists(file));

        factory.Time.Advance(TimeSpan.FromMinutes(1));
        var saved = await schedule.SavePasswordAsync("right", CancellationToken.None);
        var served = await client.GetFromJsonAsync<WeeklySchedule>("/api/v1/schedule", ContractJson.Options);

        Assert.Equal((5, 0), (saved.Profile, saved.Days.Count));
        Assert.Equal(saved.ReadAt, served!.ReadAt);
        Assert.Equal(2, logins);
        Assert.True(Factory(ScheduleSettings(web), factory.DataDirectory).Services.GetRequiredService<WeeklyScheduleCache>().HasPassword);
    }

    [Fact]
    public async Task Schedule_WarmsAndRefreshesOnlyOnDemandAfterExpiry()
    {
        var xmlPaths = new List<string>();
        var logins = 0;
        var initialWeek = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var web = await StartScheduleWebAsync(async context =>
        {
            var path = context.Request.Path.Value!;
            using var body = new StreamReader(context.Request.Body);
            if (path == "/info.htm")
            {
                Assert.Equal("v00402=test+%26+value", await body.ReadToEndAsync());
                logins++;
                return Results.Ok();
            }
            Assert.Equal($"xml={path}", await body.ReadToEndAsync());
            xmlPaths.Add(path);
            if (path == "/data/werte937.xml")
                initialWeek.TrySetResult();
            if (path == "/data/werte9.xml")
                return Results.Text("<R><ID>v00901</ID><VA>3</VA></R>", "application/xml");
            var day = path[^5] - '0';
            var fields = Enumerable.Range(0, 10).SelectMany(i => new[]
            {
                $"<ID>v0093{i}</ID><VA>{(i == 1 ? 2 : 0)}</VA>",
                $"<ID>v0094{i}</ID><VA>{(i == 1 ? "05:30" : "00:00")}</VA>",
                $"<ID>v0095{i}</ID><VA>{(i == 0 ? $"0{day}:00" : i == 1 ? "09:00" : "00:00")}</VA>",
            });
            return Results.Text($"<R>{string.Concat(fields)}</R>", "application/xml");
        });
        var factory = StoredPasswordFactory(web);
        using var client = await factory.PairedClientAsync();
        await initialWeek.Task.WaitAsync(TimeSpan.FromSeconds(10));

        var first = await client.GetFromJsonAsync<WeeklySchedule>("/api/v1/schedule", ContractJson.Options);
        Assert.NotNull(first);
        Assert.Equal(3, first.Profile);
        Assert.Equal(Enumerable.Range(1, 7), first.Days.Select(d => d.Weekday));
        Assert.Equal(new ScheduleInterval("00:00", "07:00", 0), first.Days[6].Intervals[0]);
        Assert.Equal(new ScheduleInterval("05:30", "09:00", 2), first.Days[6].Intervals[1]);
        Assert.All(first.Days, day => Assert.Equal(2, day.Intervals.Count));

        factory.Time.Advance(TimeSpan.FromMinutes(14));
        using var cached = await client.GetAsync("/api/v1/schedule");
        Assert.True(cached.Headers.CacheControl?.NoStore);
        Assert.Equal(first.ReadAt, (await cached.Content.ReadFromJsonAsync<WeeklySchedule>())!.ReadAt);
        Assert.Equal(1, logins);
        Assert.Equal(new[] { "/data/werte9.xml" }.Concat(Enumerable.Range(1, 7).Select(d => $"/data/werte93{d}.xml")), xmlPaths);

        factory.Time.Advance(TimeSpan.FromMinutes(1));
        var refreshed = await Task.WhenAll(Enumerable.Range(0, 2)
            .Select(_ => client.GetFromJsonAsync<WeeklySchedule>("/api/v1/schedule", ContractJson.Options)));
        Assert.All(refreshed, week => Assert.Equal(first.ReadAt.AddMinutes(15), week!.ReadAt));
        Assert.Equal(2, logins);
        Assert.Equal(16, xmlPaths.Count);
    }

    [Fact]
    public async Task Schedule_RejectedLoginIsNotRetried()
    {
        var logins = 0;
        await using var web = await StartScheduleWebAsync(context =>
        {
            Assert.Equal("/info.htm", context.Request.Path.Value);
            logins++;
            return Task.FromResult(Results.StatusCode(403));
        });
        var factory = StoredPasswordFactory(web);
        using var client = await factory.PairedClientAsync();

        await AssertProblemAsync(await client.GetAsync("/api/v1/schedule"), 502, "schedule_login_failed");
        factory.Time.Advance(TimeSpan.FromHours(1));
        await AssertProblemAsync(await client.GetAsync("/api/v1/schedule"), 502, "schedule_login_failed");
        Assert.Equal(1, logins);
    }

    private static async Task<WebApplication> StartScheduleWebAsync(Func<HttpContext, Task<IResult>> post)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        var app = builder.Build();
        app.MapGet("/", (HttpContext context) =>
        {
            context.Response.Headers.Server = "easyControls Webserver";
            return Results.Ok();
        });
        app.MapPost("/{**path}", post);
        await app.StartAsync();
        return app;
    }

    private static Dictionary<string, string?> ScheduleSettings(WebApplication web) => new()
    {
        ["Controller:Simulator"] = "false",
        ["Controller:UnitHost"] = "127.0.0.1",
        ["Controller:ModbusPort"] = "1",
        ["Controller:UnitWebPort"] = new Uri(web.Urls.Single()).Port.ToString(),
    };

    /// <summary>A server whose data directory already holds the password entered in the web UI.</summary>
    private ServerFactory StoredPasswordFactory(WebApplication web)
    {
        var factory = Factory(ScheduleSettings(web));
        File.WriteAllText(Path.Combine(factory.DataDirectory, "schedule.json"), """{"password": "test & value"}""");
        return factory;
    }

    [Fact]
    public async Task Pairing_TokenWorksUntilDeviceUnpairs()
    {
        var factory = Factory();
        var client = await factory.PairedClientAsync();

        var state = await ServerFactory.WaitForStateAsync(client, s => s.Connection == ConnectionState.Online);
        Assert.Equal((true, "KWL EC 500W R", 2), (state.Simulated, state.Unit!.Article, state.Status!.FanLevel));

        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync("/api/v1/pairing")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/state")).StatusCode);
        Assert.Empty(factory.Pairing.Devices);
    }

    [Fact]
    public async Task Pairing_StoresOnlyTokenHash()
    {
        var factory = Factory();
        var client = await factory.PairedClientAsync();
        var token = client.DefaultRequestHeaders.Authorization!.Parameter!;

        var stored = await File.ReadAllTextAsync(Path.Combine(factory.DataDirectory, "devices.json"));

        Assert.Contains("Test phone", stored);
        Assert.DoesNotContain(token, stored);
    }

    [Fact]
    public async Task Pairing_CodeIsOneTimeAndExpires()
    {
        var factory = Factory();
        var client = factory.CreateClient();
        var used = factory.Pairing.CreateInvitation();
        (await client.PostAsJsonAsync("/api/v1/pairing", new PairingRequest(used.Code.ToLowerInvariant(), "A"))).EnsureSuccessStatusCode();
        var expired = factory.Pairing.CreateInvitation();
        factory.Time.Advance(TimeSpan.FromMinutes(11));

        await AssertProblemAsync(await client.PostAsJsonAsync("/api/v1/pairing", new PairingRequest(used.Code, "B")), 400, "invalid_code");
        await AssertProblemAsync(await client.PostAsJsonAsync("/api/v1/pairing", new PairingRequest(expired.Code, "B")), 400, "invalid_code");
    }

    [Fact]
    public void Pairing_InvitationLinkPointsToPublicUrl()
    {
        var invitation = Factory().Pairing.CreateInvitation();

        Assert.StartsWith("heliobreeze://pair?", invitation.Link!.ToString());
        Assert.True(PairingLink.TryParse(invitation.Link!.ToString(), out var link));
        Assert.Equal((new Uri("https://heliobreeze.example.com"), invitation.Code), (link!.Server, link.Code));
    }

    [Fact]
    public async Task Pairing_LimitsNumberOfDevices()
    {
        var factory = Factory(new() { ["Controller:MaxPairedDevices"] = "1" });
        await factory.PairedClientAsync();

        var response = await factory.CreateClient().PostAsJsonAsync("/api/v1/pairing", new PairingRequest(factory.Pairing.CreateInvitation().Code, "Second"));

        await AssertProblemAsync(response, 409, "too_many_devices");
    }

    [Fact]
    public async Task Command_ReturnsOutcomeAndPushesStateToHub()
    {
        var factory = Factory();
        var client = await factory.PairedClientAsync();
        await ServerFactory.WaitForStateAsync(client, s => s.Connection == ConnectionState.Online);
        var received = new List<ControllerState>();
        var levelThree = new TaskCompletionSource();
        await using var hub = new HubConnectionBuilder()
            .WithUrl(new Uri(factory.Server.BaseAddress, "/api/v1/hub"), o =>
            {
                o.HttpMessageHandlerFactory = _ => factory.Server.CreateHandler();
                o.Transports = Microsoft.AspNetCore.Http.Connections.HttpTransportType.LongPolling;
                o.AccessTokenProvider = () => Task.FromResult(client.DefaultRequestHeaders.Authorization!.Parameter);
            })
            .AddJsonProtocol(o => ContractJson.Configure(o.PayloadSerializerOptions))
            .Build();
        hub.On<ControllerState>("state", s =>
        {
            lock (received)
                received.Add(s);
            if (s.Status?.FanLevel == 3)
                levelThree.TrySetResult();
        });
        await hub.StartAsync();

        var response = await client.PostAsJsonAsync("/api/v1/commands/fan-level", new FanLevelRequest(3));

        var outcome = (await response.Content.ReadFromJsonAsync<CommandOutcome>(ContractJson.Options))!;
        Assert.Equal((CommandVerification.Confirmed, OperatingMode.Manual, 3), (outcome.Verification, outcome.Status!.Mode, outcome.Status.FanLevel));
        await levelThree.Task.WaitAsync(TimeSpan.FromSeconds(10));
        lock (received)
            Assert.Equal(2, received[0].Status!.FanLevel);
    }

    [Theory]
    [InlineData("/api/v1/commands/fan-level", """{"level":5}""")]
    [InlineData("/api/v1/commands/programs/party/start", """{"durationMinutes":181}""")]
    [InlineData("/api/v1/commands/programs/holiday/start", """{"durationMinutes":30}""")]
    [InlineData("/api/v1/commands/filter/interval", """{"months":0}""")]
    public async Task Command_OutsideLimitsIsRejected(string path, string body)
    {
        var client = await Factory().PairedClientAsync();

        var response = await client.PostAsync(path, new StringContent(body, MediaTypeHeaderValue.Parse("application/json")));

        await AssertProblemAsync(response, 400, "invalid_command");
    }

    [Fact]
    public async Task Unit_ConfiguredOnceAndKeptAcrossRestarts()
    {
        await using var modbus = new FakeEasyControlsServer(new SimulatedEasyControls(TimeProvider.System));
        var settings = new Dictionary<string, string?> { ["Controller:Simulator"] = "false", ["Controller:ModbusPort"] = modbus.Port.ToString() };
        var factory = Factory(settings);
        var client = await factory.PairedClientAsync();
        Assert.Equal(ConnectionState.NotConfigured, (await ServerFactory.WaitForStateAsync(client, _ => true)).Connection);
        await AssertProblemAsync(await client.PostAsJsonAsync("/api/v1/commands/fan-level", new FanLevelRequest(1)), 409, "not_configured");

        const string host = "127.0.0.1";
        var identity = await (await client.PutAsJsonAsync("/api/v1/unit", new ConfigureUnitRequest(host))).Content.ReadFromJsonAsync<UnitIdentity>();
        Assert.Equal("KWL EC 500W R", identity!.Article);
        var configurationLog = Assert.Single(factory.Services.GetRequiredService<LogBuffer>().GetEntries(),
            entry => entry.Area == nameof(VentilationController) && entry.Level == LogLevel.Information);
        Assert.DoesNotContain(host, configurationLog.Message);
        Assert.Equal(ConnectionState.Online, (await ServerFactory.WaitForStateAsync(client, s => s.Connection == ConnectionState.Online)).Connection);

        var restarted = Factory(settings, factory.DataDirectory);
        var restartedClient = await restarted.PairedClientAsync();
        var state = await ServerFactory.WaitForStateAsync(restartedClient, s => s.Connection == ConnectionState.Online);
        Assert.Equal((ConnectionState.Online, host), (state.Connection, state.Unit!.Host));
    }

    [Fact]
    public async Task Unit_SelectionFromWebUiOverridesLegacyAddressAcrossRestarts()
    {
        await using var modbus = new FakeEasyControlsServer(new SimulatedEasyControls(TimeProvider.System));
        var settings = new Dictionary<string, string?>
        {
            ["Controller:Simulator"] = "false",
            ["Controller:ModbusPort"] = modbus.Port.ToString(),
            ["Controller:UnitHost"] = "localhost",
        };
        var factory = Factory(settings);
        var api = await factory.PairedClientAsync();
        var initial = await ServerFactory.WaitForStateAsync(api, s => s.Connection == ConnectionState.Online);
        Assert.True(initial.UnitConfigurable);
        Assert.Equal("localhost", initial.Unit?.Host);
        var webClient = factory.Services.GetRequiredService<IVentilationClient>();

        var chosen = await webClient.ConfigureUnitAsync("127.0.0.1");
        var restarted = Factory(settings, factory.DataDirectory);
        var state = await ServerFactory.WaitForStateAsync(await restarted.PairedClientAsync(), s => s.Connection == ConnectionState.Online);

        Assert.Equal("127.0.0.1", chosen.Host);
        Assert.Equal((ConnectionState.Online, chosen.Host), (state.Connection, state.Unit?.Host));
    }

    [Fact]
    public async Task Unit_ConfigureFailsWhenNoHeliosAnswers()
    {
        var client = await Factory(new() { ["Controller:Simulator"] = "false", ["Controller:ModbusPort"] = "1" }).PairedClientAsync();

        await AssertProblemAsync(await client.PutAsJsonAsync("/api/v1/unit", new ConfigureUnitRequest("127.0.0.1")), 503, "unreachable");
    }

    [Fact]
    public async Task OpenApi_DescribesCommandsAnonymously()
    {
        var document = await Factory().CreateClient().GetStringAsync("/openapi/v1.json");
        using var json = JsonDocument.Parse(document);

        Assert.Contains("SetFanLevel", document);
        Assert.Contains("GetWeeklySchedule", document);
        Assert.StartsWith("3.1.", json.RootElement.GetProperty("openapi").GetString());
        var bearer = json.RootElement.GetProperty("components").GetProperty("securitySchemes").GetProperty("bearer");
        Assert.Equal("http", bearer.GetProperty("type").GetString());
        Assert.Equal("bearer", bearer.GetProperty("scheme").GetString());
        Assert.Equal(0, json.RootElement.GetProperty("security")[0].GetProperty("bearer").GetArrayLength());
    }

    [Theory]
    [InlineData(8080, "/api/v1/state", "203.0.113.5", null)]
    [InlineData(8080, "/healthz", "203.0.113.5", null)]
    [InlineData(8080, "/", "192.168.50.10", 404)]
    [InlineData(8080, "/_blazor", "192.168.50.10", 404)]
    [InlineData(8081, "/", "192.168.50.10", null)]
    [InlineData(8081, "/", "::ffff:10.0.0.4", null)]
    [InlineData(8081, "/", "203.0.113.5", 403)]
    [InlineData(8081, "/api/v1/state", "2001:db8::1", 403)]
    public void PortPolicy_SeparatesTunnelAndLanPorts(int port, string path, string remote, int? expected)
    {
        Assert.Equal(expected, PortPolicy.Reject(new ControllerOptions(), port, path, IPAddress.Parse(remote)));
    }

    private ServerFactory Factory(Dictionary<string, string?>? settings = null, string? dataDirectory = null)
    {
        var factory = new ServerFactory(settings, dataDirectory);
        _factories.Add(factory);
        return factory;
    }

    private static async Task AssertProblemAsync(HttpResponseMessage response, int status, string code)
    {
        Assert.Equal(status, (int)response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<Dictionary<string, object>>();
        Assert.Equal(code, problem!["code"].ToString());
        Assert.StartsWith("https://github.com/dahlweid/heliobreeze/blob/main/docs/api.md#", problem["type"].ToString());
    }
}
