namespace HelioBreeze.Device;

/// <summary>Why talking to the unit failed.</summary>
public enum HeliosErrorKind
{
    /// <summary>No connection could be opened; nothing was sent to the unit.</summary>
    Unreachable,

    /// <summary>The connection was open, but the unit did not answer in time.</summary>
    Timeout,

    /// <summary>The unit sent an unexpected answer or a Modbus exception, or closed the connection.</summary>
    Protocol,

    /// <summary>The command is outside the unit's limits; nothing was sent.</summary>
    InvalidCommand,

    /// <summary>Writing failed after at least one request had been sent; the unit may or may not have applied the change.</summary>
    WriteUnconfirmed,
}

/// <summary>Talking to the unit failed, or a command was rejected before sending.</summary>
/// <param name="kind">Why it failed.</param>
/// <param name="message">English description for logs and API responses.</param>
/// <param name="innerException">Underlying network or protocol error.</param>
public sealed class HeliosException(HeliosErrorKind kind, string message, Exception? innerException = null)
    : Exception(message, innerException)
{
    /// <summary>Why it failed.</summary>
    public HeliosErrorKind Kind { get; } = kind;

    internal byte? ModbusExceptionCode { get; init; }
}
