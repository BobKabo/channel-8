using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using Channel8.Logic.Ui;
using Channel8.Theme;

namespace Channel8.Ui;

/// <summary>
/// Deckendes Fenster über dem Bild, gehört dem Hauptfenster und wird nie aktiv. Tasten landen über WPF trotzdem
/// bei dem Element, das den Tastaturfokus hat, solange das Hauptfenster aktiv ist.
/// </summary>
internal class OverlayWindow : Window
{
    private readonly MainWindow _main;
    private readonly Backdrop _backdrop;
    private nint _handle;

    protected OverlayWindow(MainWindow main)
    {
        _main = main;
        Owner = main;
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        ShowActivated = false;
        UseLayoutRounding = true;
        SetResourceReference(BackgroundProperty, "Panel");
        _backdrop = new(this, BackgroundProperty, "Panel", covered: true);
        SetResourceReference(ForegroundProperty, "Text");
        SetResourceReference(FontFamilyProperty, "Font");
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
    }

    /// <summary>true = die Maus geht durch, für reine Anzeigen.</summary>
    protected bool ClickThrough { get; init; }

    /// <summary>Zeigt das Fenster an dieser Stelle (echte Pixel) oder rückt es dorthin.</summary>
    public void ShowAt(PixelRect rect)
    {
        Native.Place(EnsureHandle(), rect);
        if (!IsVisible)
        {
            Show();
        }
    }

    /// <summary>Wie <see cref="ShowAt(PixelRect)"/>, dazu der passende Ausschnitt aus dem Farbverlauf des Hauptfensters.</summary>
    public void ShowAt(PixelRect rect, PixelRect main, double scale)
    {
        _backdrop.Show(new((main.X - rect.X) / scale, (main.Y - rect.Y) / scale, main.Width / scale, main.Height / scale));
        ShowAt(rect);
    }

    protected nint EnsureHandle() => _handle != 0 ? _handle : _handle = new WindowInteropHelper(this).EnsureHandle();

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        var handle = new WindowInteropHelper(this).Handle;
        Native.SetWindowLong(handle, Native.GWL_EXSTYLE,
            Native.GetWindowLong(handle, Native.GWL_EXSTYLE) | Native.WS_EX_NOACTIVATE | Native.WS_EX_TOOLWINDOW);
        HwndSource.FromHwnd(handle)!.AddHook(OnMessage);
    }

    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        // Einzeln schließen geht nicht, danach ließe sich das Fenster nie wieder zeigen
        if (!_main.IsClosing)
        {
            e.Cancel = true;
            _main.Close();
        }

        base.OnClosing(e);
    }

    protected override void OnPreviewMouseDown(MouseButtonEventArgs e)
    {
        // Sonst kämen nach einem Klick auf die Leiste keine Tasten an, und Menüs gingen nicht wieder zu
        if (!_main.IsActive)
        {
            _main.Activate();
        }

        base.OnPreviewMouseDown(e);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        _main.HandleKey(e);
    }

    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        base.OnMouseWheel(e);
        _main.HandleWheel(e.Delta, Keyboard.Modifiers.HasFlag(ModifierKeys.Control));
        e.Handled = true;
    }

    private nint OnMessage(nint window, int message, nint w, nint l, ref bool handled)
    {
        if (message == Native.WM_NCHITTEST)
        {
            var (x, y) = Native.Split(l);
            if (ClickThrough || _main.EdgeAt(x, y) != Native.HTNOWHERE)
            {
                handled = true;
                return Native.HTTRANSPARENT;
            }
        }

        return 0;
    }
}
