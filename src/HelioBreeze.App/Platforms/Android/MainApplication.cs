using Android.App;
using Android.Runtime;

namespace HelioBreeze.App.Platforms.Android;

/// <summary>Android application entry point.</summary>
#if DEBUG
// Debug builds may talk to a development server over plain HTTP; release builds are HTTPS-only.
[Application(UsesCleartextTraffic = true)]
#else
[Application]
#endif
public sealed class MainApplication(IntPtr handle, JniHandleOwnership ownership) : MauiApplication(handle, ownership)
{
    /// <inheritdoc />
    protected override MauiApp CreateMauiApp() => MauiProgram.CreateMauiApp();
}
