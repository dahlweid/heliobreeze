using HelioBreeze.Client;
using HelioBreeze.Contracts;
using HelioBreeze.UI;

namespace HelioBreeze.App.Services;

/// <summary>
/// The app's connection to its server: pairing, the current <see cref="ApiVentilationClient"/> and forgetting a revoked
/// pairing. Registered as the <see cref="IVentilationClient"/> the shared UI components use.
/// </summary>
public sealed class AppSession : IVentilationClient
{
    public const int InstallationNameLimit = 40;

    private readonly SemaphoreSlim _gate = new(1, 1);
    private ApiVentilationClient? _client;
    private bool _initialized;

    /// <summary>Raised when the pairing or the live connection changed.</summary>
    public event Action? Changed;

    /// <inheritdoc />
    public event Action<ControllerState>? StateChanged;

    /// <summary>The stored pairing; null when the app must be paired.</summary>
    public ServerConnection? Connection { get; private set; }

    /// <summary>Whether <see cref="InitializeAsync"/> has loaded the stored pairing.</summary>
    public bool IsInitialized => _initialized;

    /// <summary>Whether live updates arrive.</summary>
    public bool IsConnected => _client?.IsConnected ?? false;

    /// <inheritdoc />
    public ControllerState? State => _client?.State ?? (_client is null ? null : CredentialStore.LoadState());

    /// <summary>Loads the stored pairing and connects; does nothing on later calls.</summary>
    /// <returns>A task completing when the first connection attempt finished.</returns>
    public async Task InitializeAsync()
    {
        await _gate.WaitAsync();
        try
        {
            if (_initialized)
                return;
            if (await CredentialStore.LoadAsync() is { } connection)
                await ConnectAsync(connection);
            _initialized = true;
        }
        finally
        {
            _gate.Release();
        }

        Changed?.Invoke();
        await RefreshAsync();
        await SyncPairingAsync();
    }

    /// <summary>
    /// Takes the device name and pairing time from the server, so pairings made with an older server or renamed there
    /// show the current values. Older servers without the endpoint leave the stored values unchanged.
    /// </summary>
    private async Task SyncPairingAsync()
    {
        if (_client is not { } client)
            return;

        PairingInfo info;
        try
        {
            info = await client.GetPairingAsync();
        }
        catch (VentilationClientException ex) when (ex.Code == VentilationClientException.Unauthorized)
        {
            await ForgetAsync();
            return;
        }
        catch (VentilationClientException)
        {
            return;
        }

        await _gate.WaitAsync();
        try
        {
            if (Connection is not { } current || current.DeviceId != info.DeviceId
                || (current.DeviceName == info.DeviceName && current.PairedAt == info.PairedAt))
                return;

            var updated = current with { DeviceName = info.DeviceName, PairedAt = info.PairedAt };
            await CredentialStore.SaveAsync(updated);
            Connection = updated;
        }
        finally
        {
            _gate.Release();
        }

        Changed?.Invoke();
    }

    /// <summary>Pairs with a server and connects.</summary>
    /// <param name="server">Server base URL.</param>
    /// <param name="code">One-time code from the web UI.</param>
    /// <param name="installationName">Optional local name for the installation.</param>
    /// <returns>A task completing when paired.</returns>
    /// <exception cref="VentilationClientException">Pairing failed.</exception>
    public async Task PairAsync(Uri server, string code, string installationName)
    {
        var paired = await PairingClient.PairAsync(server, code, DeviceName());
        var connection = paired with { InstallationName = NormalizeName(installationName) };
        await _gate.WaitAsync();
        try
        {
            await CredentialStore.SaveAsync(connection);
            await DisconnectAsync();
            CredentialStore.ClearState();
            await ConnectAsync(connection);
            _initialized = true;
        }
        finally
        {
            _gate.Release();
        }

        Changed?.Invoke();
        await RefreshAsync();
    }

    /// <summary>Changes the local title without changing the paired device or reconnecting.</summary>
    public async Task RenameInstallationAsync(Guid deviceId, string name)
    {
        await _gate.WaitAsync();
        try
        {
            if (Connection is not { } current || current.DeviceId != deviceId)
                throw new VentilationClientException(VentilationClientException.Unauthorized, "The pairing has changed.");

            var updated = current with { InstallationName = NormalizeName(name) };
            await CredentialStore.SaveAsync(updated);
            Connection = updated;
        }
        finally
        {
            _gate.Release();
        }

        Changed?.Invoke();
    }

    /// <summary>Removes this device from the server, if reachable, and forgets the pairing.</summary>
    /// <returns>A task completing when forgotten.</returns>
    public async Task UnpairAsync()
    {
        if (_client is { } client)
        {
            try
            {
                await client.UnpairAsync();
            }
            catch (VentilationClientException)
            {
                // Forget locally anyway; the device can be removed in the web UI.
            }
        }

        await ForgetAsync();
    }

    /// <summary>Reads the state over HTTP, e.g. when the app returns to the foreground.</summary>
    /// <returns>A task completing when done; failures only show in the UI.</returns>
    public async Task RefreshAsync()
    {
        if (_client is not { } client)
            return;
        try
        {
            await client.GetStateAsync();
        }
        catch (VentilationClientException ex) when (ex.Code == VentilationClientException.Unauthorized)
        {
            await ForgetAsync();
        }
        catch (VentilationClientException)
        {
            // Offline: the dashboard shows the cached state as stale.
        }
    }

    /// <inheritdoc />
    public Task<CommandOutcome> ExecuteAsync(VentilationCommand command, CancellationToken cancellationToken = default) =>
        Guard(client => client.ExecuteAsync(command, cancellationToken));

    /// <inheritdoc />
    public Task<IReadOnlyList<UnitIdentity>> DiscoverAsync(CancellationToken cancellationToken = default) =>
        Guard(client => client.DiscoverAsync(cancellationToken));

    /// <inheritdoc />
    public Task<UnitIdentity> ConfigureUnitAsync(string host, CancellationToken cancellationToken = default) =>
        Guard(client => client.ConfigureUnitAsync(host, cancellationToken));

    /// <inheritdoc />
    public Task<WeeklySchedule?> GetScheduleAsync(CancellationToken cancellationToken = default) =>
        Guard(client => client.GetScheduleAsync(cancellationToken));

    /// <summary>Name shown in the server's device list, e.g. "Pixel 9".</summary>
    private static string DeviceName() =>
        string.IsNullOrWhiteSpace(DeviceInfo.Current.Name) ? DeviceInfo.Current.Model : DeviceInfo.Current.Name;

    private static string? NormalizeName(string name) => string.IsNullOrWhiteSpace(name) ? null : name.Trim();

    /// <summary>Runs a call and forgets the pairing when the server no longer accepts the token.</summary>
    private async Task<T> Guard<T>(Func<ApiVentilationClient, Task<T>> call)
    {
        var client = _client ?? throw new VentilationClientException(VentilationClientException.Unauthorized, "The app is not paired.");
        try
        {
            return await call(client);
        }
        catch (VentilationClientException ex) when (ex.Code == VentilationClientException.Unauthorized)
        {
            await ForgetAsync();
            throw;
        }
    }

    private async Task ConnectAsync(ServerConnection connection)
    {
        var client = new ApiVentilationClient(connection);
        client.StateChanged += OnStateChanged;
        client.ConnectionChanged += OnConnectionChanged;
        _client = client;
        Connection = connection;
        if (CredentialStore.LoadState() is { } cached)
            StateChanged?.Invoke(cached);
        await client.StartAsync();
    }

    private async Task DisconnectAsync()
    {
        if (_client is not { } client)
            return;
        _client = null;
        Connection = null;
        client.StateChanged -= OnStateChanged;
        client.ConnectionChanged -= OnConnectionChanged;
        await client.DisposeAsync();
    }

    private async Task ForgetAsync()
    {
        await _gate.WaitAsync();
        try
        {
            await DisconnectAsync();
            CredentialStore.Clear();
        }
        finally
        {
            _gate.Release();
        }

        Changed?.Invoke();
    }

    private void OnStateChanged(ControllerState state)
    {
        CredentialStore.SaveState(state);
        StateChanged?.Invoke(state);
    }

    private void OnConnectionChanged() => Changed?.Invoke();
}
