using System.Net.Sockets;

namespace HelioBreeze.Device;

/// <summary>Reads and writes easyControls variables over Modbus TCP (see <see cref="HeliosProtocol"/>).</summary>
/// <remarks>
/// Each call opens its own connection and closes it afterwards. Calls are serialized, because the protocol keeps the
/// requested variable as state on the unit.
/// </remarks>
/// <param name="host">IP or host name of the unit.</param>
/// <param name="options">Port, unit id and timeout.</param>
public sealed class HeliosModbusClient(string host, HeliosConnectionOptions options) : IHeliosTransport
{
    /// <summary>Serializes sessions with the unit.</summary>
    private readonly SemaphoreSlim _gate = new(1, 1);

    /// <summary>Last used Modbus transaction id.</summary>
    private ushort _transactionId;

    /// <inheritdoc />
    public string Host => host;

    /// <inheritdoc />
    public Task<IReadOnlyDictionary<string, string>> ReadAsync(IReadOnlyList<string> variables, CancellationToken cancellationToken) =>
        SessionAsync<IReadOnlyDictionary<string, string>>(async stream =>
        {
            var values = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var variable in variables)
            {
                try
                {
                    await RequestAsync(stream, HeliosProtocol.BuildWrite(Next(), options.UnitId, HeliosProtocol.EncodeText(variable)), cancellationToken);
                    var pdu = await RequestAsync(stream, HeliosProtocol.BuildRead(Next(), options.UnitId, HeliosProtocol.ReadRegisterCount), cancellationToken);
                    if (pdu.Length < 2)
                        throw new HeliosException(HeliosErrorKind.Protocol, "Helios unit sent an empty read response.");
                    values[variable] = HeliosProtocol.DecodeValue(variable, pdu.AsSpan(2, Math.Min(pdu[1], pdu.Length - 2)));
                }
                catch (HeliosException ex) when (variable == HeliosVariables.BypassOpen && ex.ModbusExceptionCode is 2 or 3)
                {
                    // Illegal address/value: this firmware does not expose the optional bypass state.
                }
            }

            return values;
        }, cancellationToken);

    /// <inheritdoc />
    public Task WriteAsync(IReadOnlyList<(string Variable, string Value)> assignments, CancellationToken cancellationToken) =>
        SessionAsync(async stream =>
        {
            foreach (var (variable, value) in assignments)
                await RequestAsync(stream, HeliosProtocol.BuildWrite(Next(), options.UnitId, HeliosProtocol.EncodeText($"{variable}={value}")), cancellationToken);
            return true;
        }, cancellationToken);

    /// <summary>Opens a connection, runs the session and maps network failures to <see cref="HeliosException"/>.</summary>
    private async Task<T> SessionAsync<T>(Func<NetworkStream, Task<T>> session, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        var connected = false;
        try
        {
            using var tcp = new TcpClient { NoDelay = true };
            using (var connectTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
            {
                connectTimeout.CancelAfter(options.EffectiveRequestTimeout);
                await tcp.ConnectAsync(host, options.Port, connectTimeout.Token);
            }

            connected = true;
            await using var stream = tcp.GetStream();
            return await session(stream);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw connected
                ? new HeliosException(HeliosErrorKind.Timeout, $"Helios unit at {host} did not respond in time.")
                : new HeliosException(HeliosErrorKind.Unreachable, $"Helios unit at {host} did not accept a connection in time.");
        }
        catch (Exception ex) when (ex is SocketException or IOException)
        {
            throw connected
                ? new HeliosException(HeliosErrorKind.Protocol, $"Connection to the Helios unit at {host} was lost ({ex.Message}).", ex)
                : new HeliosException(HeliosErrorKind.Unreachable, $"Helios unit at {host} is unreachable ({ex.Message}).", ex);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Sends one frame and waits for its response, bounded by the timeout.</summary>
    private async Task<byte[]> RequestAsync(NetworkStream stream, byte[] frame, CancellationToken cancellationToken)
    {
        using var requestTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        requestTimeout.CancelAfter(options.EffectiveRequestTimeout);
        await stream.WriteAsync(frame, requestTimeout.Token);
        var transactionId = (ushort)((frame[0] << 8) | frame[1]);
        return await HeliosProtocol.ReadResponseAsync(stream, transactionId, requestTimeout.Token);
    }

    /// <summary>Returns the next transaction id.</summary>
    private ushort Next() => unchecked(++_transactionId);
}
