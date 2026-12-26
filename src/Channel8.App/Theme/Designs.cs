using System.Windows;
using System.Windows.Media;
using Channel8.Logic;
using Channel8.Logic.Ui;

namespace Channel8.Theme;

/// <summary>Tauscht das Design im laufenden Programm. In App.xaml steht es an erster Stelle, danach kommt Common.xaml.</summary>
internal static class Designs
{
    private static Design _current = Design.Eyt;

    public static void Apply(Design design)
    {
        if (design == _current)
        {
            return;
        }

        var theme = new ResourceDictionary { Source = new Uri($"/Channel8;component/Theme/{design}.xaml", UriKind.Relative) };
        if (design == Design.Clippy)
        {
            AddAccent(theme);
        }

        Application.Current.Resources.MergedDictionaries[0] = theme;
        _current = design;
    }

    /// <summary>Clippy nimmt ab Werk die Akzentfarbe von Windows.</summary>
    private static void AddAccent(ResourceDictionary theme)
    {
        var back = ((SolidColorBrush)theme["Back"]).Color;
        var windows = SystemColors.AccentColor;
        var (r, g, b) = AccentColor.Readable((windows.R, windows.G, windows.B), (back.R, back.G, back.B));
        var accent = Color.FromRgb(r, g, b);

        theme["Signal"] = theme["SignalEdge"] = Frozen(new SolidColorBrush(accent));
        // Ränder etwas heller als Flächen, sonst leuchten sie auf dem dunklen Grund nicht
        var bright = Mix(accent, Colors.White, 0.2f);
        theme["SignalHover"] = theme["ChosenEdge"] = Frozen(new SolidColorBrush(bright));
        theme["ChosenFace"] = Frozen(new SolidColorBrush(Color.FromArgb(0x2E, r, g, b)));
        theme["AccentLine"] = Frozen(new SolidColorBrush(Color.FromArgb(0x80, bright.R, bright.G, bright.B)));
        theme["StateBackdrop"] = Frozen(new RadialGradientBrush(
            [new(Mix(back, accent, 0.3f), 0), new(Mix(back, accent, 0.1f), 0.5), new(back, 1)])
        {
            GradientOrigin = new(0.22, 0), Center = new(0.22, 0), RadiusX = 0.85, RadiusY = 1,
        });
    }

    private static Color Mix(Color from, Color to, float share) => Color.FromRgb(
        (byte)(from.R + (to.R - from.R) * share), (byte)(from.G + (to.G - from.G) * share), (byte)(from.B + (to.B - from.B) * share));

    private static Brush Frozen(Brush brush)
    {
        brush.Freeze();
        return brush;
    }
}
