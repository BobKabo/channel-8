using System.Windows;
using System.Windows.Media;
using Channel8.Logic.Ui;

namespace Channel8.Theme;

/// <summary>
/// Der Farbverlauf von Clippy. Titelzeile, Leiste und Tafel sind eigene Fenster: Jedes zeichnet nur seinen Ausschnitt aus demselben
/// Verlauf über das ganze Hauptfenster, dann passen die Kanten zusammen. Die Farben sind schon fertig gemischt und deckend.
/// </summary>
internal sealed class Backdrop(FrameworkElement target, DependencyProperty property, string fallback, bool covered)
{
    private (ClippyPalette? Palette, int Angle, Rect Area)? _shown;

    /// <param name="area">Das ganze Hauptfenster, gesehen von der linken oberen Ecke des Ziels.</param>
    public void Show(Rect area)
    {
        var palette = Designs.Palette is { Bare.Count: > 0 } p ? p : null;
        var next = palette is null ? (null, 0, default) : (palette, Designs.Angle, area);
        if (_shown == next)
        {
            return;
        }

        _shown = next;
        if (palette is null)
        {
            target.SetResourceReference(property, fallback);
            return;
        }

        var (start, end) = ClippyPalette.Line(area.Width, area.Height, Designs.Angle);
        var brush = new LinearGradientBrush(Stops(covered ? palette.Covered : palette.Bare),
            new Point(area.X + start.X, area.Y + start.Y), new Point(area.X + end.X, area.Y + end.Y)) { MappingMode = BrushMappingMode.Absolute };
        brush.Freeze();
        target.SetValue(property, brush);
    }

    public static GradientStopCollection Stops(IReadOnlyList<Rgb> colors, byte alpha = 0xFF) =>
        new(colors.Select((c, i) => new GradientStop(Color.FromArgb(alpha, c.R, c.G, c.B), (double)i / (colors.Count - 1))));
}
