using HelioBreeze.Contracts;
using HelioBreeze.Device;
using HelioBreeze.Device.Discovery;
using HelioBreeze.Device.Simulation;
using HelioBreeze.Server.Hosting;
using Microsoft.Extensions.Options;

namespace HelioBreeze.Server.Unit;

/// <summary>
/// The server's single access point to the ventilation unit: which unit is used, its last known state, background polling,
/// commands and the network search. Web UI, API and SignalR hub all go through this class.
/// </summary>
/// <remarks>
/// The unit address is stored by <see cref="ConfigureAsync"/> (<c>unit.json</c> in the data directory).
/// Before a selection is saved, an older deployment can still supply <see cref="ControllerOptions.UnitHost"/>.
/// </remarks>
public sealed class VentilationController
{
    /// <summary>Delay per variable in the simulator, so the demo feels like a real unit.</summary>
    private static readonly TimeSpan SimulatorLatency = TimeSpan.FromMilliseconds(20);

    private readonly ControllerOptions _options;
    private readonly TimeProvider _time;
    private readonly ILogger<VentilationController> _logger;
    private readonly HeliosConnectionOptions _connection;
    private readonly string _settingsFile;

    /// <summary>Guards the fields below.</summary>
    private readonly Lock _gate = new();

    /// <summary>Serializes reads of the full status.</summary>
    private readonly SemaphoreSlim _refreshGate = new(1, 1);

    /// <summary>Wakes the polling loop early.</summary>
    private readonly SemaphoreSlim _refreshRequested = new(0, 1);

    private HeliosUnit? _unit;
    private UnitIdentity? _identity;
    private VentilationStatus? _status;
    private ControllerError? _lastError;
    private ConnectionState _connectionState;

    /// <summary>Creates the controller and selects the unit from stored settings, a legacy address or the simulator.</summary>
    /// <param name="options">Server configuration.</param>
    /// <param name="time">Clock for read timestamps and polling.</param>
    /// <param name="logger">Logger for state changes; never logs tokens.</param>
    public VentilationController(IOptions<ControllerOptions> options, TimeProvider time, ILogger<VentilationController> logger)
    {
        _options = options.Value;
        _time = time;
        _logger = logger;
        _connection = new HeliosConnectionOptions(_options.ModbusPort, RequestTimeout: _options.RequestTimeout);
        _settingsFile = Path.Combine(_options.DataDirectory, "unit.json");

        if (_options.Simulator)
            _unit = new HeliosUnit(new SimulatedTransport(new SimulatedEasyControls(time), SimulatorLatency), time);
        else if (ResolveHost() is { } host)
            _unit = CreateUnit(host);
        _connectionState = _unit is null ? ConnectionState.NotConfigured : ConnectionState.Connecting;
    }

    /// <summary>Raised after every change of <see cref="State"/>, on the thread that changed it.</summary>
    public event Action<ControllerState>? StateChanged;

    /// <summary>The current state.</summary>
    public ControllerState State
    {
        get
        {
            lock (_gate)
            {
                return new ControllerState(_connectionState, _identity, _status, _lastError,
                    (int)_options.PollInterval.TotalSeconds, _options.Simulator, CanConfigure);
            }
        }
    }

    /// <summary>Whether the unit address can be changed at runtime.</summary>
    public bool CanConfigure => !_options.Simulator;

    internal string? SelectedHost
    {
        get
        {
            lock (_gate)
                return _unit?.Host;
        }
    }

    /// <summary>Polls the unit until stopped; <see cref="RequestRefresh"/> starts the next read early.</summary>
    /// <param name="stoppingToken">Stops polling.</param>
    /// <returns>A task completing when stopped.</returns>
    public async Task RunPollingAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            await RefreshAsync(stoppingToken);
            using var wait = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
            var delay = Task.Delay(_options.PollInterval, _time, wait.Token);
            await Task.WhenAny(delay, _refreshRequested.WaitAsync(wait.Token));
            await wait.CancelAsync();
        }
    }

    /// <summary>Asks the polling loop to read the unit now.</summary>
    public void RequestRefresh()
    {
        if (_refreshRequested.CurrentCount == 0)
        {
            try
            {
                _refreshRequested.Release();
            }
            catch (SemaphoreFullException)
            {
                // Another caller requested a refresh at the same time; one is enough.
            }
        }
    }

    /// <summary>Reads the full status now and publishes it; failures are recorded in the state, not thrown.</summary>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>A task completing when the state was updated.</returns>
    public async Task RefreshAsync(CancellationToken cancellationToken)
    {
        await _refreshGate.WaitAsync(cancellationToken);
        try
        {
            HeliosUnit? unit;
            UnitIdentity? identity;
            lock (_gate)
                (unit, identity) = (_unit, _identity);
            if (unit is null)
                return;

            try
            {
                var started = _time.GetTimestamp();
                identity ??= await unit.IdentifyAsync(cancellationToken);
                var status = await unit.ReadStatusAsync(cancellationToken);
                _logger.LogDebug("Read status from {Host} in {Seconds:0.0} s", unit.Host, _time.GetElapsedTime(started).TotalSeconds);
                Update(unit, s =>
                {
                    s._identity = identity;
                    s.AcceptStatus(status);
                });
            }
            catch (HeliosException ex)
            {
                _logger.LogWarning("Reading the unit at {Host} failed: {Message}", unit.Host, ex.Message);
                Update(unit, s =>
                {
                    s._connectionState = ConnectionState.Offline;
                    s._lastError = new ControllerError(ex.Kind.ToString(), ex.Message, _time.GetUtcNow());
                });
            }
        }
        finally
        {
            _refreshGate.Release();
        }
    }

    /// <summary>Executes a command on the unit and publishes the state read back.</summary>
    /// <param name="command">The requested change.</param>
    /// <param name="cancellationToken">Cancels the command.</param>
    /// <returns>The outcome as reported by <see cref="HeliosUnit.ExecuteAsync"/>.</returns>
    /// <exception cref="ControllerException">No unit is configured.</exception>
    /// <exception cref="HeliosException">The command is invalid or the unit could not be written.</exception>
    public async Task<CommandOutcome> ExecuteAsync(VentilationCommand command, CancellationToken cancellationToken)
    {
        HeliosUnit unit;
        lock (_gate)
            unit = _unit ?? throw new ControllerException(ControllerException.NotConfigured, "No ventilation unit is configured yet.");

        _logger.LogInformation("Executing {Command} on {Host}", command, unit.Host);
        var started = _time.GetTimestamp();
        try
        {
            var outcome = await unit.ExecuteAsync(command, cancellationToken);
            if (outcome.Status is { } status)
                Update(unit, s => s.AcceptStatus(status));
            // The read-back covers only what the command changes; temperatures and fan speeds follow with a full read.
            RequestRefresh();
            var elapsed = _time.GetElapsedTime(started).TotalSeconds;
            if (outcome.Verification == CommandVerification.Confirmed)
                _logger.LogInformation("{Command} on {Host} confirmed after {Seconds:0.0} s", command, unit.Host, elapsed);
            else
                _logger.LogWarning("{Command} on {Host}: {Verification} ({Detail}) after {Seconds:0.0} s", command, unit.Host, outcome.Verification, outcome.Detail, elapsed);
            return outcome;
        }
        catch (HeliosException ex) when (ex.Kind != HeliosErrorKind.InvalidCommand)
        {
            _logger.LogWarning("{Command} on {Host} failed: {Message}", command, unit.Host, ex.Message);
            RequestRefresh();
            throw;
        }
    }

    /// <summary>Searches the home network for units.</summary>
    /// <param name="cancellationToken">Cancels the search.</param>
    /// <returns>The units found; in simulator mode only the simulator.</returns>
    /// <exception cref="ControllerException">The configured subnets are invalid.</exception>
    public async Task<IReadOnlyList<UnitIdentity>> DiscoverAsync(CancellationToken cancellationToken)
    {
        if (_options.Simulator)
        {
            HeliosUnit simulator;
            lock (_gate)
                simulator = _unit!;
            return [await simulator.IdentifyAsync(cancellationToken)];
        }

        IReadOnlyList<string> subnets;
        try
        {
            subnets = DiscoverySubnets();
        }
        catch (ArgumentException ex)
        {
            throw new ControllerException(ControllerException.InvalidSubnets, ex.Message);
        }

        _logger.LogInformation("Searching {Subnets} for Helios units", string.Join(", ", subnets));
        var units = await new HeliosDiscovery(_connection, new DiscoveryOptions(_options.UnitWebPort)).DiscoverAsync(subnets, cancellationToken);
        _logger.LogInformation("Search found {Count} unit(s): {Units}", units.Count, string.Join(", ", units.Select(u => $"{u.Article} at {u.Host}")));
        return units;
    }

    /// <summary>Checks that a Helios unit answers at the address, then stores and uses it.</summary>
    /// <param name="host">IP address or host name.</param>
    /// <param name="cancellationToken">Cancels the check.</param>
    /// <returns>What the unit reports about itself.</returns>
    /// <exception cref="ControllerException">The server is running in simulator mode.</exception>
    /// <exception cref="HeliosException">No Helios unit answers at the address; nothing is stored.</exception>
    public async Task<UnitIdentity> ConfigureAsync(string host, CancellationToken cancellationToken)
    {
        if (!CanConfigure)
            throw new ControllerException(ControllerException.ConfigurationLocked, "The unit address cannot be changed in simulator mode.");
        host = host.Trim();
        if (host.Length == 0 || Uri.CheckHostName(host) == UriHostNameType.Unknown)
            throw new HeliosException(HeliosErrorKind.InvalidCommand, $"'{host}' is not an IP address or host name.");

        var unit = CreateUnit(host);
        var identity = await unit.IdentifyAsync(cancellationToken);
        JsonFile.Write(_settingsFile, new UnitSettings(host));
        _logger.LogInformation("Using {Article} at {Host}", identity.Article, host);

        lock (_gate)
        {
            _unit = unit;
            _identity = identity;
            _status = null;
            _lastError = null;
            _connectionState = ConnectionState.Connecting;
        }

        Publish();
        RequestRefresh();
        return identity;
    }

    /// <summary>The subnets to search: configured ones, else the /24 of the host address, else the local interfaces.</summary>
    private IReadOnlyList<string> DiscoverySubnets()
    {
        if (!string.IsNullOrWhiteSpace(_options.DiscoverySubnets))
            return Subnets.Normalize(_options.DiscoverySubnets.Split([',', ';', ' '], StringSplitOptions.RemoveEmptyEntries));
        if (!string.IsNullOrWhiteSpace(_options.HostAddress))
            return [Subnets.Of(_options.HostAddress)];
        return Subnets.Local();
    }

    /// <summary>Takes a status unless a newer one is already known; caller holds the lock.</summary>
    private void AcceptStatus(VentilationStatus status)
    {
        if (_status is null || status.ReadAt >= _status.ReadAt)
            _status = status;
        _lastError = null;
        _connectionState = ConnectionState.Online;
    }

    /// <summary>Applies a change unless the unit was replaced meanwhile, then publishes the state.</summary>
    private void Update(HeliosUnit unit, Action<VentilationController> change)
    {
        lock (_gate)
        {
            if (!ReferenceEquals(unit, _unit))
                return;
            change(this);
        }

        Publish();
    }

    /// <summary>Raises <see cref="StateChanged"/>; a failing subscriber does not stop the others.</summary>
    private void Publish()
    {
        var state = State;
        foreach (var handler in StateChanged?.GetInvocationList() ?? [])
        {
            try
            {
                ((Action<ControllerState>)handler)(state);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "A state subscriber failed");
            }
        }
    }

    /// <summary>The saved selection, falling back to a legacy address before first setup.</summary>
    private string? ResolveHost() =>
        JsonFile.Read<UnitSettings>(_settingsFile)?.Host
        ?? (string.IsNullOrWhiteSpace(_options.UnitHost) ? null : _options.UnitHost.Trim());

    /// <summary>Creates a unit talking Modbus to the address.</summary>
    private HeliosUnit CreateUnit(string host) => new(new HeliosModbusClient(host, _connection), _time);

    /// <summary>Content of <c>unit.json</c>.</summary>
    /// <param name="Host">The unit address chosen in the web UI or app.</param>
    private sealed record UnitSettings(string Host);
}

/// <summary>Runs <see cref="VentilationController.RunPollingAsync"/> for the lifetime of the server.</summary>
/// <param name="controller">The controller.</param>
public sealed class PollingWorker(VentilationController controller) : BackgroundService
{
    /// <inheritdoc />
    protected override Task ExecuteAsync(CancellationToken stoppingToken) => controller.RunPollingAsync(stoppingToken);
}
