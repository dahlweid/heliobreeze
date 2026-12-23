using System.Net.Http.Json;
using HelioBreeze.Contracts;
using HelioBreeze.UI;
using Microsoft.AspNetCore.Http.Connections.Client;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;

namespace HelioBreeze.Client;

/// <summary>
/// The app's view of the server: commands over HTTP, live state over the SignalR hub. Never talks to the unit itself.
/// </summary>
/// <remarks>
/// HTTP calls work right away. <see cref="StartAsync"/> connects the hub for live updates and keeps reconnecting in the
/// background until disposed; <see cref="IsConnected"/> tells whether updates currently arrive.
/// </remarks>
public sealed class ApiVentilationClient : IVentilationClient, IAsyncDisposable
{
    /// <summary>Delays between reconnect attempts; the last one repeats forever.</summary>
    private static readonly TimeSpan[] ReconnectDelays = [TimeSpan.Zero, TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(30)];

    private readonly HttpClient _http;
    private readonly HubConnection _hub;
    private readonly CancellationTokenSource _stopping = new();
    private ControllerState? _state;

    /// <summary>Creates the client; nothing is sent until a method is called.</summary>
    /// <param name="connection">Server and token from pairing.</param>
    /// <param name="handler">HTTP handler, e.g. a test server's; null for the default.</param>
    /// <param name="configureHub">Changes hub transport options, e.g. for tests.</param>
    public ApiVentilationClient(ServerConnection connection, HttpMessageHandler? handler = null, Action<HttpConnectionOptions>? configureHub = null)
    {
        Connection = connection;
        _http = ApiHttp.Create(connection.Server, connection.Token, handler);
        _hub = new HubConnectionBuilder()
            .WithUrl(new Uri(_http.BaseAddress!, "api/v1/hub"), options =>
            {
                options.AccessTokenProvider = () => Task.FromResult<string?>(connection.Token);
                if (handler is not null)
                    options.HttpMessageHandlerFactory = _ => handler;
                configureHub?.Invoke(options);
            })
            .WithAutomaticReconnect(new ForeverRetryPolicy())
            .AddJsonProtocol(json => ContractJson.Configure(json.PayloadSerializerOptions))
            .Build();
        _hub.On<ControllerState>("state", Accept);
        _hub.Reconnecting += OnConnectionChangedAsync;
        _hub.Reconnected += _ => OnConnectionChangedAsync(null);
        _hub.Closed += OnConnectionChangedAsync;
    }

    /// <summary>The server this client talks to.</summary>
    public ServerConnection Connection { get; }

    /// <inheritdoc />
    public ControllerState? State => _state;

    /// <summary>Whether the hub is connected, i.e. state changes arrive live.</summary>
    public bool IsConnected => _hub.State == HubConnectionState.Connected;

    /// <inheritdoc />
    public event Action<ControllerState>? StateChanged;

    /// <summary>Raised when <see cref="IsConnected"/> may have changed.</summary>
    public event Action? ConnectionChanged;

    /// <summary>Connects the hub, retrying in the background until it succeeds or the client is disposed.</summary>
    /// <returns>A task completing once the first attempt finished, successful or not.</returns>
    public async Task StartAsync()
    {
        if (await TryStartAsync())
            return;
        _ = RetryStartAsync();
    }

    /// <summary>Reads the current state over HTTP, e.g. for the home-screen widget without a hub connection.</summary>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The state.</returns>
    public async Task<ControllerState> GetStateAsync(CancellationToken cancellationToken = default)
    {
        var state = await ApiHttp.SendAsync<ControllerState>(() => _http.GetAsync("api/v1/state", cancellationToken), cancellationToken);
        Accept(state);
        return state;
    }

    /// <inheritdoc />
    public async Task<CommandOutcome> ExecuteAsync(VentilationCommand command, CancellationToken cancellationToken = default)
    {
        var (path, body) = Route(command);
        var outcome = await ApiHttp.SendAsync<CommandOutcome>(
            () => _http.PostAsync(path, body is null ? null : JsonContent.Create(body, body.GetType(), options: ContractJson.Options), cancellationToken),
            cancellationToken);
        if (outcome.Status is { } status && _state is { } state && (state.Status is null || status.ReadAt >= state.Status.ReadAt))
            Accept(state with { Status = status, Connection = ConnectionState.Online, LastError = null });
        return outcome;
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<UnitIdentity>> DiscoverAsync(CancellationToken cancellationToken = default) =>
        ApiHttp.SendAsync<IReadOnlyList<UnitIdentity>>(() => _http.PostAsync("api/v1/unit/discover", null, cancellationToken), cancellationToken);

    /// <inheritdoc />
    public Task<UnitIdentity> ConfigureUnitAsync(string host, CancellationToken cancellationToken = default) =>
        ApiHttp.SendAsync<UnitIdentity>(
            () => _http.PutAsJsonAsync("api/v1/unit", new ConfigureUnitRequest(host), ContractJson.Options, cancellationToken), cancellationToken);

    /// <inheritdoc />
    public async Task<WeeklySchedule?> GetScheduleAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            return await ApiHttp.SendAsync<WeeklySchedule>(() => _http.GetAsync("api/v1/schedule", cancellationToken), cancellationToken);
        }
        catch (VentilationClientException ex) when (ex.Code == "schedule_not_configured")
        {
            return null;
        }
    }

    /// <summary>Reads this device's pairing from the server, e.g. to learn the pairing time of an older pairing.</summary>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The pairing as stored on the server.</returns>
    /// <exception cref="VentilationClientException">The request failed; older servers answer with an HTTP error.</exception>
    public Task<PairingInfo> GetPairingAsync(CancellationToken cancellationToken = default) =>
        ApiHttp.SendAsync<PairingInfo>(() => _http.GetAsync("api/v1/pairing", cancellationToken), cancellationToken);

    /// <summary>Removes this device from the server; its token stops working.</summary>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>A task completing when the server confirmed.</returns>
    public async Task UnpairAsync(CancellationToken cancellationToken = default)
    {
        using var _ = await ApiHttp.SendAsync(() => _http.DeleteAsync("api/v1/pairing", cancellationToken), cancellationToken);
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        await _stopping.CancelAsync();
        await _hub.DisposeAsync();
        _http.Dispose();
        _stopping.Dispose();
    }

    /// <summary>API path and body per command.</summary>
    private static (string Path, object? Body) Route(VentilationCommand command) => command switch
    {
        SetFanLevel c => ("api/v1/commands/fan-level", new FanLevelRequest(c.Level)),
        SetAutomaticMode => ("api/v1/commands/automatic", null),
        StartProgram c => ($"api/v1/commands/programs/{ProgramPath(c.Program)}/start", new ProgramStartRequest(c.DurationMinutes)),
        StopProgram c => ($"api/v1/commands/programs/{ProgramPath(c.Program)}/stop", null),
        ConfirmFilterChange => ("api/v1/commands/filter/confirm-change", null),
        SetFilterInterval c => ("api/v1/commands/filter/interval", new FilterIntervalRequest(c.Months)),
        _ => throw new ArgumentOutOfRangeException(nameof(command), command, "Unknown command."),
    };

    private static string ProgramPath(ProgramKind program) => program == ProgramKind.Party ? "party" : "quiet";

    private void Accept(ControllerState state)
    {
        _state = state;
        StateChanged?.Invoke(state);
    }

    private void OnConnectionChanged() => ConnectionChanged?.Invoke();

    private Task OnConnectionChangedAsync(Exception? _)
    {
        OnConnectionChanged();
        return Task.CompletedTask;
    }

    private async Task<bool> TryStartAsync()
    {
        try
        {
            await _hub.StartAsync(_stopping.Token);
            OnConnectionChanged();
            return true;
        }
        catch (Exception ex) when (ex is HttpRequestException or TimeoutException or OperationCanceledException or InvalidOperationException)
        {
            // Unreachable or rejected token; the UI shows the link as down and HTTP calls report the reason.
            OnConnectionChanged();
            return false;
        }
    }

    private async Task RetryStartAsync()
    {
        for (var attempt = 1; !_stopping.IsCancellationRequested; attempt++)
        {
            try
            {
                await Task.Delay(ReconnectDelays[Math.Min(attempt, ReconnectDelays.Length - 1)], _stopping.Token);
            }
            catch (OperationCanceledException)
            {
                return;
            }

            if (await TryStartAsync())
                return;
        }
    }

    /// <summary>Keeps reconnecting after a lost connection instead of giving up after four attempts.</summary>
    private sealed class ForeverRetryPolicy : IRetryPolicy
    {
        public TimeSpan? NextRetryDelay(RetryContext retryContext) =>
            ReconnectDelays[Math.Min(retryContext.PreviousRetryCount, ReconnectDelays.Length - 1)];
    }
}
