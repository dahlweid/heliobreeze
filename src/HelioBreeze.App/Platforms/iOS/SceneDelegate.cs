using Foundation;
using HelioBreeze.App.Services;
using Microsoft.Maui;
using UIKit;

namespace HelioBreeze.App.Platforms.iOS;

[Register("SceneDelegate")]
public sealed class SceneDelegate : MauiUISceneDelegate
{
    public override void WillConnect(UIScene scene, UISceneSession session, UISceneConnectionOptions connectionOptions)
    {
        // AppLinks buffers the cold-start link before MAUI creates the window.
        ReceiveLinks(connectionOptions.UrlContexts);
        base.WillConnect(scene, session, connectionOptions);
    }

    public override bool OpenUrl(UIScene scene, NSSet<UIOpenUrlContext> urlContexts)
    {
        var handled = base.OpenUrl(scene, urlContexts);
        return ReceiveLinks(urlContexts) || handled;
    }

    private static bool ReceiveLinks(NSSet<UIOpenUrlContext> urlContexts)
    {
        var handled = false;
        foreach (var context in urlContexts)
        {
            if (context.Url.AbsoluteString is { } link)
            {
                AppLinks.Receive(link);
                handled = true;
            }
        }
        return handled;
    }
}
