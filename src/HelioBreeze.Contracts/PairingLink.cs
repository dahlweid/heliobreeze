namespace HelioBreeze.Contracts;

/// <summary>The link encoded in the pairing QR code: <c>heliobreeze://pair?server=…&amp;code=…</c>.</summary>
/// <param name="Server">Base URL of the server's API, e.g. https://heliobreeze.example.com.</param>
/// <param name="Code">One-time pairing code.</param>
public sealed record PairingLink(Uri Server, string Code)
{
    /// <summary>URI scheme registered by the app.</summary>
    public const string Scheme = "heliobreeze";

    /// <summary>Formats the link.</summary>
    /// <returns>The link as text.</returns>
    public override string ToString() =>
        $"{Scheme}://pair?server={Uri.EscapeDataString(Server.ToString().TrimEnd('/'))}&code={Uri.EscapeDataString(Code)}";

    /// <summary>Parses a scanned link.</summary>
    /// <param name="text">The scanned text.</param>
    /// <param name="link">The link, when valid.</param>
    /// <returns>Whether the text is a pairing link with an https (or, for local tests, http) server.</returns>
    public static bool TryParse(string? text, out PairingLink? link)
    {
        link = null;
        if (!Uri.TryCreate(text, UriKind.Absolute, out var uri) || uri.Scheme != Scheme || uri.Host != "pair")
            return false;

        string? server = null, code = null;
        foreach (var part in uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var pair = part.Split('=', 2);
            var value = pair.Length == 2 ? Uri.UnescapeDataString(pair[1]) : string.Empty;
            if (pair[0] == "server")
                server = value;
            else if (pair[0] == "code")
                code = value;
        }

        if (string.IsNullOrWhiteSpace(code) || !Uri.TryCreate(server, UriKind.Absolute, out var serverUri)
            || serverUri.Scheme is not ("https" or "http"))
            return false;
        link = new PairingLink(serverUri, code);
        return true;
    }
}
