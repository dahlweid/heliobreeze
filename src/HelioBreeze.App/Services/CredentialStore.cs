using System.Text.Json;
using HelioBreeze.Client;
using HelioBreeze.Contracts;

namespace HelioBreeze.App.Services;

/// <summary>
/// Keeps the pairing in the platform's secure storage (Android Keystore, iOS Keychain) and the last state in preferences,
/// so the home-screen widget can draw immediately and works without the app running.
/// </summary>
public static class CredentialStore
{
    private const string ConnectionKey = "server_connection";
    private const string StateKey = "last_state";

    /// <summary>Loads the stored pairing.</summary>
    /// <returns>The connection, or null when the app is not paired.</returns>
    public static async Task<ServerConnection?> LoadAsync()
    {
        try
        {
            var json = await SecureStorage.Default.GetAsync(ConnectionKey);
            return json is null ? null : JsonSerializer.Deserialize<ServerConnection>(json, ContractJson.Options);
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or System.Security.SecurityException)
        {
            // Unreadable after a backup restore or key change: pair again.
            SecureStorage.Default.Remove(ConnectionKey);
            return null;
        }
    }

    /// <summary>Stores a pairing.</summary>
    /// <param name="connection">The connection.</param>
    /// <returns>A task completing when stored.</returns>
    public static Task SaveAsync(ServerConnection connection) =>
        SecureStorage.Default.SetAsync(ConnectionKey, JsonSerializer.Serialize(connection, ContractJson.Options));

    /// <summary>Forgets the pairing and the cached state.</summary>
    public static void Clear()
    {
        SecureStorage.Default.Remove(ConnectionKey);
        ClearState();
    }

    /// <summary>Discards readings from a previous pairing without touching the stored credentials.</summary>
    public static void ClearState() => Preferences.Default.Remove(StateKey);

    /// <summary>The last state seen by the app or the widget.</summary>
    /// <returns>The state, or null.</returns>
    public static ControllerState? LoadState()
    {
        var json = Preferences.Default.Get<string?>(StateKey, null);
        try
        {
            return json is null ? null : JsonSerializer.Deserialize<ControllerState>(json, ContractJson.Options);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Remembers the last state.</summary>
    /// <param name="state">The state.</param>
    public static void SaveState(ControllerState state) =>
        Preferences.Default.Set(StateKey, JsonSerializer.Serialize(state, ContractJson.Options));
}
