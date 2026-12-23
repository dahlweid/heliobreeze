namespace HelioBreeze.Server.Unit;

/// <summary>A request the controller cannot serve in its current configuration.</summary>
/// <param name="code">Stable identifier for the configuration or availability problem.</param>
/// <param name="message">English description.</param>
public sealed class ControllerException(string code, string message) : Exception(message)
{
    /// <summary>No unit address is configured yet.</summary>
    public const string NotConfigured = "not_configured";

    /// <summary>The unit address cannot be changed in simulator mode.</summary>
    public const string ConfigurationLocked = "configuration_locked";

    /// <summary>The configured discovery subnets are invalid.</summary>
    public const string InvalidSubnets = "invalid_subnets";

    /// <summary>Schedule reading is disabled or the selected unit does not match its configuration.</summary>
    public const string ScheduleNotConfigured = "schedule_not_configured";

    /// <summary>The appliance rejected the schedule login.</summary>
    public const string ScheduleLoginFailed = "schedule_login_failed";

    /// <summary>A recent schedule failure temporarily prevents another attempt.</summary>
    public const string ScheduleRetryLater = "schedule_retry_later";

    /// <summary>Stable code.</summary>
    public string Code { get; } = code;
}
