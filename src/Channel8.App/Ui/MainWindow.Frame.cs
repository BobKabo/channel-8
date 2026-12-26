using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using Channel8.Logic.Ui;

namespace Channel8.Ui;

/// <summary>
/// Rahmen, Vollbild und Monitore, alles in echten Pixeln. Das Fenster behält für Windows seinen Rahmen
/// (Einrasten, Schatten, Animationen), das Bild füllt ihn aber ganz aus.
/// </summary>
internal sealed partial class MainWindow
{
    private const double EdgeWidth = 6;

    // Nach einer Monitor-Änderung kommen mehrere Meldungen, und die Hz stimmen erst kurz danach
    private readonly DispatcherTimer _displayChanged = new() { Interval = TimeSpan.FromMilliseconds(500) };
    private nint _handle;
    private nint _monitor;
    private PixelRect _normalRect;
    private Native.Placement _placement;
    private int _style;
    private bool _covering;

    public bool IsFullscreen { get; private set; }

    /// <summary>Welche Kante des Fensters hier liegt (HT…), sonst <see cref="Native.HTNOWHERE"/>.</summary>
    public int EdgeAt(int x, int y)
    {
        if (IsFullscreen || Native.IsZoomed(_handle))
        {
            return Native.HTNOWHERE;
        }

        var (rect, border) = (Native.WindowRect(_handle), (int)(EdgeWidth * Native.Scale(_handle)));
        var column = x < rect.X + border ? 1 : x >= rect.Right - border ? 2 : 0;
        var row = y < rect.Y + border ? 3 : y >= rect.Bottom - border ? 6 : 0;
        return column + row == 0 ? Native.HTNOWHERE : Native.HTLEFT - 1 + column + row;
    }

    public void BeginMove()
    {
        if (!IsFullscreen)
        {
            Native.GetCursorPos(out var point);
            Native.ReleaseCapture();
            Native.SendMessage(_handle, Native.WM_NCLBUTTONDOWN, Native.HTCAPTION, (point.Y << 16) | (point.X & 0xFFFF));
        }
    }

    public void ToggleMaximized()
    {
        if (IsFullscreen)
        {
            ToggleFullscreen();
        }
        else
        {
            WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
        }
    }

    public void ToggleFullscreen()
    {
        if (IsFullscreen)
        {
            LeaveFullscreen();
        }
        else
        {
            EnterFullscreen();
        }

        Refresh();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        _handle = new WindowInteropHelper(this).Handle;
        HwndSource.FromHwnd(_handle)!.AddHook(OnMessage);

        // Eckig, weil Titelzeile und Leiste als eigene Fenster sonst über die runden Ecken ragen
        Native.SetCorners(_handle, round: false);
        Native.SetShadow(_handle, true);
        Native.RefreshFrame(_handle);

        var settings = _session.Settings;
        if (double.IsFinite(settings.WindowLeft) && double.IsFinite(settings.WindowTop))
        {
            // Der Monitor von damals kann fehlen oder kleiner geworden sein
            var saved = new PixelRect((int)settings.WindowLeft, (int)settings.WindowTop, (int)settings.WindowWidth, (int)settings.WindowHeight);
            Native.Place(_handle, saved.Into(Monitors.At(saved).WorkArea));
        }

        if (settings.WindowMaximized)
        {
            WindowState = WindowState.Maximized;
        }
    }

    private void RememberPlace()
    {
        var placement = new Native.Placement { Length = Marshal.SizeOf<Native.Placement>() };
        Native.GetWindowPlacement(_handle, ref placement);

        // Im Vollbild zählt, wie das Fenster davor war. Minimiert merkt sich Windows, ob es maximiert zurückkommt (WPF_RESTORETOMAXIMIZED)
        var maximized = IsFullscreen ? (_style & Native.WS_MAXIMIZE) != 0
            : Native.IsZoomed(_handle) || (Native.IsIconic(_handle) && (placement.Flags & 2) != 0);
        if (_normalRect.Width > 0)
        {
            _session.Change(_session.Settings with
            {
                WindowLeft = _normalRect.X, WindowTop = _normalRect.Y, WindowWidth = _normalRect.Width, WindowHeight = _normalRect.Height,
                WindowMaximized = maximized,
            }, apply: false);
        }
    }

    private void EnterFullscreen()
    {
        var target = Monitors.All().Find(m => m.Name == _session.Settings.FullscreenMonitor) ?? Monitors.Of(_handle);
        _placement = new() { Length = Marshal.SizeOf<Native.Placement>() };
        Native.GetWindowPlacement(_handle, ref _placement);
        _style = Native.GetWindowLong(_handle, Native.GWL_STYLE);

        IsFullscreen = true;
        Native.SetWindowLong(_handle, Native.GWL_STYLE, _style & ~(Native.WS_CAPTION | Native.WS_THICKFRAME | Native.WS_MAXIMIZE));
        Native.SetShadow(_handle, false);
        Native.MarkFullscreen(_handle, true);
        Cover(target);
    }

    private void LeaveFullscreen()
    {
        IsFullscreen = false;
        Native.MarkFullscreen(_handle, false);

        // Ohne WS_MAXIMIZE: Das setzt Windows gleich selbst wieder, wenn das Fenster vorher maximiert war
        Native.SetWindowLong(_handle, Native.GWL_STYLE, _style & ~Native.WS_MAXIMIZE);
        Native.SetShadow(_handle, true);
        Native.SetWindowPlacement(_handle, ref _placement);
        Native.RefreshFrame(_handle);
    }

    private void Cover(Monitor monitor)
    {
        _covering = true;
        Native.Place(_handle, monitor.Bounds);
        Native.RefreshFrame(_handle);
        _covering = false;
        LayOutOverlays();
        ReportMonitor(always: false);
    }

    private void OnPlaced()
    {
        if (_covering || Native.IsIconic(_handle))
        {
            return;
        }

        if (IsFullscreen)
        {
            // Win+Umschalt+Pfeil hat das Fenster auf einen anderen Monitor geschoben: dort wieder ganz ausfüllen
            if (Monitors.HandleOf(_handle) != _monitor)
            {
                Dispatcher.BeginInvoke(CoverAgain);
            }
        }
        else if (!Native.IsZoomed(_handle))
        {
            _normalRect = Native.WindowRect(_handle);
        }

        LayOutOverlays();
        ReportMonitor(always: false);
    }

    private void CoverAgain()
    {
        if (IsFullscreen && !IsClosing && !Native.IsIconic(_handle))
        {
            Cover(Monitors.Of(_handle));
        }
    }

    private void OnDisplayChanged()
    {
        _displayChanged.Stop();
        CoverAgain();
        ReportMonitor(always: true);
        Refresh();
    }

    private void ReportMonitor(bool always)
    {
        var monitor = Monitors.HandleOf(_handle);
        if (_overlays is not null && (always || monitor != _monitor))
        {
            _monitor = monitor;
            _session.Engine.MonitorChanged(Monitors.Of(_handle).Hz);
        }
    }

    private nint OnMessage(nint window, int message, nint w, nint l, ref bool handled)
    {
        switch (message)
        {
            case Native.WM_NCCALCSIZE when w != 0:
                // Kein Rahmen: Das ganze Fenster ist Innenfläche. Maximiert ragt es sonst über den Monitor hinaus
                if (Native.IsZoomed(window) && !IsFullscreen)
                {
                    var rect = Marshal.PtrToStructure<Native.Rect>(l);
                    Marshal.StructureToPtr(Native.Rect.From(Monitors.At(rect.Pixels).WorkArea), l, false);
                }

                handled = true;
                return 0;
            case Native.WM_NCHITTEST:
                var (x, y) = Native.Split(l);
                if (EdgeAt(x, y) is var edge and not Native.HTNOWHERE)
                {
                    handled = true;
                    return edge;
                }

                break;
            case Native.WM_WINDOWPOSCHANGED:
                OnPlaced();
                break;
            case Native.WM_DISPLAYCHANGE:
                _displayChanged.Stop();
                _displayChanged.Start();
                break;
        }

        return 0;
    }
}
