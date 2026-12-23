using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using HelioBreeze.Contracts;
using HelioBreeze.UI;

namespace HelioBreeze.Client;

/// <summary>What the app stores after pairing; everything needed to talk to the server.</summary>
/// <param name="Server">Base URL of the server's API, e.g. https://heliobreeze.example.com.</param>
/// <param name="DeviceId">Id of this device on the server.</param>
/// <param name="DeviceName">Name shown in the server's device list.</param>
/// <param name="Token">Bearer token; keep it in secure storage.</param>
public sealed record ServerConnection(Uri Server, Guid DeviceId, string DeviceName, string Token)
{
    /// <summary>Server-recorded pairing time; unknown for pairings created before it was returned.</summary>
    public DateTimeOffset? PairedAt { get; init; }

    /// <summary>Optional local display name, independent of the device name on the server.</summary>
    public string? InstallationName { get; init; }
}

/// <summary>Pairs the app with a server.</summary>
public static class PairingClient
{
    /// <summary>Exchanges a pairing code for a device token.</summary>
    /// <param name="server">Base URL of the server, e.g. from a scanned <see cref="PairingLink"/>.</param>
    /// <param name="code">The one-time code shown in the web UI.</param>
    /// <param name="deviceName">Name for the server's device list.</param>
    /// <param name="handler">HTTP handler, e.g. a test server's; null for the default.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The connection to store.</returns>
    /// <exception cref="VentilationClientException">Pairing failed, e.g. "invalid_code", "too_many_devices" or "network".</exception>
    public static async Task<ServerConnection> PairAsync(
        Uri server, string code, string deviceName, HttpMessageHandler? handler = null, CancellationToken cancellationToken = default)
    {
        using var http = ApiHttp.Create(server, token: null, handler);
        var response = await ApiHttp.SendAsync<PairingResponse>(
            () => http.PostAsJsonAsync("api/v1/pairing", new PairingRequest(code, deviceName), ContractJson.Options, cancellationToken),
            cancellationToken);
        return new ServerConnection(http.BaseAddress!, response.DeviceId, response.DeviceName, response.Token) { PairedAt = response.PairedAt };
    }
}

/// <summary>HTTP plumbing shared by the API clients: base address, token and error translation.</summary>
internal static class ApiHttp
{
    /// <summary>Commands read the unit back and a network search takes up to a minute, so requests may take long.</summary>
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(120);

    /// <summary>Creates an HTTP client for the server.</summary>
    public static HttpClient Create(Uri server, string? token, HttpMessageHandler? handler)
    {
        var http = handler is null ? new HttpClient() : new HttpClient(handler, disposeHandler: false);
        http.BaseAddress = WithTrailingSlash(server);
        http.Timeout = Timeout;
        if (token is not null)
            http.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
        return http;
    }

    /// <summary>The server URL with a trailing slash, so relative API paths are appended.</summary>
    public static Uri WithTrailingSlash(Uri server) =>
        server.AbsoluteUri.EndsWith('/') ? server : new Uri(server.AbsoluteUri + "/");

    /// <summary>Sends a request and reads the JSON answer.</summary>
    /// <exception cref="VentilationClientException">The request failed; see <see cref="VentilationClientException.Code"/>.</exception>
    public static async Task<T> SendAsync<T>(Func<Task<HttpResponseMessage>> send, CancellationToken cancellationToken)
    {
        using var response = await SendAsync(send, cancellationToken);
        return await response.Content.ReadFromJsonAsync<T>(ContractJson.Options, cancellationToken)
            ?? throw new VentilationClientException(VentilationClientException.Network, "The server sent an empty answer.");
    }

    /// <summary>Sends a request and checks its status.</summary>
    /// <exception cref="VentilationClientException">The request failed; see <see cref="VentilationClientException.Code"/>.</exception>
    public static async Task<HttpResponseMessage> SendAsync(Func<Task<HttpResponseMessage>> send, CancellationToken cancellationToken)
    {
        HttpResponseMessage response;
        try
        {
            response = await send();
        }
        catch (HttpRequestException ex)
        {
            throw new VentilationClientException(VentilationClientException.Network, ex.Message, ex);
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw new VentilationClientException(VentilationClientException.Network, "The server did not answer in time.", ex);
        }

        if (response.IsSuccessStatusCode)
            return response;

        using (response)
            throw await ToExceptionAsync(response, cancellationToken);
    }

    /// <summary>Turns an error response into an exception, using the problem details' <c>code</c> when present.</summary>
    private static async Task<VentilationClientException> ToExceptionAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        if (response.StatusCode == HttpStatusCode.Unauthorized)
            return new VentilationClientException(VentilationClientException.Unauthorized, "The server does not accept this device any more.");

        if (response.Content.Headers.ContentType?.MediaType == "application/problem+json")
        {
            try
            {
                using var problem = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);
                var root = problem.RootElement;
                var detail = root.TryGetProperty("detail", out var d) && d.ValueKind == JsonValueKind.String ? d.GetString()
                    : root.TryGetProperty("title", out var t) ? t.GetString() : null;
                if (root.TryGetProperty("code", out var code) && code.ValueKind == JsonValueKind.String)
                    return new VentilationClientException(code.GetString()!, detail ?? code.GetString()!);
                return new VentilationClientException($"http_{(int)response.StatusCode}", detail ?? response.ReasonPhrase ?? "Request failed.");
            }
            catch (JsonException)
            {
                // Fall through: treat a broken problem document like any other failed response.
            }
        }

        // Anything else comes from in between, e.g. Cloudflare when the server is down.
        return new VentilationClientException(VentilationClientException.Network, $"The server answered {(int)response.StatusCode} {response.ReasonPhrase}.");
    }
}
