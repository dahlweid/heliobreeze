using Android.App;
using Android.Appwidget;
using Android.Content;
using Android.Widget;
using HelioBreeze.App.Services;
using HelioBreeze.Client;
using HelioBreeze.Contracts;
using HelioBreeze.UI;
using AndroidApplication = Android.App.Application;

namespace HelioBreeze.App.Platforms.Android.Widget;

/// <summary>
/// Home-screen widget: fan level, mode, outdoor and supply temperature and the data age, with buttons for one level down,
/// one level up and party. Talks to the server's HTTP API with the app's stored pairing; works without the app running.
/// </summary>
[BroadcastReceiver(Name = "de.dahlweid.heliobreeze.HelioBreezeWidget", Label = "HelioBreeze", Exported = true)]
[IntentFilter([AppWidgetManager.ActionAppwidgetUpdate])]
[MetaData(AppWidgetManager.MetaDataAppwidgetProvider, Resource = "@xml/heliobreeze_widget_info")]
public sealed class HelioBreezeWidget : AppWidgetProvider
{
    private const string ActionDown = "de.dahlweid.heliobreeze.widget.DOWN";
    private const string ActionUp = "de.dahlweid.heliobreeze.widget.UP";
    private const string ActionParty = "de.dahlweid.heliobreeze.widget.PARTY";

    /// <summary>Redraws the widget whenever the running app receives a new state.</summary>
    /// <param name="session">The app's session.</param>
    public static void Follow(AppSession session) =>
        session.StateChanged += state => Render(AndroidApplication.Context, state);

    /// <inheritdoc />
    public override void OnUpdate(Context? context, AppWidgetManager? appWidgetManager, int[]? appWidgetIds)
    {
        if (context is null)
            return;
        Render(context, CredentialStore.LoadState());
        RunInBackground(context, action: null);
    }

    /// <inheritdoc />
    public override void OnReceive(Context? context, Intent? intent)
    {
        base.OnReceive(context, intent);
        if (context is not null && intent?.Action is ActionDown or ActionUp or ActionParty)
            RunInBackground(context, intent.Action);
    }

    /// <summary>Keeps the broadcast alive while the request runs.</summary>
    private void RunInBackground(Context context, string? action)
    {
        var pending = GoAsync();
        _ = Task.Run(async () =>
        {
            try
            {
                await RefreshAsync(context, action);
            }
            finally
            {
                pending?.Finish();
            }
        });
    }

    /// <summary>Reads the state, executes the button's command if any, and redraws.</summary>
    private static async Task RefreshAsync(Context context, string? action)
    {
        if (await CredentialStore.LoadAsync() is not { } connection)
        {
            Render(context, null, UiText.Current.PairAppTitle);
            return;
        }

        await using var client = new ApiVentilationClient(connection);
        try
        {
            var state = await client.GetStateAsync();
            if (Command(action, state.Status) is { } command)
            {
                Render(context, state, "…");
                await client.ExecuteAsync(command);
                state = await client.GetStateAsync();
            }

            CredentialStore.SaveState(state);
            Render(context, state);
        }
        catch (VentilationClientException ex)
        {
            if (ex.Code == VentilationClientException.Unauthorized)
                CredentialStore.Clear();
            Render(context, CredentialStore.LoadState(), UiText.Current.Error(ex.Code, ex.Message));
        }
    }

    /// <summary>The command a button stands for; null at the end of the level range or without a status.</summary>
    private static VentilationCommand? Command(string? action, VentilationStatus? status) => (action, status) switch
    {
        (ActionDown, { FanLevel: > 0 } s) => new SetFanLevel(s.FanLevel - 1),
        (ActionUp, { FanLevel: < VentilationLimits.MaxFanLevel } s) => new SetFanLevel(s.FanLevel + 1),
        (ActionParty, not null) => new StartProgram(ProgramKind.Party, VentilationLimits.DefaultProgramMinutes),
        _ => null,
    };

    /// <summary>Draws all instances of the widget.</summary>
    /// <param name="context">Android context.</param>
    /// <param name="state">State to show; null when unknown.</param>
    /// <param name="note">Replaces the age, e.g. "…" while a command runs or an error.</param>
    private static void Render(Context context, ControllerState? state, string? note = null)
    {
        var t = UiText.Current;
        var views = new RemoteViews(context.PackageName, Resource.Layout.heliobreeze_widget);
        var status = state?.Status;

        views.SetTextViewText(Resource.Id.widget_level, status switch
        {
            null => state is null ? "–" : t.Connection(state.Connection),
            { Party.Active: true } s => $"{t.Party} · {(s.Party.RemainingMinutes is { } left ? t.MinutesLeft(left) : t.ProgramOn)}",
            { Quiet.Active: true } s => $"{t.Quiet} · {(s.Quiet.RemainingMinutes is { } left ? t.MinutesLeft(left) : t.ProgramOn)}",
            var s => $"{(s.FanLevel == 0 ? t.FansOff : t.Level(s.FanLevel))} · {(s.Mode == OperatingMode.Automatic ? t.Automatic : t.Manual)}",
        });
        views.SetTextViewText(Resource.Id.widget_temps, status is null ? ""
            : $"{t.OutdoorAir} {Format.Temperature(status.Temperatures.Outdoor)} · {t.SupplyAir} {Format.Temperature(status.Temperatures.Supply)}");
        views.SetTextViewText(Resource.Id.widget_age, note
            ?? (status is null ? "" : t.UpdatedAgo(Format.Ago(status.ReadAt, DateTimeOffset.UtcNow))));

        var busy = note == "…";
        views.SetBoolean(Resource.Id.widget_down, "setEnabled", !busy && status is { FanLevel: > 0 });
        views.SetBoolean(Resource.Id.widget_up, "setEnabled", !busy && status is { FanLevel: < VentilationLimits.MaxFanLevel });
        views.SetBoolean(Resource.Id.widget_party, "setEnabled", !busy && status is not null);
        views.SetOnClickPendingIntent(Resource.Id.widget_down, Broadcast(context, ActionDown, 1));
        views.SetOnClickPendingIntent(Resource.Id.widget_up, Broadcast(context, ActionUp, 2));
        views.SetOnClickPendingIntent(Resource.Id.widget_party, Broadcast(context, ActionParty, 3));
        views.SetOnClickPendingIntent(Resource.Id.widget_root, OpenApp(context));

        var manager = AppWidgetManager.GetInstance(context);
        var ids = manager?.GetAppWidgetIds(new ComponentName(context, Java.Lang.Class.FromType(typeof(HelioBreezeWidget))));
        if (manager is not null && ids is { Length: > 0 })
            manager.UpdateAppWidget(ids, views);
    }

    private static PendingIntent? Broadcast(Context context, string action, int requestCode)
    {
        var intent = new Intent(context, typeof(HelioBreezeWidget)).SetAction(action);
        return PendingIntent.GetBroadcast(context, requestCode, intent, PendingIntentFlags.UpdateCurrent | PendingIntentFlags.Immutable);
    }

    private static PendingIntent? OpenApp(Context context)
    {
        var intent = new Intent(context, typeof(MainActivity)).SetFlags(ActivityFlags.NewTask | ActivityFlags.SingleTop);
        return PendingIntent.GetActivity(context, 0, intent, PendingIntentFlags.UpdateCurrent | PendingIntentFlags.Immutable);
    }
}
