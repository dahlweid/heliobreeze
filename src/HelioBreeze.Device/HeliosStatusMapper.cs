using System.Globalization;
using HelioBreeze.Contracts;

namespace HelioBreeze.Device;

/// <summary>Converts the raw values of <see cref="HeliosVariables.Status"/> into a <see cref="VentilationStatus"/>.</summary>
internal static class HeliosStatusMapper
{
    /// <summary>Smallest difference between extract and outdoor air, in K, for which the heat recovery efficiency is meaningful.</summary>
    public const double MinEfficiencyTemperatureDifference = 3.0;

    /// <summary>Error bits (v01123) and their meaning; unlisted bits are reported generically.</summary>
    private static readonly IReadOnlyDictionary<int, string> ErrorTexts = new Dictionary<int, string>
    {
        [0] = "Supply fan speed error",
        [1] = "Extract fan speed error",
        [3] = "SD card error",
        [4] = "Bus overcurrent",
        [9] = "Outdoor air sensor (T1) missing or broken",
        [10] = "Supply air sensor (T2) missing or broken",
        [11] = "Extract air sensor (T3) missing or broken",
        [12] = "Exhaust air sensor (T4) missing or broken",
        [13] = "Outdoor air sensor (T1) short circuit",
        [14] = "Supply air sensor (T2) short circuit",
        [15] = "Extract air sensor (T3) short circuit",
        [16] = "Exhaust air sensor (T4) short circuit",
        [17] = "Pre-heater module configured but missing",
        [18] = "Post-heater module configured but missing",
        [29] = "Frost protection of the hot water register",
        [30] = "Frost protection via supply air sensor",
        [31] = "Frost protection of external hot water",
    };

    /// <summary>Builds the status.</summary>
    /// <param name="values">Raw values per variable.</param>
    /// <param name="readAt">When the read completed.</param>
    /// <returns>The status.</returns>
    /// <exception cref="HeliosException">Mode or fan level are missing or invalid.</exception>
    public static VentilationStatus Map(IReadOnlyDictionary<string, string> values, DateTimeOffset readAt)
    {
        var level = (int?)Integer(values, HeliosVariables.FanLevel)
            ?? throw new HeliosException(HeliosErrorKind.Protocol, "Helios unit did not report its fan level.");
        var mode = Integer(values, HeliosVariables.Mode) switch
        {
            0 => OperatingMode.Automatic,
            1 => OperatingMode.Manual,
            _ => throw new HeliosException(HeliosErrorKind.Protocol, "Helios unit reported an unknown operating mode."),
        };

        var temperatures = new AirTemperatures(
            Number(values, HeliosVariables.OutdoorAir), Number(values, HeliosVariables.SupplyAir),
            Number(values, HeliosVariables.ExtractAir), Number(values, HeliosVariables.ExhaustAir));
        var infos = Integer(values, HeliosVariables.Infos) ?? 0;

        return new VentilationStatus(
            readAt,
            mode,
            level,
            Number(values, HeliosVariables.FanPercent),
            temperatures,
            HeatRecoveryEfficiency(temperatures),
            new FanSpeeds(Int(values, HeliosVariables.SupplyFanRpm), Int(values, HeliosVariables.ExtractFanRpm)),
            Program(values, HeliosVariables.PartyActive, HeliosVariables.PartyRemaining, HeliosVariables.PartyDuration, HeliosVariables.PartyFanLevel),
            Program(values, HeliosVariables.QuietActive, HeliosVariables.QuietRemaining, HeliosVariables.QuietDuration, HeliosVariables.QuietFanLevel),
            new HolidayState(
                Integer(values, HeliosVariables.Holiday) switch { 1 => HolidayMode.Interval, 2 => HolidayMode.Constant, _ => HolidayMode.Off },
                Int(values, HeliosVariables.HolidayFanLevel),
                Text(values, HeliosVariables.HolidayStart),
                Text(values, HeliosVariables.HolidayEnd),
                Int(values, HeliosVariables.HolidayInterval),
                Int(values, HeliosVariables.HolidaySwitchOn)),
            new FilterState(
                Integer(values, HeliosVariables.FilterRemaining) is { } minutes ? Math.Round(minutes / 60.0 / 24, 1) : null,
                Int(values, HeliosVariables.FilterInterval),
                (infos & 1) != 0),
            new BypassSettings(Int(values, HeliosVariables.BypassRoomTemperature), Int(values, HeliosVariables.BypassMinOutdoorTemperature))
            {
                IsOpen = Integer(values, HeliosVariables.BypassOpen) switch { 0 => false, 1 => true, _ => null },
            },
            Sensors(values),
            Alerts(values));
    }

    /// <summary>
    /// Supply-side temperature efficiency of the heat exchanger in whole percent: (supply − outdoor) / (extract − outdoor) × 100.
    /// </summary>
    /// <remarks>Values close to or above 100 % are possible, because fan heat and sensor tolerances also warm the supply air.</remarks>
    /// <param name="t">The air temperatures.</param>
    /// <returns>The efficiency, or null when a temperature is missing or extract and outdoor air are too close.</returns>
    public static double? HeatRecoveryEfficiency(AirTemperatures t)
    {
        if (t is not { Outdoor: { } outdoor, Supply: { } supply, Extract: { } extract })
            return null;
        var span = extract - outdoor;
        return Math.Abs(span) < MinEfficiencyTemperatureDifference ? null : Math.Round((supply - outdoor) / span * 100);
    }

    /// <summary>Parses a decimal value; "-" and values ≥ 9999 mean "no sensor".</summary>
    private static double? Number(IReadOnlyDictionary<string, string> values, string variable) =>
        values.TryGetValue(variable, out var text)
        && double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value)
        && value < 9999
            ? value
            : null;

    /// <summary>Parses an integer value.</summary>
    private static long? Integer(IReadOnlyDictionary<string, string> values, string variable) =>
        values.TryGetValue(variable, out var text) && long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)
            ? value
            : null;

    /// <summary>Parses an integer value that fits into <see cref="int"/>; decimals such as "1375.0" are rounded.</summary>
    private static int? Int(IReadOnlyDictionary<string, string> values, string variable) =>
        Number(values, variable) is { } value ? (int)Math.Round(value) : null;

    /// <summary>Returns a text value, or null when missing or "-".</summary>
    private static string? Text(IReadOnlyDictionary<string, string> values, string variable) =>
        values.TryGetValue(variable, out var text) && !string.IsNullOrWhiteSpace(text) && text != "-" ? text.Trim() : null;

    /// <summary>Builds the state of a timed program.</summary>
    private static TimedProgramState Program(IReadOnlyDictionary<string, string> values, string active, string remaining, string duration, string level) =>
        Integer(values, active) == 1
            ? new TimedProgramState(true, Int(values, remaining), Int(values, duration), Int(values, level))
            : new TimedProgramState(false, null, Int(values, duration), Int(values, level));

    /// <summary>Collects the connected external sensors.</summary>
    private static List<SensorReading> Sensors(IReadOnlyDictionary<string, string> values)
    {
        var result = new List<SensorReading>();
        void Add(SensorKind kind, IReadOnlyList<string> variables, string unit)
        {
            for (var i = 0; i < variables.Count; i++)
            {
                if (Number(values, variables[i]) is { } value)
                    result.Add(new SensorReading(kind, i + 1, value, unit));
            }
        }

        Add(SensorKind.Humidity, HeliosVariables.HumiditySensors, "%");
        Add(SensorKind.Co2, HeliosVariables.Co2Sensors, "ppm");
        Add(SensorKind.Voc, HeliosVariables.VocSensors, "ppm");
        return result;
    }

    /// <summary>Decodes the error, warning and info bit fields.</summary>
    private static List<UnitAlert> Alerts(IReadOnlyDictionary<string, string> values)
    {
        var alerts = new List<UnitAlert>();
        var errors = Integer(values, HeliosVariables.Errors) ?? 0;
        for (var bit = 0; bit < 32; bit++)
        {
            if ((errors & (1L << bit)) != 0)
                alerts.Add(new UnitAlert(AlertSeverity.Error, $"error_{bit + 1}", ErrorTexts.GetValueOrDefault(bit, $"Error {bit + 1} (see unit log)")));
        }

        if (((Integer(values, HeliosVariables.Warnings) ?? 0) & 1) != 0)
            alerts.Add(new UnitAlert(AlertSeverity.Warning, "humidity_sensor_fault", "Internal humidity sensor delivers no value"));

        var infos = Integer(values, HeliosVariables.Infos) ?? 0;
        if ((infos & 1) != 0)
            alerts.Add(new UnitAlert(AlertSeverity.Warning, "filter_change_due", "Filter change is due"));
        if ((infos & 2) != 0)
            alerts.Add(new UnitAlert(AlertSeverity.Info, "frost_protection", "Heat exchanger frost protection is active"));
        if ((infos & 4) != 0)
            alerts.Add(new UnitAlert(AlertSeverity.Warning, "sd_card_error", "SD card error"));
        if ((infos & 8) != 0)
            alerts.Add(new UnitAlert(AlertSeverity.Warning, "module_failure", "External module failure (see unit log)"));
        return alerts;
    }
}
