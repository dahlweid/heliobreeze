using HelioBreeze.Contracts;
using HelioBreeze.Server.Api;
using HelioBreeze.UI;

namespace HelioBreeze.Server.Unit;

/// <summary>Lets the web UI components use the controller directly, with the same error codes as the API.</summary>
/// <param name="controller">The controller.</param>
/// <param name="schedule">The weekly program cache.</param>
internal sealed class LocalVentilationClient(VentilationController controller, WeeklyScheduleCache schedule) : IVentilationClient
{
    /// <inheritdoc />
    public ControllerState? State => controller.State;

    /// <inheritdoc />
    public event Action<ControllerState>? StateChanged
    {
        add => controller.StateChanged += value;
        remove => controller.StateChanged -= value;
    }

    /// <inheritdoc />
    public Task<CommandOutcome> ExecuteAsync(VentilationCommand command, CancellationToken cancellationToken = default) =>
        Translate(() => controller.ExecuteAsync(command, cancellationToken));

    /// <inheritdoc />
    public Task<IReadOnlyList<UnitIdentity>> DiscoverAsync(CancellationToken cancellationToken = default) =>
        Translate(() => controller.DiscoverAsync(cancellationToken));

    /// <inheritdoc />
    public Task<UnitIdentity> ConfigureUnitAsync(string host, CancellationToken cancellationToken = default) =>
        Translate(() => controller.ConfigureAsync(host, cancellationToken));

    /// <inheritdoc />
    public async Task<WeeklySchedule?> GetScheduleAsync(CancellationToken cancellationToken = default)
    {
        if (!schedule.HasPassword)
            return null;
        try
        {
            return await Translate(() => schedule.GetAsync(cancellationToken));
        }
        catch (VentilationClientException ex) when (ex.Code == ControllerException.ScheduleNotConfigured)
        {
            return null;
        }
    }

    /// <summary>Runs an action and turns the server's domain exceptions into <see cref="VentilationClientException"/>.</summary>
    private static async Task<T> Translate<T>(Func<Task<T>> action)
    {
        try
        {
            return await action();
        }
        catch (Exception ex) when (ApiExceptionHandler.Map(ex) is { } mapped)
        {
            throw new VentilationClientException(mapped.Code, ex.Message, ex);
        }
    }
}
