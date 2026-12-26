namespace Channel8.Logic.Ui;

/// <summary>
/// Alle Farben, die aus einem <see cref="ClippyLook"/> folgen. Flächen (Knöpfe, Regler, Schalter) sind immer einfarbig,
/// nur Ränder und Leuchten bekommen den ganzen Verlauf.
/// </summary>
/// <param name="Fill">Genau die gewählte Farbe, auch wenn sie dunkel ist.</param>
/// <param name="Bright">Dieselbe Farbe, so hell, dass dünne Zeichen lesbar sind.</param>
/// <param name="Rail">Für Regler: wie <paramref name="Fill"/>, nur bei dunklen Farben so viel heller, dass man die dünne Linie sieht.</param>
/// <param name="OnFill">Schrift auf <paramref name="Fill"/>.</param>
/// <param name="Glow">Farben für Ränder, von links nach rechts.</param>
/// <param name="Bare">Der Verlauf auf dunklem Grund, deckend. Leer = kein Verlauf.</param>
/// <param name="Covered">Derselbe Verlauf hinter Schrift, so weit abgedunkelt wie nötig.</param>
/// <param name="Shade">Wie weit abgedunkelt wurde, 0 bis 1.</param>
public sealed record ClippyPalette(Rgb Fill, Rgb Hover, Rgb Bright, Rgb Rail, Rgb OnFill, IReadOnlyList<Rgb> Glow,
    IReadOnlyList<Rgb> Bare, IReadOnlyList<Rgb> Covered, double Shade)
{
    public static readonly Rgb Back = new(0x14, 0x14, 0x18);
    public static readonly Rgb Dark = new(0x0C, 0x0C, 0x0F);

    private const double MinContrast = 4.5;
    private const double MinRailContrast = 2.5;
    private const double GlassShare = 0.12; // so hell macht das Glas den Grund höchstens
    private const double MutedShare = 0xC8 / 255.0;

    public static ClippyPalette From(ClippyLook look, Rgb windows)
    {
        IReadOnlyList<Rgb> gradient = look.Gradient ? [.. look.Colors.Select(Rgb.Parse)] : [];
        IReadOnlyList<Rgb> stops = look.Accent == AccentSource.Own ? [Rgb.Parse(look.AccentColor)]
            : look.Accent == AccentSource.Gradient && look.Gradient ? gradient : [windows];

        IReadOnlyList<Rgb> bare = [.. gradient.Select(c => Back.Mix(c, look.Strength / 100.0))];
        var shade = bare.Count == 0 ? 0 : Enumerable.Range(9, 40).Select(step => step * 0.02).First(s => s >= 0.96 || bare.All(c => IsReadable(c, s)));
        IReadOnlyList<Rgb> covered = [.. bare.Select(c => c.Mix(Dark, shade))];

        var (hue, saturation, lightness) = stops.MaxBy(c => c.Chroma).ToHsl();
        var light = Math.Clamp(lightness, 0.14, 0.86);
        var fill = Rgb.FromHsl(hue, saturation, light);
        var ground = covered.Append(Back).MaxBy(c => AccentColor.Contrast(c, default));
        return new(fill, Rgb.FromHsl(hue, saturation, Math.Min(0.92, light + 0.06)), AccentColor.Readable(fill, ground), Visible(fill, ground),
            AccentColor.Contrast(fill, Rgb.White) >= 3 ? Rgb.White : Back, [.. stops.Select(Glowing)], bare, covered, shade);
    }

    /// <summary>
    /// Anfang und Ende des Verlaufs in einer Fläche: durch die Mitte und genau so lang, dass beide Farben die Ecken treffen.
    /// </summary>
    public static ((double X, double Y) Start, (double X, double Y) End) Line(double width, double height, int angle)
    {
        var (y, x) = Math.SinCos(angle * Math.PI / 180);
        var half = (width * Math.Abs(x) + height * Math.Abs(y)) / 2;
        return ((width / 2 - x * half, height / 2 - y * half), (width / 2 + x * half, height / 2 + y * half));
    }

    /// <summary>Geprüft wird das Schwierigste: graue Schrift auf einer hellen Glas-Karte.</summary>
    private static bool IsReadable(Rgb color, double shade)
    {
        var glass = color.Mix(Dark, shade).Mix(Rgb.White, GlassShare);
        return AccentColor.Contrast(glass.Mix(Rgb.White, MutedShare), glass) >= MinContrast;
    }

    /// <summary>Anders als <see cref="AccentColor.Readable"/> bleibt die Farbe kräftig: Es steigt nur die Helligkeit.</summary>
    private static Rgb Visible(Rgb color, Rgb ground)
    {
        var (hue, saturation, lightness) = color.ToHsl();
        while (AccentColor.Contrast(color, ground) < MinRailContrast && lightness < 0.9)
        {
            lightness += 0.02;
            color = Rgb.FromHsl(hue, saturation, lightness);
        }

        return color;
    }

    /// <summary>Heller und kräftiger, damit auch dunkle Farben auf dunklem Grund leuchten. Grau bleibt grau.</summary>
    private static Rgb Glowing(Rgb color)
    {
        var (hue, saturation, lightness) = color.ToHsl();
        return Rgb.FromHsl(hue, saturation < 0.08 ? saturation : Math.Max(saturation, 0.55), Math.Clamp(lightness + 0.18, 0.42, 0.72));
    }
}
