using Foundation;

namespace HelioBreeze.App.Platforms.iOS;

/// <summary>Creates the iOS app.</summary>
[Register("AppDelegate")]
public sealed class AppDelegate : MauiUIApplicationDelegate
{
    /// <inheritdoc />
    protected override MauiApp CreateMauiApp() => MauiProgram.CreateMauiApp();
}
