using HelioBreeze.Client;
using HelioBreeze.Contracts;
using HelioBreeze.UI;
using Microsoft.AspNetCore.Http.Connections;
using System.Text.Json;

namespace HelioBreeze.Server.Tests;

/// <summary>Tests the app's API client against the real server with the simulator.</summary>
public sealed class ClientTests : IAsyncDisposable
{
    private readonly ServerFactory _factory = new();

    public async ValueTask DisposeAsync()
    {
        await _factory.DisposeAsync();
        Directory.Delete(_factory.DataDirectory, recursive: true);
    }

    [Fact]
    public async Task PairedClient_ReceivesLiveStateAndExecutesCommands()
    {
        await using var client = await PairedClientAsync();
        var online = WaitFor(client, s => s.Connection == ConnectionState.Online);

        await client.StartAsync();
        await online;
        Assert.True(client.IsConnected);
        Assert.False(client.State!.Status!.Bypass.IsOpen);

        var level = await client.ExecuteAsync(new SetFanLevel(3));
        var party = await client.ExecuteAsync(new StartProgram(ProgramKind.Party, 30));

        Assert.Equal(CommandVerification.Confirmed, level.Verification);
        Assert.Equal(CommandVerification.Confirmed, party.Verification);
        Assert.True(client.State!.Status!.Party.Active);
        Assert.Equal(OperatingMode.Manual, client.State.Status.Mode);
    }

    [Fact]
    public async Task Errors_CarryTheApiCodes()
    {
        var pairing = await Assert.ThrowsAsync<VentilationClientException>(() =>
            PairingClient.PairAsync(_factory.Server.BaseAddress, "WRONG123", "Phone", _factory.Server.CreateHandler()));
        await using var client = await PairedClientAsync();
        var limit = await Assert.ThrowsAsync<VentilationClientException>(() => client.ExecuteAsync(new SetFanLevel(5)));
        var locked = await Assert.ThrowsAsync<VentilationClientException>(() => client.ConfigureUnitAsync("192.168.1.50"));

        await client.UnpairAsync();
        var revoked = await Assert.ThrowsAsync<VentilationClientException>(() => client.GetStateAsync());

        Assert.Equal(
            ["invalid_code", "invalid_command", "configuration_locked", VentilationClientException.Unauthorized],
            [pairing.Code, limit.Code, locked.Code, revoked.Code]);
    }

    [Fact]
    public async Task GetPairing_ReturnsTheStoredPairingUntilRevoked()
    {
        await using var client = await PairedClientAsync();
        var device = Assert.Single(_factory.Pairing.Devices);

        var info = await client.GetPairingAsync();
        await client.UnpairAsync();
        var revoked = await Assert.ThrowsAsync<VentilationClientException>(() => client.GetPairingAsync());

        Assert.Equal(new PairingInfo(device.Id, "Test phone", device.PairedAt), info);
        Assert.Equal(VentilationClientException.Unauthorized, revoked.Code);
    }

    [Fact]
    public async Task UnreachableServer_IsANetworkError()
    {
        await using var client = new ApiVentilationClient(new ServerConnection(new Uri("http://127.0.0.1:9"), Guid.NewGuid(), "Phone", "token"));

        var error = await Assert.ThrowsAsync<VentilationClientException>(() => client.GetStateAsync());

        Assert.Equal(VentilationClientException.Network, error.Code);
    }

    [Fact]
    public void PairingMetadata_RemainsCompatibleWithOlderServersAndStoredConnections()
    {
        const string deviceId = "3f2a91c4-a999-42b9-b27c-8497a4c938f5";
        var response = JsonSerializer.Deserialize<PairingResponse>(
            $$"""{"deviceId":"{{deviceId}}","deviceName":"Phone","token":"test-token"}""", ContractJson.Options)!;
        var saved = JsonSerializer.Deserialize<ServerConnection>(
            $$"""{"server":"https://heliobreeze.example/","deviceId":"{{deviceId}}","deviceName":"Phone","token":"test-token"}""", ContractJson.Options)!;

        Assert.Null(response.PairedAt);
        Assert.Null(saved.PairedAt);
        Assert.Null(saved.InstallationName);
        var renamed = saved with { InstallationName = "House" };
        var loaded = JsonSerializer.Deserialize<ServerConnection>(JsonSerializer.Serialize(renamed, ContractJson.Options), ContractJson.Options)!;
        Assert.Equal(renamed, loaded);
        Assert.Equal("Phone", loaded.DeviceName);
        Assert.Equal(response.DeviceId, loaded.DeviceId);
    }

    private async Task<ApiVentilationClient> PairedClientAsync()
    {
        var connection = await PairingClient.PairAsync(
            _factory.Server.BaseAddress, _factory.Pairing.CreateInvitation().Code, "Test phone", _factory.Server.CreateHandler());
        var device = Assert.Single(_factory.Pairing.Devices);
        Assert.Equal((device.Id, "Test phone", (DateTimeOffset?)device.PairedAt), (connection.DeviceId, connection.DeviceName, connection.PairedAt));
        return new ApiVentilationClient(connection, _factory.Server.CreateHandler(), hub => hub.Transports = HttpTransportType.LongPolling);
    }

    private static Task WaitFor(ApiVentilationClient client, Func<ControllerState, bool> predicate)
    {
        var done = new TaskCompletionSource();
        client.StateChanged += state =>
        {
            if (predicate(state))
                done.TrySetResult();
        };
        return done.Task.WaitAsync(TimeSpan.FromSeconds(15));
    }
}
