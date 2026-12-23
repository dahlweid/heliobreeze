namespace HelioBreeze.App.Services;

/// <summary>
/// Pairing links opened from outside the app, e.g. by scanning the QR code with the system camera. The platform code
/// passes them in; the pairing page picks them up.
/// </summary>
public static class AppLinks
{
    private static string? _pending;

    /// <summary>Raised when a link arrives while the app runs.</summary>
    public static event Action? Received;

    /// <summary>Whether a link is waiting for the pairing panel.</summary>
    public static bool HasPending => Volatile.Read(ref _pending) is not null;

    /// <summary>Hands over a link opened from outside.</summary>
    /// <param name="link">The link text.</param>
    public static void Receive(string link)
    {
        Volatile.Write(ref _pending, link);
        Received?.Invoke();
    }

    /// <summary>Takes the pending link, if any.</summary>
    /// <returns>The link, or null.</returns>
    public static string? Take() => Interlocked.Exchange(ref _pending, null);
}
