using System.Globalization;

namespace HelioBreeze.Device.Simulation;

/// <summary>
/// In-memory easyControls unit: holds variable values and mimics the unit's reactions to writes (mode, fan level, timed
/// programs, filter reset). Used for tests and as the server's demo mode; it never talks to the network.
/// </summary>
/// <remarks>Thread-safe. Timed programs count down with the given clock.</remarks>
public sealed class SimulatedEasyControls
{
    /// <summary>Fan speed in percent per fan level.</summary>
    private static readonly int[] PercentByLevel = [0, 35, 58, 80, 100];

    /// <summary>Supply fan rpm per fan level.</summary>
    private static readonly int[] RpmByLevel = [0, 830, 1375, 1890, 2350];

    /// <summary>Clock for timed programs.</summary>
    private readonly TimeProvider _time;

    /// <summary>Current values; guarded by itself.</summary>
    private readonly Dictionary<string, string> _values;

    /// <summary>When the party and quiet programs were started, keyed by their "active" variable.</summary>
    private readonly Dictionary<string, DateTimeOffset> _programStarts = [];

    /// <summary>All accepted "name=value" writes, in order; guarded by <see cref="_values"/>.</summary>
    private readonly List<string> _writes = [];

    /// <summary>Creates a unit with the values of a KWL EC 500W R in automatic mode at fan level 2.</summary>
    /// <param name="time">Clock for timed programs.</param>
    /// <param name="values">Values replacing the defaults, e.g. to simulate a due filter change.</param>
    public SimulatedEasyControls(TimeProvider time, IReadOnlyDictionary<string, string>? values = null)
    {
        _time = time;
        _values = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [HeliosVariables.Article] = "KWL EC 500W R",
            [HeliosVariables.Software] = "2.27",
            [HeliosVariables.Mode] = "0",
            [HeliosVariables.OutdoorAir] = "4.6",
            [HeliosVariables.SupplyAir] = "19.8",
            [HeliosVariables.ExhaustAir] = "7.2",
            [HeliosVariables.ExtractAir] = "21.9",
            [HeliosVariables.PartyDuration] = "60",
            [HeliosVariables.PartyFanLevel] = "4",
            [HeliosVariables.PartyActive] = "0",
            [HeliosVariables.QuietDuration] = "60",
            [HeliosVariables.QuietFanLevel] = "1",
            [HeliosVariables.QuietActive] = "0",
            [HeliosVariables.Holiday] = "0",
            [HeliosVariables.HolidayFanLevel] = "1",
            [HeliosVariables.HolidayStart] = "01.01.2026",
            [HeliosVariables.HolidayEnd] = "01.01.2026",
            [HeliosVariables.HolidayInterval] = "3",
            [HeliosVariables.HolidaySwitchOn] = "30",
            [HeliosVariables.FilterInterval] = "6",
            [HeliosVariables.FilterRemaining] = "142560",
            [HeliosVariables.BypassRoomTemperature] = "23",
            [HeliosVariables.BypassMinOutdoorTemperature] = "13",
            [HeliosVariables.BypassOpen] = "0",
            [HeliosVariables.Errors] = "0",
            [HeliosVariables.Warnings] = "0",
            [HeliosVariables.Infos] = "0",
            [HeliosVariables.HumiditySensors[0]] = "48",
        };
        SetLevel(2);
        foreach (var (variable, value) in values ?? new Dictionary<string, string>())
            _values[variable] = value;
    }

    /// <summary>Lowest fan level the unit accepts; lower requests are raised to it, as some units are configured to do.</summary>
    public int MinimumFanLevel { get; set; }

    /// <summary>Whether a filter reset clears the reminder and restarts the interval, as a real unit is expected to.</summary>
    public bool ResetRestartsFilterInterval { get; set; } = true;

    /// <summary>All accepted "name=value" writes, in order.</summary>
    public IReadOnlyList<string> Writes
    {
        get
        {
            lock (_values)
                return [.. _writes];
        }
    }

    /// <summary>Changes a value as if the unit had changed it by itself.</summary>
    /// <param name="variable">Variable name.</param>
    /// <param name="value">New value text.</param>
    public void Set(string variable, string value)
    {
        lock (_values)
            _values[variable] = value;
    }

    /// <summary>Reads a variable; unknown and write-only variables read as "-", like absent sensors.</summary>
    /// <param name="variable">Variable name.</param>
    /// <returns>The value text.</returns>
    public string Read(string variable)
    {
        lock (_values)
        {
            UpdatePrograms();
            return _values.GetValueOrDefault(variable, "-");
        }
    }

    /// <summary>Writes a variable and applies the unit's reaction.</summary>
    /// <param name="variable">Variable name.</param>
    /// <param name="value">Value text.</param>
    /// <returns>False when the unit rejects the value (it answers with a Modbus exception then).</returns>
    public bool Write(string variable, string value)
    {
        lock (_values)
        {
            UpdatePrograms();
            if (!Apply(variable, value))
                return false;
            _writes.Add($"{variable}={value}");
            return true;
        }
    }

    /// <summary>Applies one write; caller holds the lock.</summary>
    private bool Apply(string variable, string value)
    {
        int? number = int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) ? n : null;
        switch (variable)
        {
            case HeliosVariables.Mode when number is 0 or 1:
                _values[variable] = value;
                return true;
            case HeliosVariables.FanLevel when number is >= 0 and <= 4:
                SetLevel(Math.Max(number.Value, MinimumFanLevel));
                return true;
            case HeliosVariables.PartyDuration or HeliosVariables.QuietDuration when number is >= 5 and <= 180:
                _values[variable] = value;
                return true;
            case HeliosVariables.PartyActive or HeliosVariables.QuietActive when number is 0 or 1:
                SetProgram(variable, number == 1);
                return true;
            case HeliosVariables.FilterInterval when number is >= 0 and <= 12:
                _values[variable] = value;
                return true;
            case HeliosVariables.FilterReset when number == 1:
                if (ResetRestartsFilterInterval)
                {
                    var months = int.Parse(_values[HeliosVariables.FilterInterval], CultureInfo.InvariantCulture);
                    _values[HeliosVariables.FilterRemaining] = (months * 30 * 24 * 60).ToString(CultureInfo.InvariantCulture);
                    _values[HeliosVariables.Infos] = (int.Parse(_values[HeliosVariables.Infos], CultureInfo.InvariantCulture) & ~1).ToString(CultureInfo.InvariantCulture);
                }

                return true;
            case HeliosVariables.Mode or HeliosVariables.FanLevel or HeliosVariables.PartyDuration or HeliosVariables.QuietDuration
                or HeliosVariables.PartyActive or HeliosVariables.QuietActive or HeliosVariables.FilterInterval or HeliosVariables.FilterReset:
                return false;
            default:
                _values[variable] = value;
                return true;
        }
    }

    /// <summary>Sets the fan level with matching percentage and fan speeds.</summary>
    private void SetLevel(int level)
    {
        _values[HeliosVariables.FanLevel] = level.ToString(CultureInfo.InvariantCulture);
        _values[HeliosVariables.FanPercent] = PercentByLevel[level].ToString(CultureInfo.InvariantCulture);
        _values[HeliosVariables.SupplyFanRpm] = RpmByLevel[level].ToString(CultureInfo.InvariantCulture);
        _values[HeliosVariables.ExtractFanRpm] = (RpmByLevel[level] * 102 / 100).ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>Starts or stops a timed program; starting one stops the other.</summary>
    private void SetProgram(string active, bool on)
    {
        var (other, remaining, duration) = active == HeliosVariables.PartyActive
            ? (HeliosVariables.QuietActive, HeliosVariables.PartyRemaining, HeliosVariables.PartyDuration)
            : (HeliosVariables.PartyActive, HeliosVariables.QuietRemaining, HeliosVariables.QuietDuration);
        _values[active] = on ? "1" : "0";
        _values[remaining] = on ? _values[duration] : "0";
        if (on)
        {
            _programStarts[active] = _time.GetUtcNow();
            _values[other] = "0";
            _programStarts.Remove(other);
        }
        else
        {
            _programStarts.Remove(active);
        }
    }

    /// <summary>Counts running programs down and ends them when their time is up; caller holds the lock.</summary>
    private void UpdatePrograms()
    {
        foreach (var (active, started) in _programStarts.ToList())
        {
            var (remaining, duration) = active == HeliosVariables.PartyActive
                ? (HeliosVariables.PartyRemaining, HeliosVariables.PartyDuration)
                : (HeliosVariables.QuietRemaining, HeliosVariables.QuietDuration);
            var left = int.Parse(_values[duration], CultureInfo.InvariantCulture) - (int)(_time.GetUtcNow() - started).TotalMinutes;
            if (left > 0)
                _values[remaining] = left.ToString(CultureInfo.InvariantCulture);
            else
                SetProgram(active, false);
        }
    }
}
