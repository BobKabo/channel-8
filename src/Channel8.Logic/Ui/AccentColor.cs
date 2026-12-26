namespace Channel8.Logic.Ui;

public static class AccentColor
{
    private const double MinContrast = 4.5;

    /// <summary>Hellt die Farbe nur so weit auf, dass sie als Schrift auf dem Grund lesbar ist (WCAG AA).</summary>
    public static Rgb Readable(Rgb color, Rgb back)
    {
        for (var share = 0.0; share < 1; share += 0.05)
        {
            var lighter = color.Mix(Rgb.White, share);
            if (Contrast(lighter, back) >= MinContrast)
            {
                return lighter;
            }
        }

        return Rgb.White;
    }

    public static double Contrast(Rgb one, Rgb other)
    {
        var (a, b) = (Luminance(one), Luminance(other));
        return (Math.Max(a, b) + 0.05) / (Math.Min(a, b) + 0.05);
    }

    private static double Luminance(Rgb color)
    {
        return 0.2126 * Linear(color.R) + 0.7152 * Linear(color.G) + 0.0722 * Linear(color.B);

        static double Linear(byte part)
        {
            var value = part / 255.0;
            return value <= 0.04045 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
        }
    }
}
