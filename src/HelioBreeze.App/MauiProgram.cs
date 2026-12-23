using HelioBreeze.App.Services;
using HelioBreeze.UI;
using Microsoft.AspNetCore.Components.WebView.Maui;
using ZXing.Net.Maui.Controls;

namespace HelioBreeze.App;

/// <summary>Builds the app: a Blazor web view with the shared UI components, talking to the server's API only.</summary>
public static class MauiProgram
{
    /// <summary>Creates the app.</summary>
    /// <returns>The MAUI app.</returns>
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder.UseMauiApp<App>().UseBarcodeReader();
        builder.Services.AddMauiBlazorWebView();
#if DEBUG
        builder.Services.AddBlazorWebViewDeveloperTools();
#endif
        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddSingleton<AppSession>();
        builder.Services.AddSingleton<IVentilationClient>(services => services.GetRequiredService<AppSession>());

        var app = builder.Build();
#if ANDROID
        Platforms.Android.Widget.HelioBreezeWidget.Follow(app.Services.GetRequiredService<AppSession>());
#endif
        return app;
    }
}

/// <summary>The application: one window with the Blazor page; refreshes when it comes back to the foreground.</summary>
/// <param name="session">The server session.</param>
public sealed class App(AppSession session) : Application
{
    /// <inheritdoc />
    protected override Window CreateWindow(IActivationState? activationState)
    {
        var window = new Window(new MainPage()) { Title = "HelioBreeze" };
        window.Resumed += (_, _) => _ = session.RefreshAsync();
        return window;
    }
}

/// <summary>Hosts the Blazor UI.</summary>
public sealed class MainPage : ContentPage
{
    /// <summary>Creates the page with the web view.</summary>
    public MainPage()
    {
        SafeAreaEdges = SafeAreaEdges.All;
        var webView = new BlazorWebView { HostPage = "wwwroot/index.html" };
        webView.RootComponents.Add(new RootComponent { Selector = "#app", ComponentType = typeof(Components.Routes) });
        Content = webView;
    }
}
