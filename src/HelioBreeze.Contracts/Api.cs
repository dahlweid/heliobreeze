using System.ComponentModel;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace HelioBreeze.Contracts;

/// <summary>Whether the server can talk to the unit.</summary>
public enum ConnectionState
{
    /// <summary>No unit address is configured yet; search for the unit or enter its address.</summary>
    NotConfigured,

    /// <summary>An address is configured, but the first read has not completed yet.</summary>
    Connecting,

    /// <summary>The last read succeeded.</summary>
    Online,

    /// <summary>The last read failed; <see cref="ControllerState.Status"/> may still hold an older status.</summary>
    Offline,
}

/// <summary>Why the last read or command failed.</summary>
/// <param name="Kind">Error kind, e.g. "Unreachable", "Timeout", "WriteUnconfirmed".</param>
/// <param name="Message">English description.</param>
/// <param name="At">When it failed.</param>
public sealed record ControllerError(string Kind, string Message, DateTimeOffset At);

/// <summary>What the server knows about the unit; pushed to clients whenever it changes.</summary>
/// <param name="Connection">Whether the unit answers.</param>
/// <param name="Unit">The configured unit; null while not configured or before it was identified.</param>
/// <param name="Status">The last status read; may be older than the last poll when <see cref="Connection"/> is offline.</param>
/// <param name="LastError">Why the last read failed; null after a successful read.</param>
/// <param name="PollIntervalSeconds">How often the server reads the unit; clients can treat older statuses as stale.</param>
/// <param name="Simulated">Whether the server runs the demo simulator instead of a real unit.</param>
/// <param name="UnitConfigurable">Whether the unit address can be changed through the web UI or API; false in simulator mode.</param>
public sealed record ControllerState(
    ConnectionState Connection,
    UnitIdentity? Unit,
    VentilationStatus? Status,
    ControllerError? LastError,
    int PollIntervalSeconds,
    bool Simulated,
    bool UnitConfigurable);

/// <summary>Request to set the fan level.</summary>
/// <param name="Level">Fan level 0-4; 0 switches the fans off.</param>
public sealed record FanLevelRequest([property: Description("Fan level 0-4; 0 switches the fans off.")] int Level);

/// <summary>Request to start a party or quiet program.</summary>
/// <param name="DurationMinutes">Run time in minutes, 5-180.</param>
public sealed record ProgramStartRequest([property: Description("Run time in minutes, 5-180.")] int DurationMinutes);

/// <summary>Request to set the filter change interval.</summary>
/// <param name="Months">Interval in months, 1-12.</param>
public sealed record FilterIntervalRequest([property: Description("Interval in months, 1-12.")] int Months);

/// <summary>Request to use the unit at an address.</summary>
/// <param name="Host">IP address or host name of the unit.</param>
public sealed record ConfigureUnitRequest([property: Description("IP address or host name of the unit.")] string Host);

/// <summary>Request to pair a device with a pairing code shown in the web UI.</summary>
/// <param name="Code">The one-time pairing code.</param>
/// <param name="DeviceName">Name shown in the web UI's device list, e.g. "Pixel 9".</param>
public sealed record PairingRequest(
    [property: Description("The one-time pairing code from the web UI.")] string Code,
    [property: Description("Name shown in the web UI's device list, e.g. \"Pixel 9\".")] string DeviceName);

/// <summary>Result of a successful pairing.</summary>
/// <param name="DeviceId">Id of the paired device.</param>
/// <param name="DeviceName">Name as stored.</param>
/// <param name="Token">Bearer token for all further requests; shown only once, store it securely.</param>
public sealed record PairingResponse(Guid DeviceId, string DeviceName, string Token)
{
    /// <summary>When the server created this pairing; absent on older servers.</summary>
    public DateTimeOffset? PairedAt { get; init; }
}

/// <summary>The calling device's pairing as stored on the server.</summary>
/// <param name="DeviceId">Id of the device.</param>
/// <param name="DeviceName">Name in the web UI's device list.</param>
/// <param name="PairedAt">When the pairing was created.</param>
public sealed record PairingInfo(Guid DeviceId, string DeviceName, DateTimeOffset PairedAt);

/// <summary>JSON settings used by the API, the SignalR hub and the app.</summary>
public static class ContractJson
{
    /// <summary>camelCase properties and enums as strings.</summary>
    public static readonly JsonSerializerOptions Options = Configure(new JsonSerializerOptions(JsonSerializerDefaults.Web));

    /// <summary>Applies the settings to existing options, e.g. those of ASP.NET Core.</summary>
    /// <param name="options">Options to change.</param>
    /// <returns>The same options.</returns>
    public static JsonSerializerOptions Configure(JsonSerializerOptions options)
    {
        options.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
        options.Converters.Add(new JsonStringEnumConverter());
        return options;
    }
}
