using System.Security.Cryptography;
using System.Text;
using HelioBreeze.Contracts;
using HelioBreeze.Server.Hosting;
using Microsoft.Extensions.Options;

namespace HelioBreeze.Server.Pairing;

/// <summary>A device paired with the server, as shown in the web UI.</summary>
/// <param name="Id">Stable id.</param>
/// <param name="Name">Name given by the app, e.g. "Pixel 9".</param>
/// <param name="PairedAt">When it was paired.</param>
/// <param name="LastSeenAt">When it last used the API (updated at most every few minutes).</param>
public sealed record PairedDevice(Guid Id, string Name, DateTimeOffset PairedAt, DateTimeOffset? LastSeenAt);

/// <summary>A pairing code to show as QR code in the web UI.</summary>
/// <param name="Code">The one-time code, also typeable by hand.</param>
/// <param name="ExpiresAt">When the code stops working.</param>
/// <param name="Link">The link for the QR code; null when no public URL is configured.</param>
public sealed record PairingInvitation(string Code, DateTimeOffset ExpiresAt, PairingLink? Link);

/// <summary>Pairing was refused.</summary>
/// <param name="code">Stable code: "invalid_code" or "too_many_devices".</param>
/// <param name="message">English description.</param>
public sealed class PairingException(string code, string message) : Exception(message)
{
    /// <summary>The code is unknown, used or expired.</summary>
    public const string InvalidCode = "invalid_code";

    /// <summary>The maximum number of devices is paired already.</summary>
    public const string TooManyDevices = "too_many_devices";

    /// <summary>Stable code.</summary>
    public string Code { get; } = code;
}

/// <summary>
/// Pairs app installations with the server and checks their tokens. The web UI creates a short-lived one-time code;
/// the app exchanges it for a random bearer token. Only the token's SHA-256 hash is stored (<c>devices.json</c>), so the
/// data volume never contains usable credentials. Tokens are valid until revoked in the web UI.
/// </summary>
public sealed class PairingService
{
    /// <summary>Code alphabet without easily confused characters (0/O, 1/I/L).</summary>
    private const string CodeAlphabet = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";

    /// <summary>Code length; 31^8 ≈ 8.5·10¹¹ combinations, with rate limiting and a short lifetime.</summary>
    private const int CodeLength = 8;

    /// <summary>How often <see cref="PairedDevice.LastSeenAt"/> is written at most.</summary>
    private static readonly TimeSpan LastSeenResolution = TimeSpan.FromMinutes(5);

    private readonly ControllerOptions _options;
    private readonly TimeProvider _time;
    private readonly ILogger<PairingService> _logger;
    private readonly string _file;
    private readonly Lock _gate = new();

    /// <summary>Open codes and their expiry; guarded by <see cref="_gate"/>.</summary>
    private readonly Dictionary<string, DateTimeOffset> _codes = new(StringComparer.Ordinal);

    /// <summary>Paired devices; guarded by <see cref="_gate"/>.</summary>
    private List<StoredDevice> _devices;

    /// <summary>Loads the paired devices.</summary>
    /// <param name="options">Server configuration.</param>
    /// <param name="time">Clock for code expiry.</param>
    /// <param name="logger">Logger; never receives codes or tokens.</param>
    public PairingService(IOptions<ControllerOptions> options, TimeProvider time, ILogger<PairingService> logger)
    {
        _options = options.Value;
        _time = time;
        _logger = logger;
        _file = Path.Combine(_options.DataDirectory, "devices.json");
        _devices = JsonFile.Read<List<StoredDevice>>(_file) ?? [];
    }

    /// <summary>Raised after a device was paired or revoked.</summary>
    public event Action? DevicesChanged;

    /// <summary>The paired devices, oldest first.</summary>
    public IReadOnlyList<PairedDevice> Devices
    {
        get
        {
            lock (_gate)
                return _devices.Select(d => d.ToPublic()).ToList();
        }
    }

    /// <summary>Creates a one-time pairing code.</summary>
    /// <returns>The code with its expiry and QR link.</returns>
    public PairingInvitation CreateInvitation()
    {
        var code = RandomNumberGenerator.GetString(CodeAlphabet, CodeLength);
        var expires = _time.GetUtcNow() + _options.PairingCodeLifetime;
        lock (_gate)
        {
            RemoveExpiredCodes();
            _codes[code] = expires;
        }

        return new PairingInvitation(code, expires, _options.PublicUrl is { } url ? new PairingLink(url, code) : null);
    }

    /// <summary>Exchanges a pairing code for a device token.</summary>
    /// <param name="code">The code, case-insensitive; spaces and dashes are ignored.</param>
    /// <param name="deviceName">Name for the device list.</param>
    /// <returns>The device and its token; the token is not stored and cannot be shown again.</returns>
    /// <exception cref="PairingException">The code is invalid, used or expired, or too many devices are paired.</exception>
    public PairingResponse Pair(string code, string deviceName)
    {
        var normalized = new string(code.Where(char.IsLetterOrDigit).Select(char.ToUpperInvariant).ToArray());
        var name = string.IsNullOrWhiteSpace(deviceName) ? "Device" : deviceName.Trim()[..Math.Min(deviceName.Trim().Length, 60)];
        var token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        StoredDevice device;
        lock (_gate)
        {
            RemoveExpiredCodes();
            if (!_codes.Remove(normalized))
                throw new PairingException(PairingException.InvalidCode, "The pairing code is invalid or expired. Create a new one in the web UI.");
            if (_devices.Count >= _options.MaxPairedDevices)
                throw new PairingException(PairingException.TooManyDevices, $"{_options.MaxPairedDevices} devices are paired already. Remove one in the web UI first.");

            device = new StoredDevice(Guid.NewGuid(), name, _time.GetUtcNow(), null, Hash(token));
            _devices = [.. _devices, device];
            JsonFile.Write(_file, _devices);
        }

        _logger.LogInformation("Paired device {Name} ({Id})", device.Name, device.Id);
        DevicesChanged?.Invoke();
        return new PairingResponse(device.Id, device.Name, token) { PairedAt = device.PairedAt };
    }

    /// <summary>Finds the device a token belongs to and records its use.</summary>
    /// <param name="token">Bearer token from the request.</param>
    /// <returns>The device, or null when the token is unknown or revoked.</returns>
    public PairedDevice? Authenticate(string token)
    {
        var hash = Hash(token);
        lock (_gate)
        {
            var index = _devices.FindIndex(d => CryptographicOperations.FixedTimeEquals(Convert.FromHexString(d.TokenHash), Convert.FromHexString(hash)));
            if (index < 0)
                return null;

            var now = _time.GetUtcNow();
            if (_devices[index].LastSeenAt is not { } seen || now - seen >= LastSeenResolution)
            {
                _devices = [.. _devices];
                _devices[index] = _devices[index] with { LastSeenAt = now };
                JsonFile.Write(_file, _devices);
            }

            return _devices[index].ToPublic();
        }
    }

    /// <summary>Finds a paired device.</summary>
    /// <param name="id">Device id.</param>
    /// <returns>The device, or null when it is not paired.</returns>
    public PairedDevice? Find(Guid id)
    {
        lock (_gate)
            return _devices.Find(d => d.Id == id)?.ToPublic();
    }

    /// <summary>Revokes a device; its token stops working immediately.</summary>
    /// <param name="id">Device id.</param>
    /// <returns>Whether the device existed.</returns>
    public bool Revoke(Guid id)
    {
        lock (_gate)
        {
            if (_devices.FindIndex(d => d.Id == id) < 0)
                return false;
            _devices = _devices.Where(d => d.Id != id).ToList();
            JsonFile.Write(_file, _devices);
        }

        _logger.LogInformation("Revoked device {Id}", id);
        DevicesChanged?.Invoke();
        return true;
    }

    /// <summary>Hex-encoded SHA-256 of a token.</summary>
    private static string Hash(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    /// <summary>Drops expired codes; caller holds the lock.</summary>
    private void RemoveExpiredCodes()
    {
        var now = _time.GetUtcNow();
        foreach (var (code, expires) in _codes.ToList())
        {
            if (expires <= now)
                _codes.Remove(code);
        }
    }

    /// <summary>A device as stored in <c>devices.json</c>.</summary>
    /// <param name="Id">Stable id.</param>
    /// <param name="Name">Display name.</param>
    /// <param name="PairedAt">When it was paired.</param>
    /// <param name="LastSeenAt">Last API use.</param>
    /// <param name="TokenHash">Hex SHA-256 of the token.</param>
    private sealed record StoredDevice(Guid Id, string Name, DateTimeOffset PairedAt, DateTimeOffset? LastSeenAt, string TokenHash)
    {
        /// <summary>The device without its hash.</summary>
        public PairedDevice ToPublic() => new(Id, Name, PairedAt, LastSeenAt);
    }
}
