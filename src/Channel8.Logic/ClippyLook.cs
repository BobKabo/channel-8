using System.Text.Json;
using Channel8.Logic.Ui;

namespace Channel8.Logic;

/// <summary>Woher die Akzentfarbe kommt. Ohne Verlauf heißt Gradient dasselbe wie Windows.</summary>
public enum AccentSource { Gradient, Windows, Own }

public sealed record ClippyPreset(string Name, string EnglishName, IReadOnlyList<string> Colors, int Angle);

/// <summary>Was man am Design Clippy einstellen kann. Farben immer als #RRGGBB.</summary>
public sealed record ClippyLook
{
    public const int MinColors = 2;
    public const int MaxColors = 5;
    public const int MaxOwnAccents = 6;

    /// <summary>Namen und Farbwerte wie in Clippy, damit man dort und hier dasselbe wählen kann.</summary>
    public static IReadOnlyList<ClippyPreset> Presets { get; } =
    [
        new("Lila Nacht", "Purple Night", ["#2B1055", "#7597DE"], 135),
        new("Sonnenuntergang", "Sunset", ["#3A1C71", "#D76D77", "#FFAF7B"], 120),
        new("Ozean", "Ocean", ["#0F2027", "#203A43", "#2C5364"], 90),
        new("Neon", "Neon", ["#FC466B", "#3F5EFB"], 45),
        new("Wald", "Forest", ["#0B3D2E", "#3A7D44", "#A8C686"], 160),
        new("Glut", "Embers", ["#200122", "#6F0000"], 90),
        new("Pink", "Pink", ["#41295A", "#FF5FA2"], 135),
    ];

    public static IReadOnlyList<string> Accents { get; } =
        ["#FF4D5E", "#FF7A3D", "#FFC83D", "#3DDC84", "#2BD4C8", "#3DA5FF", "#6C7BFF", "#A66BFF", "#FF5FB0", "#E8E8F0"];

    public bool Gradient { get; init; } = true;
    public IReadOnlyList<string> Colors { get; init; } = Presets[0].Colors;

    /// <summary>Grad, 0 = von links nach rechts, 90 = von oben nach unten.</summary>
    public int Angle { get; init; } = Presets[0].Angle;

    /// <summary>Wie stark der Verlauf durchscheint, 10 bis 100.</summary>
    public int Strength { get; init; } = 55;

    public AccentSource Accent { get; init; }

    /// <summary>Gilt bei <see cref="AccentSource.Own"/>.</summary>
    public string AccentColor { get; init; } = Accents[5];

    /// <summary>Selbst gemischte Akzentfarben, stehen hinter den fertigen.</summary>
    public IReadOnlyList<string> OwnAccents { get; init; } = [];

    /// <summary>Liest das Aussehen aus den Einstellungen von Clippy. null = nicht lesbar.</summary>
    public static ClippyLook? FromClippy(string json)
    {
        try
        {
            using var file = JsonDocument.Parse(json);
            var theme = file.RootElement.GetProperty("Theme");
            var accent = Text(file.RootElement, "AccentColor");
            return new ClippyLook
            {
                Gradient = theme.GetProperty("Enabled").GetBoolean(),
                Colors = Texts(theme, "Colors"),
                Angle = Number(theme.GetProperty("Angle").GetDouble()),
                Strength = Number(theme.GetProperty("Strength").GetDouble() * 100),
                Accent = Rgb.IsHex(accent) ? AccentSource.Own
                    : string.Equals(accent, "windows", StringComparison.OrdinalIgnoreCase) ? AccentSource.Windows : AccentSource.Gradient,
                AccentColor = accent,
                OwnAccents = Texts(file.RootElement, "AccentChoices"),
            }.Repair();
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            return null;
        }

        static string Text(JsonElement parent, string name) =>
            parent.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString()!.Trim() : "";

        static List<string> Texts(JsonElement parent, string name) =>
            parent.TryGetProperty(name, out var list) && list.ValueKind == JsonValueKind.Array
                ? [.. list.EnumerateArray().Where(v => v.ValueKind == JsonValueKind.String).Select(v => v.GetString()!)] : [];

        static int Number(double value) => (int)Math.Round(Math.Clamp(value, -10000, 10000));
    }

    /// <summary>Von Hand geänderte Werte zurück in den erlaubten Bereich.</summary>
    public ClippyLook Repair()
    {
        var standard = new ClippyLook();
        List<string> colors = [.. Valid(Colors).Take(MaxColors)];
        var accent = Rgb.IsHex(AccentColor) ? AccentColor.ToUpperInvariant() : null;
        List<string> own = [.. Valid(OwnAccents).Except(Accents).Distinct()];
        if (Accent == AccentSource.Own && accent is not null && !Accents.Contains(accent))
        {
            // Die gewählte Farbe muss in der Auswahl stehen, auch wenn es zu viele sind
            own = [accent, .. own.Where(c => c != accent)];
        }

        return this with
        {
            Colors = colors.Count >= MinColors ? colors : standard.Colors,
            Angle = Math.Clamp(Angle, 0, 360),
            Strength = Math.Clamp(Strength, 10, 100),
            Accent = !Enum.IsDefined(Accent) || (Accent == AccentSource.Own && accent is null) ? standard.Accent : Accent,
            AccentColor = accent ?? standard.AccentColor,
            OwnAccents = [.. own.Take(MaxOwnAccents)],
        };

        static IEnumerable<string> Valid(IReadOnlyList<string>? list) => (list ?? []).Where(Rgb.IsHex).Select(c => c.ToUpperInvariant());
    }

    // Listen vergleicht ein Record sonst nur nach der Adresse
    public bool Equals(ClippyLook? other) => other is not null
        && (Gradient, Angle, Strength, Accent, AccentColor) == (other.Gradient, other.Angle, other.Strength, other.Accent, other.AccentColor)
        && Colors.SequenceEqual(other.Colors) && OwnAccents.SequenceEqual(other.OwnAccents);

    public override int GetHashCode() => HashCode.Combine(Gradient, Colors.Count, Angle, Strength, Accent, AccentColor, OwnAccents.Count);
}
