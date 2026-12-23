using System.Globalization;
using HelioBreeze.Contracts;

namespace HelioBreeze.UI;

/// <summary>
/// All user-visible texts in German and English. Every text is required, so a missing translation does not compile.
/// The language follows <see cref="CultureInfo.CurrentUICulture"/>: German for "de", English otherwise.
/// </summary>
public sealed class UiText
{
    /// <summary>Texts for the current UI culture.</summary>
    public static UiText Current => CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "de" ? German : English;

#pragma warning disable CS1591 // One property per text; the names say what they are for.
    // Connection and freshness
    public required string Online { get; init; }
    public required string Offline { get; init; }
    public required string Connecting { get; init; }
    public required string NotConfigured { get; init; }
    public required string Demo { get; init; }
    public required string Loading { get; init; }
    public required string IndependenceNotice { get; init; }
    public required Func<string, string> UpdatedAgo { get; init; }
    public required string JustNow { get; init; }
    public required Func<int, string> MinutesAgo { get; init; }
    public required Func<int, string> HoursAgo { get; init; }
    public required Func<int, string> DaysAgo { get; init; }
    public required string Stale { get; init; }

    // Air flow diagram
    public required string Outside { get; init; }
    public required string House { get; init; }
    public required string HeatExchanger { get; init; }
    public required string Recovery { get; init; }
    public required string HeatRecovery { get; init; }
    public required string OutdoorAir { get; init; }
    public required string SupplyAir { get; init; }
    public required string ExtractAir { get; init; }
    public required string ExhaustAir { get; init; }
    public required string SupplyFan { get; init; }
    public required string ExtractFan { get; init; }
    public required string Rpm { get; init; }

    // Fan level and mode
    public required string FanLevel { get; init; }
    public required string FansOff { get; init; }
    public required Func<int, string> Level { get; init; }
    public required string Automatic { get; init; }
    public required string Manual { get; init; }
    public required string AutomaticHint { get; init; }

    // Programs
    public required string Party { get; init; }
    public required string Quiet { get; init; }
    public required string PartyHint { get; init; }
    public required string QuietHint { get; init; }
    public required string Start { get; init; }
    public required string Stop { get; init; }
    public required string Duration { get; init; }
    public required Func<int, string> MinutesLeft { get; init; }
    public required string ProgramOff { get; init; }
    public required string ProgramOn { get; init; }

    // Filter
    public required string Filter { get; init; }
    public required string Days { get; init; }
    public required string FilterChangeDue { get; init; }
    public required string FilterDueHint { get; init; }
    public required string FilterChangeTitle { get; init; }
    public required string FilterInterval { get; init; }
    public required Func<int, string> Months { get; init; }
    public required string Save { get; init; }
    public required string FilterChanged { get; init; }
    public required string FilterChangedQuestion { get; init; }
    public required string Confirm { get; init; }
    public required string Cancel { get; init; }

    // Weekly schedule password (web UI)
    public required string ScheduleTitle { get; init; }
    public required string ScheduleIntro { get; init; }
    public required string SchedulePassword { get; init; }
    public required string SchedulePasswordStored { get; init; }
    public required Func<string, string> ScheduleRead { get; init; }
    public required string SchedulePasswordRemoved { get; init; }
    public required string ScheduleUnavailable { get; init; }
    public required string ErrorScheduleLoginFailed { get; init; }
    public required string ErrorScheduleRetryLater { get; init; }
    public required string ErrorScheduleNotConfigured { get; init; }
    public required string ScheduleToday { get; init; }
    public required Func<int, string> ScheduleProfile { get; init; }
    public required Func<string, string> ScheduleUntil { get; init; }
    public required Func<string, string> ScheduleNow { get; init; }
    public required string ScheduleNoneToday { get; init; }
    public required string ScheduleOnlyAutomatic { get; init; }
    public required string ScheduleAutomaticBadge { get; init; }
    public required string ScheduleLevelOff { get; init; }

    // Read-only details
    public required string Details { get; init; }
    public required string Holiday { get; init; }
    public required string HolidayOff { get; init; }
    public required string HolidayInterval { get; init; }
    public required string HolidayConstant { get; init; }
    public required string Period { get; init; }
    public required Func<int, int, string> HolidayIntervalDetail { get; init; }
    public required string Bypass { get; init; }
    public required string BypassRoom { get; init; }
    public required string BypassMinOutdoor { get; init; }
    public required string BypassOpen { get; init; }
    public required string BypassClosed { get; init; }
    public required string BypassPositionUnavailable { get; init; }
    public required string Sensors { get; init; }
    public required string NoSensors { get; init; }
    public required string Humidity { get; init; }
    public required string Unit { get; init; }
    public required string Software { get; init; }

    // Alerts
    public required string Alerts { get; init; }
    public required string FilterChangeDueAlert { get; init; }
    public required string FrostProtection { get; init; }
    public required string HumiditySensorFault { get; init; }
    public required string SdCardError { get; init; }
    public required string ModuleFailure { get; init; }
    public required Func<string, string, string> UnitError { get; init; }

    // Command results and errors
    public required string Done { get; init; }
    public required string Sending { get; init; }
    public required string Close { get; init; }
    public required string Unverified { get; init; }
    public required string FanLevelNotAccepted { get; init; }
    public required string ModeNotAccepted { get; init; }
    public required string ProgramNotStarted { get; init; }
    public required string ProgramStillRunning { get; init; }
    public required string FilterChangeStillDue { get; init; }
    public required string FilterIntervalNotAccepted { get; init; }
    public required string ErrorInvalidCommand { get; init; }
    public required string ErrorUnreachable { get; init; }
    public required string ErrorTimeout { get; init; }
    public required string ErrorProtocol { get; init; }
    public required string ErrorWriteUnconfirmed { get; init; }
    public required string ErrorNotConfigured { get; init; }
    public required string ErrorConfigurationLocked { get; init; }
    public required string ErrorInvalidSubnets { get; init; }
    public required string ErrorNetwork { get; init; }
    public required string ErrorUnauthorized { get; init; }

    // Unit setup
    public required string SetupTitle { get; init; }
    public required string SetupIntro { get; init; }
    public required string SetupSimulator { get; init; }
    public required string CurrentUnit { get; init; }
    public required string SearchNetwork { get; init; }
    public required string Searching { get; init; }
    public required string NoneFound { get; init; }
    public required string Use { get; init; }
    public required string Address { get; init; }
    public required string AddressPlaceholder { get; init; }
    public required string Connect { get; init; }
    public required Func<string, string, string> UnitInUse { get; init; }

    // Navigation and pairing (web UI)
    public required string Overview { get; init; }
    public required string Controls { get; init; }
    public required string Apps { get; init; }
    public required string PairTitle { get; init; }
    public required string PairIntro { get; init; }
    public required string NewCode { get; init; }
    public required string PairingCode { get; init; }
    public required Func<string, string> ValidUntil { get; init; }
    public required string CodeExpired { get; init; }
    public required string NoPublicUrl { get; init; }
    public required string PairedDevices { get; init; }
    public required Func<int, int, string> DeviceCount { get; init; }
    public required string NoDevices { get; init; }
    public required string PairedAt { get; init; }
    public required string DeviceId { get; init; }
    public required string LastSeen { get; init; }
    public required string Never { get; init; }
    public required string Remove { get; init; }
    public required Func<string, string> RemoveQuestion { get; init; }

    // Log page (web UI)
    public required string Log { get; init; }
    public required Func<int, string> LogIntro { get; init; }
    public required string AllAreas { get; init; }
    public required string LevelDebug { get; init; }
    public required string LevelInformation { get; init; }
    public required string LevelWarning { get; init; }
    public required string LevelError { get; init; }
    public required string FilterLog { get; init; }
    public required string Pause { get; init; }
    public required string Resume { get; init; }
    public required string NoLogEntries { get; init; }

    // App
    public required string PairAppTitle { get; init; }
    public required string PairAppIntro { get; init; }
    public required string ScanQr { get; init; }
    public required string EnterManually { get; init; }
    public required string ServerAddress { get; init; }
    public required string Pair { get; init; }
    public required string PairingInProgress { get; init; }
    public required string NotAPairingCode { get; init; }
    public required string CameraDenied { get; init; }
    public required string Settings { get; init; }
    public required string Server { get; init; }
    public required string ThisDevice { get; init; }
    public required string LiveUpdates { get; init; }
    public required string LiveOn { get; init; }
    public required string LiveOff { get; init; }
    public required string Unpair { get; init; }
    public required string UnpairQuestion { get; init; }
    public required string Version { get; init; }
    public required string ErrorInvalidCode { get; init; }
    public required string ErrorTooManyDevices { get; init; }
    public required string ConnectionLost { get; init; }
    public required string ConnectionLabel { get; init; }
    public required string InstallationName { get; init; }
    public required string InstallationNameHint { get; init; }
    public required string InstallationNameError { get; init; }
    public required string PairStorageError { get; init; }
    public required string InvalidServerAddress { get; init; }
    public required string Pairing { get; init; }
    public required string NameOnServer { get; init; }
    public required string PairingIdentityHint { get; init; }
    public required string UnknownPairingDate { get; init; }
    public required string AboutApp { get; init; }
    public required string OperatingState { get; init; }
    public required string NoActiveAlerts { get; init; }
    public required string LastReportedAlerts { get; init; }
    public required string SeverityError { get; init; }
    public required string SeverityWarning { get; init; }
    public required string SeverityInfo { get; init; }
    public required string RoomThreshold { get; init; }
    public required string OutdoorThreshold { get; init; }
    public required string Ventilation { get; init; }
    public required string Airflow { get; init; }
    public required string AppNavigation { get; init; }
#pragma warning restore CS1591

    /// <summary>Text for a connection state.</summary>
    /// <param name="state">The state.</param>
    /// <returns>The localized text.</returns>
    public string Connection(ConnectionState state) => state switch
    {
        ConnectionState.Online => Online,
        ConnectionState.Offline => Offline,
        ConnectionState.Connecting => Connecting,
        _ => NotConfigured,
    };

    /// <summary>Text for an alert of the unit; unknown codes keep the unit's English message.</summary>
    /// <param name="alert">The alert.</param>
    /// <returns>The localized text.</returns>
    public string Alert(UnitAlert alert) => alert.Code switch
    {
        "filter_change_due" => FilterChangeDueAlert,
        "frost_protection" => FrostProtection,
        "humidity_sensor_fault" => HumiditySensorFault,
        "sd_card_error" => SdCardError,
        "module_failure" => ModuleFailure,
        var code when code.StartsWith("error_", StringComparison.Ordinal) => UnitError(code["error_".Length..], alert.Message),
        _ => alert.Message,
    };

    /// <summary>Text explaining why a command was not applied as requested.</summary>
    /// <param name="outcome">The command outcome.</param>
    /// <returns>The localized text.</returns>
    public string Outcome(CommandOutcome outcome) => outcome.Verification switch
    {
        CommandVerification.Confirmed => Done,
        CommandVerification.Unverified => Unverified,
        _ => outcome.Detail switch
        {
            "fan_level_not_accepted" => FanLevelNotAccepted,
            "mode_not_accepted" => ModeNotAccepted,
            "program_not_started" => ProgramNotStarted,
            "program_still_running" => ProgramStillRunning,
            "filter_change_still_due" => FilterChangeStillDue,
            "filter_interval_not_accepted" => FilterIntervalNotAccepted,
            _ => Unverified,
        },
    };

    /// <summary>Text for a failure; unknown codes keep the English message.</summary>
    /// <param name="code">Stable error code, see <see cref="VentilationClientException.Code"/>.</param>
    /// <param name="message">English fallback.</param>
    /// <returns>The localized text.</returns>
    public string Error(string code, string message) => code switch
    {
        "invalid_command" => ErrorInvalidCommand,
        "unreachable" or "Unreachable" => ErrorUnreachable,
        "timeout" or "Timeout" => ErrorTimeout,
        "protocol" or "Protocol" => ErrorProtocol,
        "write_unconfirmed" or "WriteUnconfirmed" => ErrorWriteUnconfirmed,
        "not_configured" => ErrorNotConfigured,
        "configuration_locked" => ErrorConfigurationLocked,
        "invalid_subnets" => ErrorInvalidSubnets,
        "invalid_code" => ErrorInvalidCode,
        "too_many_devices" => ErrorTooManyDevices,
        "schedule_login_failed" => ErrorScheduleLoginFailed,
        "schedule_retry_later" => ErrorScheduleRetryLater,
        "schedule_not_configured" => ErrorScheduleNotConfigured,
        VentilationClientException.Network => ErrorNetwork,
        VentilationClientException.Unauthorized => ErrorUnauthorized,
        _ => message,
    };

    /// <summary>German texts.</summary>
    public static readonly UiText German = new()
    {
        IndependenceNotice = "HelioBreeze ist ein unabhängiges Projekt und steht in keiner Verbindung zu Helios Ventilatoren.",
        Online = "Verbunden",
        Offline = "Keine Verbindung",
        Connecting = "Verbinde …",
        NotConfigured = "Nicht eingerichtet",
        Demo = "Demo",
        Loading = "Lade Status …",
        UpdatedAgo = age => $"Stand {age}",
        JustNow = "gerade eben",
        MinutesAgo = n => $"vor {n} min",
        HoursAgo = n => $"vor {n} h",
        DaysAgo = n => n == 1 ? "vor 1 Tag" : $"vor {n} Tagen",
        Stale = "Daten veraltet",

        Outside = "Draußen",
        House = "Haus",
        HeatExchanger = "Wärmetauscher",
        Recovery = "Rückgewinnung",
        HeatRecovery = "Wärmerückgewinnung",
        OutdoorAir = "Außenluft",
        SupplyAir = "Zuluft",
        ExtractAir = "Abluft",
        ExhaustAir = "Fortluft",
        SupplyFan = "Zuluftventilator",
        ExtractFan = "Abluftventilator",
        Rpm = "U/min",

        FanLevel = "Lüfterstufe",
        FansOff = "Lüfter aus",
        Level = n => $"Stufe {n}",
        Automatic = "Automatik",
        Manual = "Manuell",
        AutomaticHint = "Wochenprogramm und Sensoren steuern die Stufe.",

        Party = "Party",
        Quiet = "Ruhe",
        PartyHint = "Mehr Luft für eine Weile",
        QuietHint = "Leiser für eine Weile",
        Start = "Starten",
        Stop = "Beenden",
        Duration = "Dauer",
        MinutesLeft = n => $"noch {n} min",
        ProgramOff = "aus",
        ProgramOn = "läuft",

        Filter = "Filter",
        Days = "Tage",
        FilterChangeDue = "Filterwechsel fällig",
        FilterDueHint = "Zur Steuerung",
        FilterChangeTitle = "Filterwechsel",
        FilterInterval = "Wechselintervall",
        Months = n => n == 1 ? "1 Monat" : $"{n} Monate",
        Save = "Speichern",
        FilterChanged = "Filter gewechselt",
        FilterChangedQuestion = "Wurden die Filter gewechselt? Das Intervall beginnt dann heute neu.",
        Confirm = "Ja, bestätigen",
        Cancel = "Abbrechen",
        ScheduleTitle = "Wochenprogramm",
        ScheduleIntro = "Das Wochenprogramm liest der Controller über die Weboberfläche des Geräts. Dafür braucht er dessen Passwort; es wird nach dem Speichern nicht mehr angezeigt.",
        SchedulePassword = "Passwort der Geräte-Weboberfläche",
        SchedulePasswordStored = "Ein Passwort ist gespeichert.",
        ScheduleRead = time => $"Passwort gespeichert, Wochenprogramm um {time} gelesen.",
        SchedulePasswordRemoved = "Passwort entfernt.",
        ScheduleUnavailable = "Erst ein Gerät im Heimnetz auswählen.",
        ErrorScheduleLoginFailed = "Das Gerät hat das Passwort abgelehnt.",
        ErrorScheduleRetryLater = "Der letzte Versuch ist fehlgeschlagen. Bitte eine Minute warten.",
        ErrorScheduleNotConfigured = "Das Wochenprogramm ist nicht eingerichtet: Passwort auf der Seite Gerät eingeben.",
        ScheduleToday = "Wochenprogramm heute",
        ScheduleProfile = n => n switch { <= 2 => $"Standard {n + 1}", <= 4 => $"Benutzerdefiniert {n - 2}", _ => "Aus" },
        ScheduleUntil = time => $"bis {time} Uhr",
        ScheduleNow = time => $"Jetzt: {time}",
        ScheduleNoneToday = "Heute keine Schaltzeiten",
        ScheduleOnlyAutomatic = "Gilt nur im Automatikbetrieb.",
        ScheduleAutomaticBadge = "nur Automatik",
        ScheduleLevelOff = "Aus",

        Details = "Weitere Werte",
        Holiday = "Urlaub",
        HolidayOff = "aus",
        HolidayInterval = "Intervallbetrieb",
        HolidayConstant = "Dauerbetrieb",
        Period = "Zeitraum",
        HolidayIntervalDetail = (hours, minutes) => $"alle {hours} h für {minutes} min",
        Bypass = "Bypass",
        BypassRoom = "Öffnet ab Raumtemperatur",
        BypassMinOutdoor = "Zu unter Außentemperatur",
        BypassOpen = "Offen",
        BypassClosed = "Geschlossen",
        BypassPositionUnavailable = "Klappenstellung nicht verfügbar",
        Sensors = "Sensoren",
        NoSensors = "Keine externen Sensoren",
        Humidity = "Feuchte",
        Unit = "Gerät",
        Software = "Software",

        Alerts = "Meldungen",
        FilterChangeDueAlert = "Filterwechsel ist fällig.",
        FrostProtection = "Frostschutz des Wärmetauschers ist aktiv.",
        HumiditySensorFault = "Interner Feuchtesensor liefert keinen Wert.",
        SdCardError = "Fehler der SD-Karte.",
        ModuleFailure = "Ein externes Modul ist ausgefallen (siehe Geräteprotokoll).",
        UnitError = (number, message) => $"Gerätefehler {number}: {message}",

        Done = "Übernommen",
        Sending = "Wird an die Anlage übertragen …",
        Close = "Schließen",
        Unverified = "Gesendet, aber nicht bestätigt – der Status wird neu gelesen.",
        FanLevelNotAccepted = "Das Gerät hat die Stufe nicht übernommen (eventuell Mindeststufe am Gerät eingestellt).",
        ModeNotAccepted = "Das Gerät hat den Betriebsmodus nicht übernommen.",
        ProgramNotStarted = "Das Programm ist nicht gestartet.",
        ProgramStillRunning = "Das Programm läuft noch.",
        FilterChangeStillDue = "Das Gerät meldet weiterhin einen fälligen Filterwechsel.",
        FilterIntervalNotAccepted = "Das Gerät hat das Intervall nicht übernommen.",
        ErrorInvalidCommand = "Der Wert liegt außerhalb der Grenzen des Geräts.",
        ErrorUnreachable = "Die Lüftungsanlage ist nicht erreichbar.",
        ErrorTimeout = "Die Lüftungsanlage antwortet nicht rechtzeitig.",
        ErrorProtocol = "Die Lüftungsanlage hat unerwartet geantwortet.",
        ErrorWriteUnconfirmed = "Unklar, ob die Änderung übernommen wurde – der Status wird neu gelesen.",
        ErrorNotConfigured = "Es ist noch keine Lüftungsanlage eingerichtet.",
        ErrorConfigurationLocked = "Die Geräteadresse kann hier nicht geändert werden.",
        ErrorInvalidSubnets = "Der Suchbereich in der Serverkonfiguration ist ungültig.",
        ErrorNetwork = "Der Server ist nicht erreichbar.",
        ErrorUnauthorized = "Diese App ist nicht mehr gekoppelt.",

        SetupTitle = "Lüftungsanlage einrichten",
        SetupIntro = "Suche die Anlage im Heimnetz oder gib ihre IP-Adresse oder ihren Hostnamen ein. Die Adresse wird gespeichert.",
        SetupSimulator = "Die Demo verwendet eine simulierte Lüftungsanlage. Es wird keine echte Anlage verbunden.",
        CurrentUnit = "Aktuelles Gerät",
        SearchNetwork = "Heimnetz durchsuchen",
        Searching = "Suche läuft – das kann bis zu einer Minute dauern …",
        NoneFound = "Keine Lüftungsanlage gefunden.",
        Use = "Verwenden",
        Address = "IP-Adresse oder Hostname",
        AddressPlaceholder = "z. B. 192.168.1.50",
        Connect = "Verbinden",
        UnitInUse = (article, host) => $"{article} unter {host} wird verwendet.",

        Overview = "Übersicht",
        Controls = "Steuerung",
        Apps = "Apps",
        PairTitle = "App koppeln",
        PairIntro = "Erzeuge einen Code und scanne ihn in der App. Der Code gilt einmalig für 10 Minuten.",
        NewCode = "Kopplungscode erzeugen",
        PairingCode = "Kopplungscode",
        ValidUntil = time => $"gültig bis {time} Uhr",
        CodeExpired = "Der Code ist abgelaufen.",
        NoPublicUrl = "PUBLIC_URL ist nicht gesetzt, daher gibt es keinen QR-Code. Gib in der App die Serveradresse und den Code von Hand ein.",
        PairedDevices = "Gekoppelte Geräte",
        DeviceCount = (count, max) => $"{count} von {max}",
        NoDevices = "Noch keine App gekoppelt.",
        PairedAt = "Gekoppelt",
        DeviceId = "Geräte-ID",
        LastSeen = "Zuletzt aktiv",
        Never = "nie",
        Remove = "Entfernen",
        RemoveQuestion = name => $"„{name}“ entfernen? Die App verliert sofort den Zugriff.",
        Log = "Protokoll",
        LogIntro = n => $"Die letzten {n} Einträge dieses Servers, neueste oben. Nach einem Neustart beginnt das Protokoll neu.",
        AllAreas = "Alle Bereiche",
        LevelDebug = "Alles inkl. Debug",
        LevelInformation = "Info und wichtiger",
        LevelWarning = "Nur Warnungen und Fehler",
        LevelError = "Nur Fehler",
        FilterLog = "Text filtern …",
        Pause = "Anhalten",
        Resume = "Fortsetzen",
        NoLogEntries = "Keine passenden Einträge.",

        PairAppTitle = "Mit dem Server koppeln",
        PairAppIntro = "Öffne im Heimnetz die Web-Oberfläche des Servers, erzeuge unter „Apps“ einen Kopplungscode und scanne den QR-Code.",
        ScanQr = "QR-Code scannen",
        EnterManually = "Oder von Hand eingeben",
        ServerAddress = "Serveradresse",
        Pair = "Koppeln",
        PairingInProgress = "Kopple …",
        NotAPairingCode = "Das ist kein Kopplungscode für diese App.",
        CameraDenied = "Ohne Kamerazugriff bitte Serveradresse und Code von Hand eingeben.",
        Settings = "Einstellungen",
        Server = "Server",
        ThisDevice = "Dieses Gerät",
        LiveUpdates = "Live-Aktualisierung",
        LiveOn = "verbunden",
        LiveOff = "getrennt – verbinde neu …",
        ConnectionLost = "Verbindung unterbrochen",
        ConnectionLabel = "Verbindung",
        InstallationName = "Name der Anlage",
        InstallationNameHint = "Erscheint in der Titelzeile und bleibt auf diesem Handy.",
        InstallationNameError = "Der Name konnte nicht gespeichert werden.",
        PairStorageError = "Die Kopplung konnte nicht auf diesem Handy gespeichert werden.",
        InvalidServerAddress = "Gib eine vollständige Serveradresse mit https:// oder http:// ein.",
        Pairing = "Kopplung",
        NameOnServer = "Name auf dem Server",
        PairingIdentityHint = "Unter „Apps“ auf dem Server findest du diese Kopplung unter demselben Namen und derselben ID.",
        UnknownPairingDate = "Nicht verfügbar",
        AboutApp = "Über die App",
        OperatingState = "Betriebszustand",
        NoActiveAlerts = "Keine aktiven Meldungen",
        LastReportedAlerts = "Zuletzt gemeldeter Stand",
        SeverityError = "Fehler",
        SeverityWarning = "Warnung",
        SeverityInfo = "Hinweis",
        RoomThreshold = "Raum-Solltemperatur",
        OutdoorThreshold = "Min. Außentemperatur",
        Ventilation = "Lüftung",
        Airflow = "Luftströme",
        AppNavigation = "App-Navigation",
        Unpair = "Entkoppeln",
        UnpairQuestion = "App vom Server entkoppeln? Danach ist ein neuer Kopplungscode nötig.",
        Version = "Version",
        ErrorInvalidCode = "Der Kopplungscode ist ungültig oder abgelaufen. Erzeuge einen neuen.",
        ErrorTooManyDevices = "Es sind schon zu viele Geräte gekoppelt. Entferne eines in der Web-Oberfläche.",
    };

    /// <summary>English texts.</summary>
    public static readonly UiText English = new()
    {
        IndependenceNotice = "HelioBreeze is an independent project, not affiliated with or endorsed by Helios Ventilatoren.",
        Online = "Connected",
        Offline = "No connection",
        Connecting = "Connecting …",
        NotConfigured = "Not set up",
        Demo = "Demo",
        Loading = "Loading status …",
        UpdatedAgo = age => $"Updated {age}",
        JustNow = "just now",
        MinutesAgo = n => $"{n} min ago",
        HoursAgo = n => $"{n} h ago",
        DaysAgo = n => n == 1 ? "1 day ago" : $"{n} days ago",
        Stale = "Data is stale",

        Outside = "Outside",
        House = "House",
        HeatExchanger = "Heat exchanger",
        Recovery = "Recovery",
        HeatRecovery = "Heat recovery",
        OutdoorAir = "Outdoor air",
        SupplyAir = "Supply air",
        ExtractAir = "Extract air",
        ExhaustAir = "Exhaust air",
        SupplyFan = "Supply fan",
        ExtractFan = "Extract fan",
        Rpm = "rpm",

        FanLevel = "Fan level",
        FansOff = "Fans off",
        Level = n => $"Level {n}",
        Automatic = "Automatic",
        Manual = "Manual",
        AutomaticHint = "The weekly program and sensors choose the level.",

        Party = "Party",
        Quiet = "Quiet",
        PartyHint = "More air for a while",
        QuietHint = "Quieter for a while",
        Start = "Start",
        Stop = "Stop",
        Duration = "Duration",
        MinutesLeft = n => $"{n} min left",
        ProgramOff = "off",
        ProgramOn = "running",

        Filter = "Filter",
        Days = "days",
        FilterChangeDue = "Filter change due",
        FilterDueHint = "Go to controls",
        FilterChangeTitle = "Filter change",
        FilterInterval = "Change interval",
        Months = n => n == 1 ? "1 month" : $"{n} months",
        Save = "Save",
        FilterChanged = "Filters changed",
        FilterChangedQuestion = "Were the filters changed? The interval then restarts today.",
        Confirm = "Yes, confirm",
        Cancel = "Cancel",
        ScheduleTitle = "Weekly program",
        ScheduleIntro = "The controller reads the weekly program through the unit's web interface. It needs the unit's password for that; it is not shown again after saving.",
        SchedulePassword = "Password of the unit's web interface",
        SchedulePasswordStored = "A password is stored.",
        ScheduleRead = time => $"Password saved, weekly program read at {time}.",
        SchedulePasswordRemoved = "Password removed.",
        ScheduleUnavailable = "Select a unit in the home network first.",
        ErrorScheduleLoginFailed = "The unit rejected the password.",
        ErrorScheduleRetryLater = "The last attempt failed. Please wait a minute.",
        ErrorScheduleNotConfigured = "The weekly program is not set up: enter the password on the Unit page.",
        ScheduleToday = "Today's program",
        ScheduleProfile = n => n switch { <= 2 => $"Standard {n + 1}", <= 4 => $"Custom {n - 2}", _ => "Off" },
        ScheduleUntil = time => $"until {time}",
        ScheduleNow = time => $"Now: {time}",
        ScheduleNoneToday = "No switching times today",
        ScheduleOnlyAutomatic = "Applies in automatic mode only.",
        ScheduleAutomaticBadge = "automatic only",
        ScheduleLevelOff = "Off",

        Details = "More values",
        Holiday = "Holiday",
        HolidayOff = "off",
        HolidayInterval = "Interval",
        HolidayConstant = "Constant",
        Period = "Period",
        HolidayIntervalDetail = (hours, minutes) => $"every {hours} h for {minutes} min",
        Bypass = "Bypass",
        BypassRoom = "Opens above room temperature",
        BypassMinOutdoor = "Closed below outdoor temperature",
        BypassOpen = "Open",
        BypassClosed = "Closed",
        BypassPositionUnavailable = "Flap position unavailable",
        Sensors = "Sensors",
        NoSensors = "No external sensors",
        Humidity = "Humidity",
        Unit = "Unit",
        Software = "Software",

        Alerts = "Alerts",
        FilterChangeDueAlert = "Filter change is due.",
        FrostProtection = "Heat exchanger frost protection is active.",
        HumiditySensorFault = "Internal humidity sensor delivers no value.",
        SdCardError = "SD card error.",
        ModuleFailure = "An external module failed (see unit log).",
        UnitError = (number, message) => $"Unit error {number}: {message}",

        Done = "Done",
        Sending = "Sending to the unit …",
        Close = "Close",
        Unverified = "Sent but not confirmed – the status is read again.",
        FanLevelNotAccepted = "The unit did not take the level (a minimum level may be set on the unit).",
        ModeNotAccepted = "The unit did not take the operating mode.",
        ProgramNotStarted = "The program did not start.",
        ProgramStillRunning = "The program is still running.",
        FilterChangeStillDue = "The unit still reports a filter change as due.",
        FilterIntervalNotAccepted = "The unit did not take the interval.",
        ErrorInvalidCommand = "The value is outside the unit's limits.",
        ErrorUnreachable = "The ventilation unit is unreachable.",
        ErrorTimeout = "The ventilation unit did not answer in time.",
        ErrorProtocol = "The ventilation unit answered unexpectedly.",
        ErrorWriteUnconfirmed = "The change may or may not have been applied – the status is read again.",
        ErrorNotConfigured = "No ventilation unit is set up yet.",
        ErrorConfigurationLocked = "The unit address cannot be changed here.",
        ErrorInvalidSubnets = "The search range in the server configuration is invalid.",
        ErrorNetwork = "The server is unreachable.",
        ErrorUnauthorized = "This app is no longer paired.",

        SetupTitle = "Set up ventilation unit",
        SetupIntro = "Search your home network for the unit or enter its IP address or hostname. The address is saved.",
        SetupSimulator = "The demo uses a simulated ventilation unit. It does not connect to a real unit.",
        CurrentUnit = "Current unit",
        SearchNetwork = "Search home network",
        Searching = "Searching – this can take up to a minute …",
        NoneFound = "No ventilation unit found.",
        Use = "Use",
        Address = "IP address or host name",
        AddressPlaceholder = "e.g. 192.168.1.50",
        Connect = "Connect",
        UnitInUse = (article, host) => $"Using {article} at {host}.",

        Overview = "Overview",
        Controls = "Controls",
        Apps = "Apps",
        PairTitle = "Pair the app",
        PairIntro = "Create a code and scan it in the app. The code works once, for 10 minutes.",
        NewCode = "Create pairing code",
        PairingCode = "Pairing code",
        ValidUntil = time => $"valid until {time}",
        CodeExpired = "The code expired.",
        NoPublicUrl = "PUBLIC_URL is not set, so there is no QR code. Enter the server address and the code in the app by hand.",
        PairedDevices = "Paired devices",
        DeviceCount = (count, max) => $"{count} of {max}",
        NoDevices = "No app paired yet.",
        PairedAt = "Paired",
        DeviceId = "Device ID",
        LastSeen = "Last active",
        Never = "never",
        Remove = "Remove",
        RemoveQuestion = name => $"Remove \"{name}\"? The app loses access immediately.",
        Log = "Log",
        LogIntro = n => $"The last {n} entries of this server, newest first. The log starts over after a restart.",
        AllAreas = "All areas",
        LevelDebug = "Everything incl. debug",
        LevelInformation = "Info and above",
        LevelWarning = "Warnings and errors",
        LevelError = "Errors only",
        FilterLog = "Filter text …",
        Pause = "Pause",
        Resume = "Resume",
        NoLogEntries = "No matching entries.",

        PairAppTitle = "Pair with the server",
        PairAppIntro = "Open the server's web UI in your home network, create a pairing code under \"Apps\" and scan the QR code.",
        ScanQr = "Scan QR code",
        EnterManually = "Or enter it by hand",
        ServerAddress = "Server address",
        Pair = "Pair",
        PairingInProgress = "Pairing …",
        NotAPairingCode = "This is not a pairing code for this app.",
        CameraDenied = "Without camera access, enter the server address and code by hand.",
        Settings = "Settings",
        Server = "Server",
        ThisDevice = "This device",
        LiveUpdates = "Live updates",
        LiveOn = "connected",
        LiveOff = "disconnected – reconnecting …",
        ConnectionLost = "Connection lost",
        ConnectionLabel = "Connection",
        InstallationName = "Installation name",
        InstallationNameHint = "Shown in the title bar and stored only on this phone.",
        InstallationNameError = "The name could not be saved.",
        PairStorageError = "The pairing could not be saved on this phone.",
        InvalidServerAddress = "Enter a full server address starting with https:// or http://.",
        Pairing = "Pairing",
        NameOnServer = "Name on the server",
        PairingIdentityHint = "Under Apps on the server, this pairing has the same name and ID.",
        UnknownPairingDate = "Not available",
        AboutApp = "About the app",
        OperatingState = "Operating state",
        NoActiveAlerts = "No active alerts",
        LastReportedAlerts = "Last reported status",
        SeverityError = "Error",
        SeverityWarning = "Warning",
        SeverityInfo = "Information",
        RoomThreshold = "Room setpoint",
        OutdoorThreshold = "Min. outdoor temperature",
        Ventilation = "Ventilation",
        Airflow = "Airflow",
        AppNavigation = "App navigation",
        Unpair = "Unpair",
        UnpairQuestion = "Unpair this app from the server? A new pairing code is needed afterwards.",
        Version = "Version",
        ErrorInvalidCode = "The pairing code is invalid or expired. Create a new one.",
        ErrorTooManyDevices = "Too many devices are paired already. Remove one in the web UI.",
    };
}
