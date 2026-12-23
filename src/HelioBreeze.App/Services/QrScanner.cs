using ZXing.Net.Maui;
using ZXing.Net.Maui.Controls;

namespace HelioBreeze.App.Services;

/// <summary>Scans a QR code with the camera on a full-screen page.</summary>
public static class QrScanner
{
    /// <summary>Asks for camera access and shows the scanner until a code is read or the user closes it.</summary>
    /// <param name="cancelText">Label of the close button.</param>
    /// <returns>The scanned text, or null when cancelled or the camera may not be used.</returns>
    public static async Task<string?> ScanAsync(string cancelText)
    {
        if (await Permissions.RequestAsync<Permissions.Camera>() != PermissionStatus.Granted)
            return null;

        var page = new ScanPage(cancelText);
        var navigation = Application.Current!.Windows[0].Page!.Navigation;
        await navigation.PushModalAsync(page);
        try
        {
            return await page.Result;
        }
        finally
        {
            await navigation.PopModalAsync();
        }
    }

    /// <summary>Camera preview with a close button; completes on the first QR code.</summary>
    private sealed class ScanPage : ContentPage
    {
        private readonly TaskCompletionSource<string?> _result = new();

        public ScanPage(string cancelText)
        {
            BackgroundColor = Colors.Black;
            var reader = new CameraBarcodeReaderView
            {
                Options = new BarcodeReaderOptions { Formats = BarcodeFormat.QrCode, AutoRotate = true, Multiple = false },
            };
            reader.BarcodesDetected += (_, e) =>
            {
                if (e.Results.FirstOrDefault()?.Value is { Length: > 0 } text)
                    _result.TrySetResult(text);
            };
            var cancel = new Button { Text = cancelText, Margin = new Thickness(24), HorizontalOptions = LayoutOptions.Center };
            cancel.Clicked += (_, _) => _result.TrySetResult(null);
            Content = new Grid
            {
                RowDefinitions = [new RowDefinition(GridLength.Star), new RowDefinition(GridLength.Auto)],
                Children = { reader, cancel },
            };
            Grid.SetRow(cancel, 1);
        }

        public Task<string?> Result => _result.Task;

        protected override bool OnBackButtonPressed()
        {
            _result.TrySetResult(null);
            return true;
        }
    }
}
