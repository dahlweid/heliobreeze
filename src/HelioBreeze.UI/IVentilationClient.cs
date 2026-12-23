using HelioBreeze.Contracts;

namespace HelioBreeze.UI;

/// <summary>
/// What the UI components need from the controller server: its current state, pushed changes and the actions a user can
/// trigger. The web UI uses the server's controller directly; the app talks to the HTTP API.
/// </summary>
/// <remarks>Every method throws <see cref="VentilationClientException"/> for failures the user should see.</remarks>
public interface IVentilationClient
{
    /// <summary>The last known state; null until the first state arrived.</summary>
    ControllerState? State { get; }

    /// <summary>Raised whenever <see cref="State"/> changes, on any thread.</summary>
    event Action<ControllerState>? StateChanged;

    /// <summary>Executes a command on the unit.</summary>
    /// <param name="command">The requested change.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>What reading the unit back showed.</returns>
    Task<CommandOutcome> ExecuteAsync(VentilationCommand command, CancellationToken cancellationToken = default);

    /// <summary>Searches the server's home network for ventilation units; takes up to about a minute.</summary>
    /// <param name="cancellationToken">Cancels the search.</param>
    /// <returns>The units found.</returns>
    Task<IReadOnlyList<UnitIdentity>> DiscoverAsync(CancellationToken cancellationToken = default);

    /// <summary>Makes the server use the unit at an address after checking that it answers.</summary>
    /// <param name="host">IP address or host name.</param>
    /// <param name="cancellationToken">Cancels the check.</param>
    /// <returns>What the unit reports about itself.</returns>
    Task<UnitIdentity> ConfigureUnitAsync(string host, CancellationToken cancellationToken = default);

    /// <summary>Reads the unit's weekly ventilation program, cached by the server.</summary>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The program, or null while reading it is not set up (no unit password stored).</returns>
    Task<WeeklySchedule?> GetScheduleAsync(CancellationToken cancellationToken = default);
}

/// <summary>A failure to show to the user.</summary>
/// <param name="code">
/// Stable code: the API's problem codes (e.g. "unreachable", "write_unconfirmed"), or "network" and "unauthorized" for
/// failures reaching the server.
/// </param>
/// <param name="message">English description.</param>
/// <param name="innerException">The underlying exception, if any.</param>
public sealed class VentilationClientException(string code, string message, Exception? innerException = null)
    : Exception(message, innerException)
{
    /// <summary>The server cannot be reached.</summary>
    public const string Network = "network";

    /// <summary>The server rejected the device token; the app must be paired again.</summary>
    public const string Unauthorized = "unauthorized";

    /// <summary>Stable code.</summary>
    public string Code { get; } = code;
}
