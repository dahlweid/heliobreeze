namespace HelioBreeze.Device;

/// <summary>
/// easyControls identifiers used by the controller. See Helios document 82269 (09/16), chapter 4,
/// and docs/modbus.md for the additional filter reset and bypass state identifiers.
/// </summary>
public static class HeliosVariables
{
    /// <summary>Article designation, e.g. "KWL EC 500W R".</summary>
    public const string Article = "v00000";

    /// <summary>Software version of the base module, e.g. "2.27".</summary>
    public const string Software = "v01101";

    /// <summary>Operating mode: 0 = automatic, 1 = manual.</summary>
    public const string Mode = "v00101";

    /// <summary>Fan level 0-4.</summary>
    public const string FanLevel = "v00102";

    /// <summary>Fan speed in percent.</summary>
    public const string FanPercent = "v00103";

    /// <summary>Outdoor air temperature (T1), °C.</summary>
    public const string OutdoorAir = "v00104";

    /// <summary>Supply air temperature (T2), °C.</summary>
    public const string SupplyAir = "v00105";

    /// <summary>Exhaust air temperature (T4, leaving the house), °C.</summary>
    public const string ExhaustAir = "v00106";

    /// <summary>Extract air temperature (T3, taken from the rooms), °C.</summary>
    public const string ExtractAir = "v00107";

    /// <summary>Supply fan speed, rpm.</summary>
    public const string SupplyFanRpm = "v00348";

    /// <summary>Extract fan speed, rpm.</summary>
    public const string ExtractFanRpm = "v00349";

    /// <summary>Party program duration in minutes (5-180).</summary>
    public const string PartyDuration = "v00091";

    /// <summary>Party program fan level (0-4).</summary>
    public const string PartyFanLevel = "v00092";

    /// <summary>Remaining party program minutes.</summary>
    public const string PartyRemaining = "v00093";

    /// <summary>Party program on (1) or off (0).</summary>
    public const string PartyActive = "v00094";

    /// <summary>Quiet program duration in minutes (5-180).</summary>
    public const string QuietDuration = "v00096";

    /// <summary>Quiet program fan level (0-4).</summary>
    public const string QuietFanLevel = "v00097";

    /// <summary>Remaining quiet program minutes.</summary>
    public const string QuietRemaining = "v00098";

    /// <summary>Quiet program on (1) or off (0).</summary>
    public const string QuietActive = "v00099";

    /// <summary>Holiday program: 0 = off, 1 = interval, 2 = constant.</summary>
    public const string Holiday = "v00601";

    /// <summary>Holiday fan level (1-4).</summary>
    public const string HolidayFanLevel = "v00602";

    /// <summary>Holiday start date in the unit's date format.</summary>
    public const string HolidayStart = "v00603";

    /// <summary>Holiday end date in the unit's date format.</summary>
    public const string HolidayEnd = "v00604";

    /// <summary>Hours between holiday runs in interval mode (1-24).</summary>
    public const string HolidayInterval = "v00605";

    /// <summary>Run time per holiday interval in minutes (5-300).</summary>
    public const string HolidaySwitchOn = "v00606";

    /// <summary>Filter change interval in months (0-12; 0 switches the reminder off).</summary>
    public const string FilterInterval = "v01032";

    /// <summary>Remaining filter life in minutes.</summary>
    public const string FilterRemaining = "v01033";

    /// <summary>
    /// Write-only filter timer reset: writing 1 after changing the filter restarts the interval. Verified on a KWL EC 500W R;
    /// v01031 ("filter change" in document 82269) is a different setting.
    /// </summary>
    public const string FilterReset = "v01034";

    /// <summary>Bypass room temperature threshold, °C (10-40).</summary>
    public const string BypassRoomTemperature = "v01035";

    /// <summary>Bypass minimum outdoor temperature, °C (5-20).</summary>
    public const string BypassMinOutdoorTemperature = "v01036";

    /// <summary>Optional read-only bypass flap state: 0 = closed, 1 = open.</summary>
    public const string BypassOpen = "v02119";

    /// <summary>Bit-coded errors (32 bits).</summary>
    public const string Errors = "v01123";

    /// <summary>Bit-coded warnings (8 bits).</summary>
    public const string Warnings = "v01124";

    /// <summary>Bit-coded infos (8 bits).</summary>
    public const string Infos = "v01125";

    /// <summary>External humidity sensors KWL-FTF 1-8, %.</summary>
    public static readonly IReadOnlyList<string> HumiditySensors = Range(111, 8);

    /// <summary>External CO₂ sensors 1-8, ppm.</summary>
    public static readonly IReadOnlyList<string> Co2Sensors = Range(128, 8);

    /// <summary>External VOC sensors 1-8, ppm.</summary>
    public static readonly IReadOnlyList<string> VocSensors = Range(136, 8);

    /// <summary>Everything read for a status.</summary>
    public static readonly IReadOnlyList<string> Status =
    [
        Mode, FanLevel, FanPercent, OutdoorAir, SupplyAir, ExhaustAir, ExtractAir, SupplyFanRpm, ExtractFanRpm,
        PartyActive, PartyRemaining, PartyDuration, PartyFanLevel, QuietActive, QuietRemaining, QuietDuration, QuietFanLevel,
        Holiday, HolidayFanLevel, HolidayStart, HolidayEnd, HolidayInterval, HolidaySwitchOn,
        FilterRemaining, FilterInterval, BypassRoomTemperature, BypassMinOutdoorTemperature, BypassOpen, Errors, Warnings, Infos,
        .. HumiditySensors, .. Co2Sensors, .. VocSensors,
    ];

    /// <summary>Builds consecutive variable names.</summary>
    private static string[] Range(int first, int count) =>
        Enumerable.Range(first, count).Select(n => $"v{n:00000}").ToArray();
}
