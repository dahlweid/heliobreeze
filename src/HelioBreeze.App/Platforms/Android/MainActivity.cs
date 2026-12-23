using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;
using HelioBreeze.App.Services;
using HelioBreeze.Contracts;

namespace HelioBreeze.App.Platforms.Android;

/// <summary>The app's only activity; also opens pairing links (<c>heliobreeze://pair?…</c>) scanned with the camera.</summary>
[Activity(Theme = "@style/Maui.SplashTheme", MainLauncher = true, LaunchMode = LaunchMode.SingleTop,
    ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation | ConfigChanges.UiMode | ConfigChanges.ScreenLayout
        | ConfigChanges.SmallestScreenSize | ConfigChanges.Density)]
[IntentFilter([Intent.ActionView], Categories = [Intent.CategoryDefault, Intent.CategoryBrowsable], DataScheme = PairingLink.Scheme, DataHost = "pair")]
public sealed class MainActivity : MauiAppCompatActivity
{
    /// <inheritdoc />
    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        HandleLink(Intent);
    }

    /// <inheritdoc />
    protected override void OnNewIntent(Intent? intent)
    {
        base.OnNewIntent(intent);
        HandleLink(intent);
    }

    private static void HandleLink(Intent? intent)
    {
        if (intent?.Action == Intent.ActionView && intent.DataString is { } link)
            AppLinks.Receive(link);
    }
}
