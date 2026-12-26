using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Channel8.Logic.Ui;

namespace Channel8.Ui;

/// <summary>Farbe mischen: Kreis, Helligkeit oder Farbcode. Jede Änderung wird sofort gemeldet.</summary>
internal sealed partial class ColorWheel : UserControl
{
    private const double Radius = 64;
    private static readonly BitmapSource Circle = Draw(256);

    private double _hue, _saturation, _value;
    private bool _refreshing;

    public ColorWheel()
    {
        InitializeComponent();
        Picture.Source = Circle;
        System.Windows.Automation.AutomationProperties.SetName(Disc, "Farbkreis");
    }

    public event Action<string>? Picked;
    public event Action? Removed;
    public event Action? Done;

    public void Open(string color, bool canRemove)
    {
        (_hue, _saturation, _value) = Rgb.Parse(color).ToHsv();
        RemoveButton.Visibility = canRemove ? Visibility.Visible : Visibility.Collapsed;
        Refresh(color);
    }

    private void Pick(double hue, double saturation, double value)
    {
        (_hue, _saturation, _value) = ((hue + 360) % 360, Math.Clamp(saturation, 0, 1), value);
        var color = Rgb.FromHsv(_hue, _saturation, _value).ToHex();
        Refresh(color);
        Picked?.Invoke(color);
    }

    /// <param name="code">null = das Feld in Ruhe lassen, dort tippt gerade jemand.</param>
    private void Refresh(string? code)
    {
        _refreshing = true;
        Brightness.Value = _value * 100;
        if (code is not null)
        {
            Code.Text = code;
        }

        _refreshing = false;
        Darkness.Opacity = 1 - _value;
        var (y, x) = Math.SinCos(_hue * Math.PI / 180);
        foreach (var ring in new[] { Marker, MarkerInside })
        {
            Canvas.SetLeft(ring, Radius + x * _saturation * Radius - ring.Width / 2);
            Canvas.SetTop(ring, Radius + y * _saturation * Radius - ring.Height / 2);
        }
    }

    private void PickAt(Point point)
    {
        var (x, y) = (point.X - Radius, point.Y - Radius);

        // Wer in den dunklen Kreis klickt, will eine Farbe sehen und nicht Schwarz
        Pick(Math.Atan2(y, x) * 180 / Math.PI, Math.Sqrt(x * x + y * y) / Radius, _value < 0.05 ? 1 : _value);
    }

    private void OnDiscDown(object sender, MouseButtonEventArgs e)
    {
        Disc.Focus();
        Disc.CaptureMouse();
        PickAt(e.GetPosition(Disc));
        e.Handled = true;
    }

    private void OnDiscMove(object sender, MouseEventArgs e)
    {
        if (Disc.IsMouseCaptured)
        {
            PickAt(e.GetPosition(Disc));
        }
    }

    private void OnDiscUp(object sender, MouseButtonEventArgs e) => Disc.ReleaseMouseCapture();

    private void OnDiscKey(object sender, KeyEventArgs e)
    {
        var (turn, saturate) = e.Key switch
        {
            Key.Left => (-5, 0.0),
            Key.Right => (5, 0.0),
            Key.Up => (0, 0.05),
            Key.Down => (0, -0.05),
            _ => (0, 0.0),
        };
        if (turn != 0 || saturate != 0)
        {
            e.Handled = true;
            Pick(_hue + turn, _saturation + saturate, _value);
        }
    }

    private void OnBrightness(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!_refreshing && IsInitialized)
        {
            Pick(_hue, _saturation, e.NewValue / 100);
        }
    }

    private void OnCode(object sender, TextChangedEventArgs e)
    {
        var code = "#" + Code.Text.Trim().TrimStart('#');
        if (!_refreshing && Rgb.IsHex(code))
        {
            (_hue, _saturation, _value) = Rgb.Parse(code).ToHsv();
            Refresh(null);
            Picked?.Invoke(code.ToUpperInvariant());
        }
    }

    private void OnRemove(object sender, RoutedEventArgs e) => Removed?.Invoke();

    private void OnDone(object sender, RoutedEventArgs e) => Done?.Invoke();

    private static BitmapSource Draw(int size)
    {
        var pixels = new byte[size * size * 4];
        var radius = size / 2.0;
        for (var i = 0; i < size * size; i++)
        {
            var (x, y) = (i % size + 0.5 - radius, i / size + 0.5 - radius);
            var distance = Math.Sqrt(x * x + y * y);
            var color = Rgb.FromHsv((Math.Atan2(y, x) * 180 / Math.PI + 360) % 360, Math.Min(1, distance / radius), 1);
            (pixels[i * 4], pixels[i * 4 + 1], pixels[i * 4 + 2]) = (color.B, color.G, color.R);
            pixels[i * 4 + 3] = (byte)(255 * Math.Clamp(radius - distance, 0, 1)); // weicher Rand
        }

        var picture = BitmapSource.Create(size, size, 96, 96, PixelFormats.Bgra32, null, pixels, size * 4);
        picture.Freeze();
        return picture;
    }
}
