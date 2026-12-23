using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace HelioBreeze.Device.Discovery;

/// <summary>IPv4 subnet helpers for the network search.</summary>
public static class Subnets
{
    /// <summary>Smallest accepted prefix length; larger subnets (more than 1022 hosts) are rejected to keep searches short.</summary>
    public const int MinPrefixLength = 22;

    /// <summary>Prefix length used for subnets derived from a single address.</summary>
    public const int DefaultPrefixLength = 24;

    /// <summary>Returns the /24 subnet of an address, e.g. the NAS's LAN address when running in Docker.</summary>
    /// <param name="address">An IPv4 address.</param>
    /// <returns>The subnet in CIDR notation.</returns>
    /// <exception cref="ArgumentException">The text is not an IPv4 address.</exception>
    public static string Of(string address)
    {
        if (!IPAddress.TryParse(address.Trim(), out var ip) || ip.AddressFamily != AddressFamily.InterNetwork)
            throw new ArgumentException($"'{address}' is not an IPv4 address.", nameof(address));
        return ToCidr(ToUInt32(ip), DefaultPrefixLength);
    }

    /// <summary>Returns the private IPv4 subnets of this machine's active network interfaces, narrowed to at most /24 each.</summary>
    /// <remarks>Inside a Docker bridge network this only finds the container network; pass the host's LAN address instead.</remarks>
    /// <returns>Subnets in CIDR notation.</returns>
    public static IReadOnlyList<string> Local() =>
        NetworkInterface.GetAllNetworkInterfaces()
            .Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback)
            .SelectMany(n => n.GetIPProperties().UnicastAddresses)
            .Where(a => a.Address.AddressFamily == AddressFamily.InterNetwork && IsPrivate(a.Address))
            .Select(a => ToCidr(ToUInt32(a.Address), Math.Max(a.PrefixLength, DefaultPrefixLength)))
            .Distinct()
            .ToList();

    /// <summary>Checks that subnets are valid and small enough to search.</summary>
    /// <param name="subnets">Subnets in CIDR notation; a plain address counts as /32.</param>
    /// <returns>The subnets normalized to their network address, without duplicates.</returns>
    /// <exception cref="ArgumentException">A subnet is malformed, not IPv4, or larger than /<see cref="MinPrefixLength"/>.</exception>
    public static IReadOnlyList<string> Normalize(IEnumerable<string> subnets) =>
        subnets.Where(s => !string.IsNullOrWhiteSpace(s)).Select(Parse).Select(p => ToCidr(p.Network, p.Prefix)).Distinct().ToList();

    /// <summary>Expands subnets into the host addresses to probe; network and broadcast addresses are skipped.</summary>
    /// <param name="subnets">Subnets in CIDR notation; a plain address counts as /32.</param>
    /// <returns>Distinct host addresses in ascending order.</returns>
    /// <exception cref="ArgumentException">A subnet is malformed, not IPv4, or too large.</exception>
    public static IReadOnlyList<IPAddress> ExpandHosts(IEnumerable<string> subnets)
    {
        var hosts = new SortedSet<uint>();
        foreach (var subnet in subnets)
        {
            var (network, prefix) = Parse(subnet);
            var count = 1u << (32 - prefix);
            var (first, last) = prefix <= 30 ? (1u, count - 2) : (0u, count - 1);
            for (var offset = first; offset <= last; offset++)
                hosts.Add(network + offset);
        }

        return hosts.Select(FromUInt32).ToList();
    }

    /// <summary>Parses "a.b.c.d/n" (or a plain address) into the network address and prefix length.</summary>
    private static (uint Network, int Prefix) Parse(string subnet)
    {
        var parts = subnet.Trim().Split('/');
        var prefix = 32;
        if (parts.Length > 2 || !IPAddress.TryParse(parts[0], out var address) || address.AddressFamily != AddressFamily.InterNetwork
            || (parts.Length == 2 && !int.TryParse(parts[1], out prefix)) || prefix is < 0 or > 32)
            throw new ArgumentException($"'{subnet}' is not an IPv4 subnet such as 192.168.50.0/24.", nameof(subnet));
        if (prefix < MinPrefixLength)
            throw new ArgumentException($"Subnet '{subnet}' is too large to search; use /{MinPrefixLength} or smaller (e.g. /24).", nameof(subnet));
        return (ToUInt32(address) & Mask(prefix), prefix);
    }

    /// <summary>Formats a network address with its prefix length.</summary>
    private static string ToCidr(uint address, int prefix) => $"{FromUInt32(address & Mask(prefix))}/{prefix}";

    /// <summary>Network mask for a prefix length.</summary>
    private static uint Mask(int prefix) => prefix == 0 ? 0 : uint.MaxValue << (32 - prefix);

    /// <summary>Whether an IPv4 address is in 10/8, 172.16/12 or 192.168/16.</summary>
    private static bool IsPrivate(IPAddress address)
    {
        var b = address.GetAddressBytes();
        return b[0] == 10 || (b[0] == 172 && b[1] is >= 16 and <= 31) || (b[0] == 192 && b[1] == 168);
    }

    /// <summary>Converts an IPv4 address to its numeric value.</summary>
    private static uint ToUInt32(IPAddress address)
    {
        var b = address.GetAddressBytes();
        return ((uint)b[0] << 24) | ((uint)b[1] << 16) | ((uint)b[2] << 8) | b[3];
    }

    /// <summary>Converts a numeric value to an IPv4 address.</summary>
    private static IPAddress FromUInt32(uint value) =>
        new([(byte)(value >> 24), (byte)(value >> 16), (byte)(value >> 8), (byte)value]);
}
