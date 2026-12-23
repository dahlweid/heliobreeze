namespace HelioBreeze.Device.Simulation;

/// <summary>Connects a <see cref="HeliosUnit"/> to a <see cref="SimulatedEasyControls"/> without any network traffic.</summary>
/// <param name="unit">The simulated unit.</param>
/// <param name="latencyPerVariable">Delay per variable, to make the demo feel like a real unit (around 100 ms each).</param>
public sealed class SimulatedTransport(SimulatedEasyControls unit, TimeSpan latencyPerVariable = default) : IHeliosTransport
{
    /// <summary>Serializes sessions like the real client.</summary>
    private readonly SemaphoreSlim _gate = new(1, 1);

    /// <inheritdoc />
    public string Host => "simulator";

    /// <inheritdoc />
    public async Task<IReadOnlyDictionary<string, string>> ReadAsync(IReadOnlyList<string> variables, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var values = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var variable in variables)
            {
                await DelayAsync(cancellationToken);
                values[variable] = unit.Read(variable);
            }

            return values;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <inheritdoc />
    public async Task WriteAsync(IReadOnlyList<(string Variable, string Value)> assignments, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            foreach (var (variable, value) in assignments)
            {
                await DelayAsync(cancellationToken);
                if (!unit.Write(variable, value))
                    throw new HeliosException(HeliosErrorKind.Protocol, $"Helios unit rejected the request (Modbus exception 3) for {variable}={value}.");
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Waits the configured latency, if any.</summary>
    private Task DelayAsync(CancellationToken cancellationToken) =>
        latencyPerVariable > TimeSpan.Zero ? Task.Delay(latencyPerVariable, cancellationToken) : Task.CompletedTask;
}
