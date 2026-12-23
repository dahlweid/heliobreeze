namespace HelioBreeze.Device;

/// <summary>Exchanges easyControls variables with a unit. Implemented by <see cref="HeliosModbusClient"/> and the simulator.</summary>
/// <remarks>
/// Each call is one session: implementations must not interleave the requests of concurrent calls, because the unit keeps
/// the requested variable as state between the write and read of a read pair.
/// </remarks>
public interface IHeliosTransport
{
    /// <summary>The address of the unit, for messages.</summary>
    string Host { get; }

    /// <summary>Reads several variables in one session.</summary>
    /// <param name="variables">Variable names such as "v00104".</param>
    /// <param name="cancellationToken">Cancels the session.</param>
    /// <returns>The raw value text per variable, omitting unsupported optional variables.</returns>
    /// <exception cref="HeliosException">The unit is unreachable, times out or answers unexpectedly.</exception>
    Task<IReadOnlyDictionary<string, string>> ReadAsync(IReadOnlyList<string> variables, CancellationToken cancellationToken);

    /// <summary>Writes several variables in one session, in the given order.</summary>
    /// <param name="assignments">Variable names and the value text to write.</param>
    /// <param name="cancellationToken">Cancels the session.</param>
    /// <returns>A task completing when every write was acknowledged.</returns>
    /// <exception cref="HeliosException">
    /// <see cref="HeliosErrorKind.Unreachable"/> when nothing was sent; any other kind when the session failed after connecting.
    /// </exception>
    Task WriteAsync(IReadOnlyList<(string Variable, string Value)> assignments, CancellationToken cancellationToken);
}

/// <summary>How to reach a unit over Modbus TCP.</summary>
/// <param name="Port">Modbus TCP port; easyControls uses 502.</param>
/// <param name="UnitId">Modbus unit id; easyControls always uses 180.</param>
/// <param name="RequestTimeout">Maximum time for connecting and for each request.</param>
public sealed record HeliosConnectionOptions(int Port = 502, byte UnitId = 180, TimeSpan RequestTimeout = default)
{
    /// <summary>Timeout used when <see cref="RequestTimeout"/> is not set.</summary>
    public static readonly TimeSpan DefaultRequestTimeout = TimeSpan.FromSeconds(5);

    /// <summary>The request timeout, falling back to <see cref="DefaultRequestTimeout"/>.</summary>
    public TimeSpan EffectiveRequestTimeout => RequestTimeout > TimeSpan.Zero ? RequestTimeout : DefaultRequestTimeout;
}
