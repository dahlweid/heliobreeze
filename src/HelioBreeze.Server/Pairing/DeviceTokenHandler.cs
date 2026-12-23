using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace HelioBreeze.Server.Pairing;

/// <summary>Authenticates API requests with a device token from <see cref="PairingService"/>.</summary>
/// <remarks>
/// The token comes from <c>Authorization: Bearer …</c>. WebSocket connections to the SignalR hub cannot send headers from
/// every client, so the hub also accepts it as <c>access_token</c> query parameter.
/// </remarks>
/// <param name="options">Scheme options.</param>
/// <param name="logger">Logger factory.</param>
/// <param name="encoder">URL encoder.</param>
/// <param name="pairing">Token store.</param>
public sealed class DeviceTokenHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder, PairingService pairing)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    /// <summary>Name of the scheme.</summary>
    public const string SchemeName = "DeviceToken";

    /// <summary>Claim holding the device id.</summary>
    public const string DeviceIdClaim = "device_id";

    /// <summary>Path of the SignalR hub, where the query parameter is accepted.</summary>
    public const string HubPath = "/api/v1/hub";

    /// <inheritdoc />
    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        string? token = null;
        var header = Request.Headers.Authorization.ToString();
        if (header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            token = header["Bearer ".Length..].Trim();
        else if (Request.Path.StartsWithSegments(HubPath))
            token = Request.Query["access_token"];

        if (string.IsNullOrEmpty(token))
            return Task.FromResult(AuthenticateResult.NoResult());
        if (pairing.Authenticate(token) is not { } device)
            return Task.FromResult(AuthenticateResult.Fail("Unknown or revoked device token."));

        var identity = new ClaimsIdentity(
            [new Claim(DeviceIdClaim, device.Id.ToString()), new Claim(ClaimTypes.Name, device.Name)], SchemeName);
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName)));
    }
}
