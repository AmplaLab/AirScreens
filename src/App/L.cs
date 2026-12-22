// Idioma dos textos: português ou inglês. "auto" segue o idioma do Windows (português → português, o resto → inglês).
using System.Globalization;

namespace AirScreens;

public static class L
{
    public static bool En { get; private set; }

    public static void Set(string? choice, CultureInfo? windows = null)
    {
        var ui = windows ?? CultureInfo.CurrentUICulture;
        En = choice switch
        {
            "en" => true,
            "pt" => false,
            _ => !string.Equals(ui.TwoLetterISOLanguageName, "pt", StringComparison.OrdinalIgnoreCase),
        };
    }

    /// <summary>O texto no idioma escolhido.</summary>
    public static string T(string pt, string en) => En ? en : pt;
}
