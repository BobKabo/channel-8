using System.Globalization;

namespace Channel8.Logic.Ui;

/// <summary>Eine Farbe zum Rechnen, ohne WPF.</summary>
public readonly record struct Rgb(byte R, byte G, byte B)
{
    public static Rgb White => new(255, 255, 255);

    /// <summary>Abstand zwischen hellstem und dunkelstem Anteil: 0 = grau.</summary>
    public int Chroma => Math.Max(R, Math.Max(G, B)) - Math.Min(R, Math.Min(G, B));

    public static bool IsHex(string? text) => text is ['#', _, _, _, _, _, _] && text.Skip(1).All(char.IsAsciiHexDigit);

    public static Rgb Parse(string hex)
    {
        var value = int.Parse(hex.AsSpan(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture);
        return new((byte)(value >> 16), (byte)(value >> 8), (byte)value);
    }

    public string ToHex() => $"#{R:X2}{G:X2}{B:X2}";

    public Rgb Mix(Rgb to, double share)
    {
        return new(Part(R, to.R), Part(G, to.G), Part(B, to.B));

        byte Part(byte from, byte other) => (byte)Math.Round(from + (other - from) * share);
    }

    /// <summary>Farbton 0 bis 360, Sättigung und Helligkeit 0 bis 1.</summary>
    public (double Hue, double Saturation, double Lightness) ToHsl()
    {
        var (max, min) = (Math.Max(R, Math.Max(G, B)) / 255.0, Math.Min(R, Math.Min(G, B)) / 255.0);
        var light = (max + min) / 2;
        return (Hue(), max == min ? 0 : (max - min) / (1 - Math.Abs(2 * light - 1)), light);
    }

    public static Rgb FromHsl(double hue, double saturation, double lightness)
    {
        var value = lightness + saturation * Math.Min(lightness, 1 - lightness);
        return FromHsv(hue, value == 0 ? 0 : 2 * (1 - lightness / value), value);
    }

    /// <summary>Wie im Farbkreis: Value 1 = volle Farbe, 0 = schwarz.</summary>
    public (double Hue, double Saturation, double Value) ToHsv()
    {
        var max = Math.Max(R, Math.Max(G, B));
        return (Hue(), max == 0 ? 0 : (double)Chroma / max, max / 255.0);
    }

    public static Rgb FromHsv(double hue, double saturation, double value)
    {
        return new(Part(5), Part(3), Part(1));

        byte Part(int n)
        {
            var k = (n + hue / 60) % 6;
            return (byte)Math.Round(255 * Math.Clamp(value - value * saturation * Math.Clamp(Math.Min(k, 4 - k), 0, 1), 0, 1));
        }
    }

    private double Hue()
    {
        double range = Chroma;
        if (range == 0)
        {
            return 0;
        }

        var max = Math.Max(R, Math.Max(G, B));
        var part = max == R ? ((G - B) / range + 6) % 6 : max == G ? (B - R) / range + 2 : (R - G) / range + 4;
        return part * 60;
    }
}
