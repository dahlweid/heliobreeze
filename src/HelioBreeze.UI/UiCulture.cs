using System.Globalization;

namespace HelioBreeze.UI;

/// <summary>
/// The culture a component was created in. Renders triggered by background events (polling, other clients) run on the
/// thread raising the event, with its culture, so components capture their culture and apply it when rendering.
/// </summary>
/// <param name="Culture">Culture for formatting numbers and dates.</param>
/// <param name="UICulture">Culture selecting <see cref="UiText"/>.</param>
public readonly record struct UiCulture(CultureInfo Culture, CultureInfo UICulture)
{
    /// <summary>Captures the current culture.</summary>
    /// <returns>The current culture.</returns>
    public static UiCulture Capture() => new(CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture);

    /// <summary>
    /// Makes this the current culture. Call it at the start of the markup: child components of the same render batch
    /// are rendered synchronously afterwards and use it too.
    /// </summary>
    public void Apply()
    {
        if (Culture is null)
            return;
        CultureInfo.CurrentCulture = Culture;
        CultureInfo.CurrentUICulture = UICulture;
    }
}
