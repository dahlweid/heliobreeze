using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using HelioBreeze.Contracts;

namespace HelioBreeze.Device.Discovery;

/// <summary>How the network search probes addresses.</summary>
/// <param name="WebPort">Port of the easyControls web interface, checked before any Modbus request.</param>
/// <param name="ConnectTimeout">How long to wait for a TCP connection before treating an address as closed.</param>
/// <param name="Parallelism">Number of addresses probed at the same time.</param>
public sealed record DiscoveryOptions(int WebPort = 80, TimeSpan ConnectTimeout = default, int Parallelism = 64)
{
    /// <summary>The connect timeout, falling back to 500 ms.</summary>
    public TimeSpan EffectiveConnectTimeout => ConnectTimeout > TimeSpan.Zero ? ConnectTimeout : TimeSpan.FromMilliseconds(500);
}

/// <summary>Finds Helios easyControls units in the home network.</summary>
/// <remarks>
/// Reading a variable over the easyControls dialect requires a register write. To avoid writing to other Modbus devices
/// (e.g. inverters or heat pumps), the search only talks Modbus to addresses whose web server identifies itself as
/// "easyControls Webserver".
/// </remarks>
/// <param name="connection">Modbus port, unit id and timeout.</param>
/// <param name="options">Probe settings.</param>
public sealed class HeliosDiscovery(HeliosConnectionOptions connection, DiscoveryOptions options)
{
    /// <summary>Marker in the HTTP Server header of easyControls units.</summary>
    public const string WebServerMarker = "easyControls";

    /// <summary>Shared client for the web server check; each request has its own timeout.</summary>
    private static readonly HttpClient Http = new() { Timeout = Timeout.InfiniteTimeSpan };

    /// <summary>Searches subnets for easyControls units.</summary>
    /// <param name="subnets">Subnets in CIDR notation (see <see cref="Subnets"/>).</param>
    /// <param name="cancellationToken">Cancels the search.</param>
    /// <returns>The identified units in address order; empty when none was found.</returns>
    /// <exception cref="ArgumentException">A subnet is invalid or too large.</exception>
    public async Task<IReadOnlyList<UnitIdentity>> DiscoverAsync(IEnumerable<string> subnets, CancellationToken cancellationToken)
    {
        var hosts = Subnets.ExpandHosts(subnets);
        var units = new ConcurrentBag<(IPAddress Address, UnitIdentity Unit)>();
        var parallel = new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, options.Parallelism), CancellationToken = cancellationToken };
        await Parallel.ForEachAsync(hosts, parallel, async (address, token) =>
        {
            if (!await IsOpenAsync(address, connection.Port, token) || !await HasEasyControlsWebServerAsync(address, token))
                return;
            try
            {
                units.Add((address, await IdentifyAsync(address.ToString(), token)));
            }
            catch (HeliosException)
            {
                // Port and web server look right, but Modbus does not answer (e.g. Modbus TCP is disabled): not usable.
            }
        });
        return units.OrderBy(u => u.Address.GetAddressBytes(), ByteOrder.Instance).Select(u => u.Unit).ToList();
    }

    /// <summary>Reads article and software version to confirm that a Helios unit answers at the address.</summary>
    /// <param name="host">IP or host name.</param>
    /// <param name="cancellationToken">Cancels the check.</param>
    /// <returns>What the unit reports.</returns>
    /// <exception cref="HeliosException">No Helios unit answers there.</exception>
    public Task<UnitIdentity> IdentifyAsync(string host, CancellationToken cancellationToken) =>
        new HeliosUnit(new HeliosModbusClient(host, connection), TimeProvider.System).IdentifyAsync(cancellationToken);

    /// <summary>Checks whether a host accepts a TCP connection on a port within the connect timeout.</summary>
    private async Task<bool> IsOpenAsync(IPAddress host, int port, CancellationToken cancellationToken)
    {
        using var tcp = new TcpClient(host.AddressFamily);
        using var attempt = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        attempt.CancelAfter(options.EffectiveConnectTimeout);
        try
        {
            await tcp.ConnectAsync(host, port, attempt.Token);
            return true;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return false;
        }
        catch (SocketException)
        {
            return false;
        }
    }

    /// <summary>Checks whether the address serves the easyControls web interface.</summary>
    private async Task<bool> HasEasyControlsWebServerAsync(IPAddress address, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(connection.EffectiveRequestTimeout);
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, new UriBuilder(Uri.UriSchemeHttp, address.ToString(), options.WebPort).Uri);
            using var response = await Http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            return response.Headers.TryGetValues("Server", out var servers)
                && servers.Any(s => s.Contains(WebServerMarker, StringComparison.OrdinalIgnoreCase));
        }
        catch (Exception ex) when (ex is HttpRequestException || (ex is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            return false;
        }
    }

    /// <summary>Orders IPv4 addresses numerically.</summary>
    private sealed class ByteOrder : IComparer<byte[]>
    {
        /// <summary>The shared instance.</summary>
        public static readonly ByteOrder Instance = new();

        /// <inheritdoc />
        public int Compare(byte[]? x, byte[]? y) => ((ReadOnlySpan<byte>)x).SequenceCompareTo(y);
    }
}
