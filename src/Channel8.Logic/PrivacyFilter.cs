using System.Text.RegularExpressions;

namespace Channel8.Logic;

/// <summary>Protokoll und Bericht schickt man weiter: Der Windows-Name und die Kennung des USB-Geräts müssen nicht drinstehen.</summary>
public static partial class PrivacyFilter
{
    public static string Clean(string text, string userProfile, string userName)
    {
        if (userProfile.Length > 0)
        {
            // OBS schreibt Pfade mit „/“
            text = text.Replace(userProfile, "%UserProfile%", StringComparison.OrdinalIgnoreCase)
                .Replace(userProfile.Replace('\\', '/'), "%UserProfile%", StringComparison.OrdinalIgnoreCase);
        }

        // Sehr kurze Namen stecken zu oft in anderen Wörtern
        if (userName.Length >= 3)
        {
            text = Regex.Replace(text, $@"(?<!\w){Regex.Escape(userName)}(?!\w)", "%UserName%", RegexOptions.IgnoreCase);
        }

        return UsbInstance().Replace(text, "$1…");
    }

    /// <summary><c>\\?\usb#vid_07ca&amp;pid_2553#SERIENNUMMER#{…}</c>: Hersteller und Modell bleiben, die Nummer nicht.</summary>
    [GeneratedRegex(@"(\\\\\?\\[^#\s]+#[^#\s]+#)[^#\s]+")]
    private static partial Regex UsbInstance();
}
