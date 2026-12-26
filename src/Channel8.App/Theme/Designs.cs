using System.Windows;
using System.Windows.Media;
using Channel8.Logic;
using Channel8.Logic.Ui;

namespace Channel8.Theme;

/// <summary>Tauscht das Design im laufenden Programm. In App.xaml steht es an erster Stelle, danach kommt Common.xaml.</summary>
internal static class Designs
{
    private static Design _current = Design.Eyt;
    private static ClippyLook? _look;

    /// <summary>Die Farben von Clippy, null beim anderen Design.</summary>
    public static ClippyPalette? Palette { get; private set; }

    /// <summary>Richtung des Verlaufs in Grad.</summary>
    public static int Angle => _look?.Angle ?? 0;

    public static Color ToColor(this Rgb color) => Color.FromRgb(color.R, color.G, color.B);

    public static void Apply(AppSettings settings)
    {
        var look = settings.Design == Design.Clippy ? settings.Clippy : null;
        if (settings.Design == _current && look == _look)
        {
            return;
        }

        var palette = look is null ? null : ClippyPalette.From(look, WindowsAccent());
        var resources = Application.Current.Resources.MergedDictionaries;
        if (settings.Design != _current)
        {
            var theme = new ResourceDictionary { Source = new Uri($"/Channel8;component/Theme/{settings.Design}.xaml", UriKind.Relative) };
            if (palette is not null)
            {
                AddColors(theme, palette);
            }

            resources[0] = theme;
        }
        else if (palette is not null)
        {
            // Nur die Farben austauschen: Mit neuen Vorlagen verlöre der Regler, an dem man gerade zieht, die Maus
            AddColors(resources[0], palette);
        }

        (_current, _look, Palette) = (settings.Design, look, palette);
    }

    private static Rgb WindowsAccent()
    {
        var color = SystemColors.AccentColor;
        return new(color.R, color.G, color.B);
    }

    private static void AddColors(ResourceDictionary theme, ClippyPalette palette)
    {
        theme["Signal"] = Solid(palette.Fill);
        theme["SignalHover"] = theme["SignalEdge"] = Solid(palette.Hover);
        theme["SignalBright"] = Solid(palette.Bright);
        theme["Rail"] = Solid(palette.Rail);
        theme["OnSignal"] = Solid(palette.OnFill);
        theme["ChosenFace"] = theme["OpenFace"] = Solid(palette.Bright, 0x33);
        theme["ChosenEdge"] = theme["OpenEdge"] = Row(palette.Glow, 0xFF);
        theme["AccentLine"] = Row(palette.Glow, 0x99);
        theme["CardShade"] = Solid(ClippyPalette.Dark, (byte)(palette.Shade * 255));

        // Ohne Verlauf nur ein Schein in der Akzentfarbe. Den Verlauf legt Backdrop darüber
        var back = ClippyPalette.Back;
        theme["StateBackdrop"] = Frozen(new RadialGradientBrush(
            [new(back.Mix(palette.Fill, 0.3).ToColor(), 0), new(back.Mix(palette.Fill, 0.1).ToColor(), 0.5), new(back.ToColor(), 1)])
        {
            GradientOrigin = new(0.22, 0), Center = new(0.22, 0), RadiusX = 0.85, RadiusY = 1,
        });
    }

    private static Brush Solid(Rgb color, byte alpha = 0xFF) => Frozen(new SolidColorBrush(Color.FromArgb(alpha, color.R, color.G, color.B)));

    /// <summary>Von links nach rechts, für Ränder.</summary>
    private static Brush Row(IReadOnlyList<Rgb> colors, byte alpha) => colors.Count == 1 ? Solid(colors[0], alpha)
        : Frozen(new LinearGradientBrush(Backdrop.Stops(colors, alpha), new Point(0, 0.5), new Point(1, 0.5)));

    private static Brush Frozen(Brush brush)
    {
        brush.Freeze();
        return brush;
    }
}
