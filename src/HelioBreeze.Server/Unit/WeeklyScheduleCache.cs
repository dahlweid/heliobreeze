using System.Net;
using HelioBreeze.Contracts;
using HelioBreeze.Device;
using HelioBreeze.Server.Hosting;
using Microsoft.Extensions.Options;

namespace HelioBreeze.Server.Unit;

/// <summary>
/// Reads the weekly schedule from the selected unit's web interface and caches it. The web password is entered in the
/// web UI and stored in <c>schedule.json</c> in the data directory; it is never returned.
/// </summary>
internal sealed class WeeklyScheduleCache
{
    private readonly VentilationController _controller;
    private readonly ControllerOptions _options;
    private readonly TimeProvider _clock;
    private readonly IHostApplicationLifetime _lifetime;
    private readonly ILogger<WeeklyScheduleCache> _logger;
    private readonly string _file;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private string? _password;
    private WeeklySchedule? _cached;
    private Uri? _cachedOrigin;
    private long _cachedAt;
    private long? _failedAt;
    private bool _loginRejected;

    public WeeklyScheduleCache(VentilationController controller, IOptions<ControllerOptions> options, TimeProvider clock,
        IHostApplicationLifetime lifetime, ILogger<WeeklyScheduleCache> logger)
    {
        (_controller, _options, _clock, _lifetime, _logger) = (controller, options.Value, clock, lifetime, logger);
        _file = Path.Combine(_options.DataDirectory, "schedule.json");
        _password = JsonFile.Read<StoredPassword>(_file)?.Password;
    }

    /// <summary>Whether a web password is stored.</summary>
    public bool HasPassword => _password is not null;

    /// <summary>Whether reading the schedule is possible for the selected unit at all (not in simulator mode).</summary>
    public bool IsAvailable => UnitOrigin() is not null;

    public async Task WarmAsync(CancellationToken cancellationToken)
    {
        if (_password is null || UnitOrigin() is null)
            return;
        try
        {
            await GetAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is HeliosException or ControllerException)
        {
            _logger.LogDebug("Initial weekly schedule is unavailable.");
        }
    }

    public async Task<WeeklySchedule> GetAsync(CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var origin = UnitOrigin() ?? throw NoUnit();
            var password = _password ?? throw new ControllerException(ControllerException.ScheduleNotConfigured,
                "Enter the unit's web password on the Unit page of the web UI to enable the weekly schedule.");
            if (_cached is { } cached && _cachedOrigin == origin && _clock.GetElapsedTime(_cachedAt) < _options.ScheduleMaxAge)
                return cached;
            if (_loginRejected)
                throw new ControllerException(ControllerException.ScheduleLoginFailed,
                    "The easyControls web login was rejected. Enter the password again on the Unit page.");
            return await ReadAsync(origin, password);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Checks the password by reading the schedule; stores it only when that succeeds.</summary>
    /// <param name="password">The unit's web password.</param>
    /// <param name="cancellationToken">Cancels waiting for another read.</param>
    /// <returns>The schedule read with the password.</returns>
    public async Task<WeeklySchedule> SavePasswordAsync(string password, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(password))
            throw new HeliosException(HeliosErrorKind.InvalidCommand, "Enter the unit's web password.");
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var origin = UnitOrigin() ?? throw NoUnit();
            var schedule = await ReadAsync(origin, password);
            JsonFile.Write(_file, new StoredPassword(password));
            if (!OperatingSystem.IsWindows())
                File.SetUnixFileMode(_file, UnixFileMode.UserRead | UnixFileMode.UserWrite);
            _password = password;
            _logger.LogInformation("Weekly schedule password saved");
            return schedule;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Deletes the stored password and the cached schedule.</summary>
    public async Task ClearPasswordAsync(CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            File.Delete(_file);
            (_password, _cached, _cachedOrigin, _failedAt, _loginRejected) = (null, null, null, null, false);
            _logger.LogInformation("Weekly schedule password removed");
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Reads the schedule; caller holds the gate. A recent failure blocks another attempt for a minute.</summary>
    private async Task<WeeklySchedule> ReadAsync(Uri origin, string password)
    {
        if (_failedAt is { } failedAt && _clock.GetElapsedTime(failedAt) < TimeSpan.FromMinutes(1))
            throw new ControllerException(ControllerException.ScheduleRetryLater,
                "The latest schedule read failed. Wait one minute from that attempt before trying again.");
        try
        {
            var schedule = await ScheduleWebClient.ReadAsync(origin, password, _options.RequestTimeout, _clock, _lifetime.ApplicationStopping);
            if (UnitOrigin() != origin)
                throw NoUnit();
            (_cached, _cachedOrigin, _cachedAt, _failedAt, _loginRejected) = (schedule, origin, _clock.GetTimestamp(), null, false);
            return schedule;
        }
        catch (Exception ex) when (ex is HeliosException or ControllerException)
        {
            _failedAt = _clock.GetTimestamp();
            // A wrong password typed in the web UI says nothing about the stored one.
            if (password == _password)
                _loginRejected = ex is ControllerException { Code: ControllerException.ScheduleLoginFailed };
            _logger.LogWarning("Reading the weekly schedule failed: {Message}", ex.Message);
            throw;
        }
    }

    /// <summary>The selected unit's web interface; IP addresses must be in the home network.</summary>
    private Uri? UnitOrigin()
    {
        if (_options.Simulator || _options.ScheduleMaxAge <= TimeSpan.Zero || _options.UnitWebPort is <= 0 or > 65535
            || _controller.SelectedHost is not { Length: > 0 } host || Uri.CheckHostName(host) == UriHostNameType.Unknown)
            return null;
        if (IPAddress.TryParse(host, out var address) && !PortPolicy.IsPrivate(address))
            return null;
        return new UriBuilder(Uri.UriSchemeHttp, host, _options.UnitWebPort).Uri;
    }

    private static ControllerException NoUnit() => new(ControllerException.ScheduleNotConfigured,
        "Select a unit in the home network to read its weekly schedule.");

    /// <summary>Content of <c>schedule.json</c>.</summary>
    private sealed record StoredPassword(string Password);
}

internal sealed class ScheduleWarmupWorker(WeeklyScheduleCache schedule) : BackgroundService
{
    protected override Task ExecuteAsync(CancellationToken stoppingToken) => schedule.WarmAsync(stoppingToken);
}
