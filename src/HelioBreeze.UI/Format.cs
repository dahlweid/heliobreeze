using System.Globalization;
using HelioBreeze.Contracts;
using Microsoft.AspNetCore.Components;

namespace HelioBreeze.UI;

/// <summary>Number and time formatting in the current culture.</summary>
public static class Format
{
    /// <summary>Placeholder for a value the unit did not report.</summary>
    public const string Missing = "–";

    /// <summary>A temperature with one decimal, e.g. "21,3 °C".</summary>
    /// <param name="celsius">Degrees Celsius, or null.</param>
    /// <returns>The text.</returns>
    public static string Temperature(double? celsius) =>
        celsius is { } c ? c.ToString("0.0", CultureInfo.CurrentCulture) + " °C" : Missing;

    /// <summary>A whole-degree threshold, e.g. "23 °C".</summary>
    /// <param name="celsius">Degrees Celsius, or null.</param>
    /// <returns>The text.</returns>
    public static string Threshold(int? celsius) => celsius is { } c ? c.ToString(CultureInfo.CurrentCulture) + " °C" : Missing;

    /// <summary>A percentage without decimals, e.g. "58 %".</summary>
    /// <param name="percent">Percent, or null.</param>
    /// <returns>The text.</returns>
    public static string Percent(double? percent) => percent is { } p ? p.ToString("0", CultureInfo.CurrentCulture) + " %" : Missing;

    /// <summary>A fan speed with thousands separator, e.g. "1.375 U/min".</summary>
    /// <param name="rpm">Revolutions per minute, or null.</param>
    /// <returns>The text.</returns>
    public static string Rpm(int? rpm) => rpm is { } r ? r.ToString("#,0", CultureInfo.CurrentCulture) + " " + UiText.Current.Rpm : Missing;

    /// <summary>A program duration: minutes below an hour, else hours, e.g. "30 min" or "3 h".</summary>
    /// <param name="minutes">Duration in minutes.</param>
    /// <returns>The text.</returns>
    public static string Duration(int minutes) =>
        minutes < 60 || minutes % 60 != 0 ? $"{minutes} min" : $"{minutes / 60} h";

    /// <summary>A sensor reading, e.g. "48 %" or "620 ppm".</summary>
    /// <param name="sensor">The reading.</param>
    /// <returns>The text.</returns>
    public static string Sensor(SensorReading sensor) => sensor.Value.ToString("0", CultureInfo.CurrentCulture) + " " + sensor.Unit;

    /// <summary>A short display identifier; use the full GUID to identify or revoke a pairing.</summary>
    public static string DeviceId(Guid id)
    {
        var hex = id.ToString("N").ToUpperInvariant();
        return $"{hex[..4]}-{hex[4..8]}";
    }

    /// <summary>The current holiday mode, including any known interval or fan level.</summary>
    public static string Holiday(HolidayState holiday)
    {
        var text = UiText.Current;
        return holiday switch
        {
            { Mode: HolidayMode.Interval, IntervalHours: { } hours, SwitchOnMinutes: { } minutes } =>
                $"{text.HolidayInterval}, {text.HolidayIntervalDetail(hours, minutes)}",
            { Mode: HolidayMode.Interval } => text.HolidayInterval,
            { Mode: HolidayMode.Constant, FanLevel: { } level } => $"{text.HolidayConstant}, {text.Level(level)}",
            { Mode: HolidayMode.Constant } => text.HolidayConstant,
            _ => text.HolidayOff,
        };
    }

    /// <summary>How long ago something happened, e.g. "vor 3 min".</summary>
    /// <param name="at">When it happened.</param>
    /// <param name="now">The current time.</param>
    /// <returns>The text.</returns>
    public static string Ago(DateTimeOffset at, DateTimeOffset now)
    {
        var text = UiText.Current;
        var age = now - at;
        return age.TotalMinutes switch
        {
            < 1 => text.JustNow,
            < 60 => text.MinutesAgo((int)age.TotalMinutes),
            < 24 * 60 => text.HoursAgo((int)age.TotalHours),
            _ => text.DaysAgo((int)age.TotalDays),
        };
    }

    /// <summary>A local date and time, e.g. "03.05.2026 14:12".</summary>
    /// <param name="at">The time.</param>
    /// <returns>The text.</returns>
    public static string DateTime(DateTimeOffset at) => at.ToLocalTime().ToString("g", CultureInfo.CurrentCulture);

    /// <summary>A local time of day, e.g. "14:12".</summary>
    /// <param name="at">The time.</param>
    /// <returns>The text.</returns>
    public static string Time(DateTimeOffset at) => at.ToLocalTime().ToString("t", CultureInfo.CurrentCulture);

    /// <summary>Whether a status is too old to trust: the server is offline or missed about two polls.</summary>
    /// <param name="state">The server state.</param>
    /// <param name="now">The current time.</param>
    /// <returns>True when the status should be marked as stale.</returns>
    public static bool IsStale(ControllerState state, DateTimeOffset now) =>
        state.Status is { } status
        && (state.Connection == ConnectionState.Offline || now - status.ReadAt > TimeSpan.FromSeconds(2.5 * Math.Max(state.PollIntervalSeconds, 10)));
}

/// <summary>Base class of the UI components: gives them the texts of the current language.</summary>
public abstract class HelioBreezeComponentBase : ComponentBase
{
    /// <summary>Texts in the current UI language.</summary>
    protected static UiText T => UiText.Current;
}
