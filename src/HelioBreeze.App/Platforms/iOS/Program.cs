using UIKit;

namespace HelioBreeze.App.Platforms.iOS;

/// <summary>iOS entry point.</summary>
public static class Program
{
    private static void Main(string[] args) => UIApplication.Main(args, null, typeof(AppDelegate));
}
