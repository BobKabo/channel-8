using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Channel8.Ui;

namespace Channel8.Theme;

/// <summary>Balken aus einzelnen Strichen. Zeichnet nur neu, wenn sich ein Wert ändert.</summary>
internal sealed class SegmentBar : FrameworkElement
{
    private const double Dash = 5;
    private const double Gap = 3;

    public static readonly DependencyProperty ValueProperty = Register(nameof(Value), 0.0);
    public static readonly DependencyProperty MaximumProperty = Register(nameof(Maximum), 1.0);
    public static readonly DependencyProperty FillProperty = Register<Brush?>(nameof(Fill), null);
    public static readonly DependencyProperty TrackProperty = Register<Brush?>(nameof(Track), null);

    public double Value { get => (double)GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
    public double Maximum { get => (double)GetValue(MaximumProperty); set => SetValue(MaximumProperty, value); }
    public Brush? Fill { get => (Brush?)GetValue(FillProperty); set => SetValue(FillProperty, value); }
    public Brush? Track { get => (Brush?)GetValue(TrackProperty); set => SetValue(TrackProperty, value); }

    protected override void OnRender(DrawingContext dc)
    {
        // Auf ganze Bildschirmpunkte runden, sonst werden die Striche bei 125 % und 150 % verschieden breit
        var scale = VisualTreeHelper.GetDpi(this).DpiScaleX;
        var dash = Math.Round(Dash * scale) / scale;
        var step = dash + Math.Round(Gap * scale) / scale;
        var count = (int)((ActualWidth + step - dash) / step);
        var filled = (int)Math.Round(Value / Maximum * count);
        for (var i = 0; i < count; i++)
        {
            dc.DrawRectangle(i < filled ? Fill : Track, null, new Rect(i * step, 0, dash, ActualHeight));
        }
    }

    private static DependencyProperty Register<T>(string name, T start) =>
        DependencyProperty.Register(name, typeof(T), typeof(SegmentBar), new FrameworkPropertyMetadata(start, FrameworkPropertyMetadataOptions.AffectsRender));
}

/// <summary>Regler mit Strich-Balken. Ein Klick in den Balken springt dorthin und lässt sich gleich weiterziehen.</summary>
internal sealed class SegmentSlider : Slider
{
    private Track? _track;

    public override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        _track = GetTemplateChild("PART_Track") as Track;
    }

    protected override void OnPreviewMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnPreviewMouseLeftButtonDown(e);
        if (_track is { Thumb.IsMouseOver: false } && CaptureMouse())
        {
            Follow(e);
            Focus();
            e.Handled = true;
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (IsMouseCaptured)
        {
            Follow(e);
        }
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        if (IsMouseCaptured)
        {
            ReleaseMouseCapture();
        }
    }

    private void Follow(MouseEventArgs e)
    {
        var value = _track!.ValueFromPoint(e.GetPosition(_track));
        if (double.IsFinite(value))
        {
            Value = Math.Clamp(Math.Round(value / TickFrequency) * TickFrequency, Minimum, Maximum);
        }
    }
}

/// <summary>Tastatur-Fokus: vier Ecken wie im Sucher einer Kamera oder ein runder Rahmen. Nach einem Mausklick bleibt er weg.</summary>
internal sealed class FocusFrame : FrameworkElement
{
    private const double Thickness = 3;
    private const double Arm = 10;

    public static readonly DependencyProperty StrokeProperty = DependencyProperty.Register(
        nameof(Stroke), typeof(Brush), typeof(FocusFrame), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty RadiusProperty = DependencyProperty.Register(
        nameof(Radius), typeof(double), typeof(FocusFrame), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    public Brush? Stroke { get => (Brush?)GetValue(StrokeProperty); set => SetValue(StrokeProperty, value); }

    /// <summary>0 = Eck-Klammern.</summary>
    public double Radius { get => (double)GetValue(RadiusProperty); set => SetValue(RadiusProperty, value); }

    protected override void OnRender(DrawingContext dc)
    {
        if (!LastInput.IsKeyboard)
        {
            return;
        }

        if (Radius > 0)
        {
            dc.DrawRoundedRectangle(null, new Pen(Stroke, 2), new Rect(1, 1, Math.Max(0, ActualWidth - 2), Math.Max(0, ActualHeight - 2)), Radius, Radius);
            return;
        }

        var pen = new Pen(Stroke, Thickness);
        pen.Freeze();
        var (right, bottom) = (ActualWidth - Thickness / 2, ActualHeight - Thickness / 2);
        const double near = Thickness / 2;
        Corner(near, near, 1, 1);
        Corner(right, near, -1, 1);
        Corner(near, bottom, 1, -1);
        Corner(right, bottom, -1, -1);

        void Corner(double x, double y, int inX, int inY)
        {
            var angle = new StreamGeometry();
            using (var path = angle.Open())
            {
                path.BeginFigure(new Point(x + inX * Arm, y), isFilled: false, isClosed: false);
                path.PolyLineTo([new Point(x, y), new Point(x, y + inY * Arm)], isStroked: true, isSmoothJoin: false);
            }

            angle.Freeze();
            dc.DrawGeometry(null, pen, angle);
        }
    }
}

/// <summary>Überschrift, die je nach Design groß geschrieben wird.</summary>
internal sealed class Headline : TextBlock
{
    public static readonly DependencyProperty CaptionProperty = DependencyProperty.Register(
        nameof(Caption), typeof(string), typeof(Headline), new PropertyMetadata("", OnChanged));
    public static readonly DependencyProperty UppercaseProperty = DependencyProperty.Register(
        nameof(Uppercase), typeof(bool), typeof(Headline), new PropertyMetadata(false, OnChanged));

    public string Caption { get => (string)GetValue(CaptionProperty); set => SetValue(CaptionProperty, value); }
    public bool Uppercase { get => (bool)GetValue(UppercaseProperty); set => SetValue(UppercaseProperty, value); }

    private static void OnChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e)
    {
        var headline = (Headline)sender;
        headline.Text = headline.Uppercase ? headline.Caption.ToUpper() : headline.Caption;
    }
}

/// <summary>Das Zeichen-Raster von eyt.to als stehendes Bild: wird einmal gezeichnet und kostet danach nichts.</summary>
internal sealed class GlyphRaster : FrameworkElement
{
    private const double Cell = 24;

    // Von leise nach laut, jeweils in einem Kästchen von -4 bis 4
    private static readonly Geometry[] Glyphs =
    [
        Geometry.Parse("M0,-1 V1"),
        Geometry.Parse("M0,-4 V-2 M0,2 V4"),
        Geometry.Parse("M-3,3 L3,-3"),
        Geometry.Parse("M-4,0 H4 M0,-4 V4"),
        Geometry.Parse("M-4,-2 L0,3 L4,-2"),
        Geometry.Parse("M-4,-4 H4 V4 H-4 Z"),
    ];

    public static readonly DependencyProperty StrokeProperty = DependencyProperty.Register(
        nameof(Stroke), typeof(Brush), typeof(GlyphRaster), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public Brush? Stroke { get => (Brush?)GetValue(StrokeProperty); set => SetValue(StrokeProperty, value); }

    protected override void OnRender(DrawingContext dc)
    {
        var pen = new Pen(Stroke, 1.5);
        pen.Freeze();
        for (var row = 0; row * Cell < ActualHeight; row++)
        {
            // Von rechts gezählt, damit das Muster beim Verbreitern in der Ecke bleibt
            for (var column = 0; column * Cell < ActualWidth; column++)
            {
                var wave = Math.Sin(column * 0.55 + 0.6) * Math.Cos(row * 0.7 - 0.4) + Math.Sin((column + row) * 0.35) * 0.5;
                var level = (int)Math.Floor(wave * 5);
                if (level < 0)
                {
                    continue;
                }

                dc.PushTransform(new TranslateTransform(ActualWidth - (column + 0.5) * Cell, (row + 0.5) * Cell));
                dc.DrawGeometry(null, pen, Glyphs[Math.Min(level, Glyphs.Length - 1)]);
                dc.Pop();
            }
        }
    }
}
