namespace HelioBreeze.Server.Hosting;

/// <summary>Server configuration, bound from the "Controller" section (environment: <c>Controller__…</c>).</summary>
public sealed class ControllerOptions
{
    /// <summary>Name of the configuration section.</summary>
    public const string SectionName = "Controller";

    /// <summary>Directory for the unit address and paired devices; a Docker volume in production.</summary>
    public string DataDirectory { get; set; } = "data";

    /// <summary>Port for the API and SignalR hub; the only port the Cloudflare tunnel may reach.</summary>
    public int ApiPort { get; set; } = 8080;

    /// <summary>Port for the web UI; only answers requests from private addresses.</summary>
    public int UiPort { get; set; } = 8081;

    /// <summary>Public base URL of the API, encoded in pairing QR codes, e.g. https://heliobreeze.example.com.</summary>
    public Uri? PublicUrl { get; set; }

    /// <summary>How often the unit is read in the background.</summary>
    public TimeSpan PollInterval { get; set; } = TimeSpan.FromSeconds(60);

    /// <summary>Runs the demo simulator instead of talking to a unit.</summary>
    public bool Simulator { get; set; }

    /// <summary>Legacy unit address used only until a selection is saved in the web UI or app.</summary>
    public string? UnitHost { get; set; }

    /// <summary>Modbus TCP port of the unit.</summary>
    public int ModbusPort { get; set; } = 502;

    /// <summary>Timeout for connecting and for each Modbus request.</summary>
    public TimeSpan RequestTimeout { get; set; } = TimeSpan.FromSeconds(5);

    /// <summary>
    /// Subnets searched for the unit, comma-separated CIDR (e.g. "192.168.50.0/24"). Empty: the /24 of
    /// <see cref="HostAddress"/>, else the server's own interfaces.
    /// </summary>
    public string? DiscoverySubnets { get; set; }

    /// <summary>LAN address of the Docker host; a container cannot see the home network's subnet itself.</summary>
    public string? HostAddress { get; set; }

    /// <summary>Port of the unit's web interface, checked before any Modbus request during a search.</summary>
    public int UnitWebPort { get; set; } = 80;

    /// <summary>How long a cached weekly schedule is reused before a read on demand.</summary>
    public TimeSpan ScheduleMaxAge { get; set; } = TimeSpan.FromMinutes(15);

    /// <summary>How long a pairing code stays valid.</summary>
    public TimeSpan PairingCodeLifetime { get; set; } = TimeSpan.FromMinutes(10);

    /// <summary>Maximum number of paired devices.</summary>
    public int MaxPairedDevices { get; set; } = 10;
}
