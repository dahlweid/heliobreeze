using HelioBreeze.Server.Pairing;
using HelioBreeze.Server.Unit;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace HelioBreeze.Server.Api;

/// <summary>
/// SignalR hub at <c>/api/v1/hub</c>. Clients receive <c>state</c> with a <see cref="Contracts.ControllerState"/> right
/// after connecting and after every change. Commands go through the HTTP API, not the hub.
/// </summary>
/// <param name="controller">Source of the state.</param>
[Authorize(AuthenticationSchemes = DeviceTokenHandler.SchemeName)]
public sealed class StateHub(VentilationController controller) : Hub
{
    /// <summary>Name of the client method receiving the state.</summary>
    public const string StateMethod = "state";

    /// <inheritdoc />
    public override Task OnConnectedAsync() => Clients.Caller.SendAsync(StateMethod, controller.State);
}

/// <summary>Forwards every state change of the controller to all hub clients.</summary>
/// <param name="controller">Source of the state.</param>
/// <param name="hub">Hub clients.</param>
/// <param name="logger">Logger for failed sends.</param>
internal sealed class StateBroadcaster(VentilationController controller, IHubContext<StateHub> hub, ILogger<StateBroadcaster> logger) : IHostedService
{
    /// <inheritdoc />
    public Task StartAsync(CancellationToken cancellationToken)
    {
        controller.StateChanged += Broadcast;
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task StopAsync(CancellationToken cancellationToken)
    {
        controller.StateChanged -= Broadcast;
        return Task.CompletedTask;
    }

    /// <summary>Sends the state without blocking the controller.</summary>
    private void Broadcast(Contracts.ControllerState state) =>
        _ = hub.Clients.All.SendAsync(StateHub.StateMethod, state).ContinueWith(
            t => logger.LogWarning(t.Exception, "Sending the state to hub clients failed"), TaskContinuationOptions.OnlyOnFaulted);
}
