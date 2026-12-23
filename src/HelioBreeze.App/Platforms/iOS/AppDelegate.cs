using Foundation;
using HelioBreeze.App.Services;
using UIKit;

namespace HelioBreeze.App.Platforms.iOS;

/// <summary>iOS application delegate; also receives pairing links.</summary>
[Register("AppDelegate")]
public sealed class AppDelegate : MauiUIApplicationDelegate
{
    /// <inheritdoc />
    protected override MauiApp CreateMauiApp() => MauiProgram.CreateMauiApp();

    /// <inheritdoc />
    public override bool OpenUrl(UIApplication application, NSUrl url, NSDictionary options)
    {
        if (url.AbsoluteString is { } link)
            AppLinks.Receive(link);
        return true;
    }
}
