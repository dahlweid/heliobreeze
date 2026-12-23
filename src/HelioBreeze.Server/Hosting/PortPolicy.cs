using System.Net;
using System.Net.Sockets;

namespace HelioBreeze.Server.Hosting;

/// <summary>
/// Decides which requests each port serves. The API port is the only one the Cloudflare tunnel reaches, so it serves only
/// the API, OpenAPI document and health check. The UI port has no login and therefore only answers private addresses.
/// </summary>
internal static class PortPolicy
{
    /// <summary>Paths the API port serves.</summary>
    private static readonly string[] ApiPaths = ["/api", "/openapi", "/healthz"];

    /// <summary>Returns the status code to reject a request with, or null to let it through.</summary>
    /// <param name="options">Port configuration.</param>
    /// <param name="localPort">Port the request arrived on; other ports (e.g. tests) are not restricted.</param>
    /// <param name="path">Request path.</param>
    /// <param name="remote">Client address.</param>
    /// <returns>404 for non-API paths on the API port, 403 for public clients on the UI port, else null.</returns>
    public static int? Reject(ControllerOptions options, int localPort, PathString path, IPAddress? remote)
    {
        if (localPort == options.ApiPort)
            return ApiPaths.Any(p => path.StartsWithSegments(p)) ? null : StatusCodes.Status404NotFound;
        if (localPort == options.UiPort)
            return remote is not null && IsPrivate(remote) ? null : StatusCodes.Status403Forbidden;
        return null;
    }

    /// <summary>Whether an address is loopback, RFC 1918, link-local or an IPv6 unique local address.</summary>
    /// <param name="address">The address.</param>
    /// <returns>True for home-network addresses.</returns>
    public static bool IsPrivate(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6)
            address = address.MapToIPv4();
        if (IPAddress.IsLoopback(address))
            return true;
        if (address.AddressFamily == AddressFamily.InterNetwork)
        {
            var b = address.GetAddressBytes();
            return b[0] == 10 || (b[0] == 172 && b[1] is >= 16 and <= 31) || (b[0] == 192 && b[1] == 168) || (b[0] == 169 && b[1] == 254);
        }

        return address.IsIPv6LinkLocal || address.IsIPv6UniqueLocal;
    }

    /// <summary>Applies <see cref="Reject"/> to every request.</summary>
    /// <param name="app">The application.</param>
    /// <param name="options">Port configuration.</param>
    public static void UsePortPolicy(this IApplicationBuilder app, ControllerOptions options) =>
        app.Use(async (context, next) =>
        {
            if (Reject(options, context.Connection.LocalPort, context.Request.Path, context.Connection.RemoteIpAddress) is { } status)
            {
                context.Response.StatusCode = status;
                return;
            }

            await next(context);
        });
}
