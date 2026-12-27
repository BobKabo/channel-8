using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Channel8.Logic.Ui;
using Channel8.Theme;

namespace Channel8.Ui;

internal enum NotePlace { Top, Bottom, BottomLeft }

/// <summary>Kleine Anzeige über dem Bild: Lautstärke, Hinweise, Messwerte.</summary>
internal sealed class NoteWindow : OverlayWindow
{
    private const double Gap = 16;

    private readonly TextBlock _text = new() { Margin = new Thickness(14, 9, 14, 9), FontSize = 14, LineHeight = 20, TextWrapping = TextWrapping.Wrap, MaxWidth = 560 };
    private readonly Border _frame;
    private readonly DispatcherTimer _timer = new();
    private readonly NotePlace _place;

    public NoteWindow(MainWindow main, string id, string german, string english, NotePlace place, string font = "Font") : base(main)
    {
        _place = place;
        ClickThrough = true;
        Focusable = false;
        TrExtension.Set(this, TitleProperty, german, english);
        AutomationProperties.SetAutomationId(this, id);
        AutomationProperties.SetAutomationId(_text, id + "Text");
        _text.SetResourceReference(TextBlock.FontFamilyProperty, font);
        _frame = new Border { Child = _text };
        _frame.SetResourceReference(Border.BorderThicknessProperty, "FrameThickness");
        _frame.SetResourceReference(Border.BorderBrushProperty, "Edge");
        Content = _frame;
        _timer.Tick += (_, _) => Dismiss();
    }

    /// <summary>true, solange die Anzeige gewünscht ist, auch wenn das Hauptfenster gerade minimiert ist.</summary>
    public bool IsOpen { get; private set; }

    /// <param name="duration">null = bis <see cref="Dismiss"/>.</param>
    public void Open(string text, PixelRect area, TimeSpan? duration = null)
    {
        IsOpen = true;
        _text.Text = text;
        _timer.Stop();
        if (duration is { } time)
        {
            _timer.Interval = time;
            _timer.Start();
        }

        LayOut(area);
    }

    /// <param name="area">Platz zwischen Titelzeile und Leiste in echten Pixeln.</param>
    public void LayOut(PixelRect area)
    {
        if (!IsOpen)
        {
            return;
        }

        var scale = Native.Scale(Owner is { } owner ? new System.Windows.Interop.WindowInteropHelper(owner).Handle : EnsureHandle());
        _frame.InvalidateMeasure();
        _frame.Measure(new Size(Math.Max(1, area.Width / scale - 2 * Gap), double.PositiveInfinity));
        var width = (int)Math.Ceiling(_frame.DesiredSize.Width * scale);
        var height = (int)Math.Ceiling(_frame.DesiredSize.Height * scale);
        var gap = (int)(Gap * scale);
        ShowAt(new(
            _place == NotePlace.BottomLeft ? area.X + gap : area.X + (area.Width - width) / 2,
            _place == NotePlace.Top ? area.Y + gap : area.Bottom - height - gap,
            width, height));
    }

    public void Dismiss()
    {
        IsOpen = false;
        _timer.Stop();
        Hide();
    }
}
