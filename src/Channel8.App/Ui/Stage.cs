using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using Channel8.Logic;
using Channel8.Logic.Ui;

namespace Channel8.Ui;

/// <summary>
/// Die Fläche für das Bild, ein echtes Fenster außerhalb von WPF. Außen die schwarze Bühne, sie bekommt die Maus.
/// Darin das Fenster, in das der Kern zeichnet: Es darf größer oder kleiner als die Bühne sein.
/// </summary>
internal sealed class Stage : HwndHost
{
    private const string ClassName = "Channel8Stage";

    private ScaleMode _scale;
    private VideoMode? _mode;
    private PixelRect _pictureRect;
    private bool _pointerHidden;

    /// <summary>Das Fenster für den Kern.</summary>
    public nint Picture { get; private set; }

    public (int Width, int Height) PictureSize => (_pictureRect.Width, _pictureRect.Height);

    /// <summary>Am Fensterrand gehört die Maus dem Hauptfenster, dort zieht man es größer.</summary>
    public Func<int, int, bool>? IsEdge { get; set; }

    public event Action<int, int>? PictureResized;
    public event Action? PointerMoved;
    public event Action? Pressed;
    public event Action? DoublePressed;
    public event Action<int, bool>? Wheel;

    public bool PointerHidden
    {
        get => _pointerHidden;
        set
        {
            if (_pointerHidden != value)
            {
                _pointerHidden = value;

                // Wirkt nur, solange der Zeiger über diesem Programm steht, und genau dann soll es
                ApplyCursor();
            }
        }
    }

    public void SetPicture(ScaleMode scale, VideoMode? mode)
    {
        if (scale != _scale || mode != _mode)
        {
            (_scale, _mode) = (scale, mode);
            LayOut();
        }
    }

    protected override HandleRef BuildWindowCore(HandleRef parent)
    {
        Register();
        var stage = Create(parent.Handle, Native.WS_CLIPCHILDREN);

        // Abgeschaltet: So gehen Maus und Zeiger an die Bühne dahinter
        Picture = Create(stage, Native.WS_VISIBLE | Native.WS_DISABLED);
        LayOut(stage);
        return new(this, stage);
    }

    protected override void DestroyWindowCore(HandleRef window) => Native.DestroyWindow(window.Handle);

    protected override void OnRenderSizeChanged(SizeChangedInfo sizeInfo)
    {
        base.OnRenderSizeChanged(sizeInfo);
        if (!IsVisible)
        {
            // Versteckt stellt WPF die Größe nicht nach. Welche Zahlen hier stehen ist egal, HwndHost trägt die richtigen ein
            Native.PlaceChild(Handle, default);
        }
    }

    protected override nint WndProc(nint window, int message, nint w, nint l, ref bool handled)
    {
        switch (message)
        {
            case Native.WM_NCHITTEST:
                var (x, y) = Native.Split(l);
                if (IsEdge?.Invoke(x, y) == true)
                {
                    handled = true;
                    return Native.HTTRANSPARENT;
                }

                break;
            case Native.WM_SETCURSOR:
                ApplyCursor();
                handled = true;
                return 1;
            case Native.WM_SETFOCUS:
                // Tasten nimmt nur das Hauptfenster an
                Native.SetFocus(Native.GetParent(window));
                break;
            case Native.WM_SIZE:
                LayOut(window);
                break;
            case Native.WM_MOUSEMOVE:
                PointerMoved?.Invoke();
                break;
            case Native.WM_LBUTTONDOWN:
                Pressed?.Invoke();
                break;
            case Native.WM_LBUTTONDBLCLK:
                DoublePressed?.Invoke();
                break;
            case Native.WM_MOUSEWHEEL:
                Wheel?.Invoke(Native.Split(w).Y, ((int)w & 8) != 0); // MK_CONTROL
                handled = true;
                return 0;
        }

        return base.WndProc(window, message, w, l, ref handled);
    }

    private void ApplyCursor() => Native.SetCursor(_pointerHidden ? 0 : Native.LoadCursor(0, 32512)); // IDC_ARROW

    private void LayOut() => LayOut(Handle);

    private void LayOut(nint stage)
    {
        if (stage == 0 || !Native.GetClientRect(stage, out var client))
        {
            return;
        }

        var rect = PictureLayout.Place(_scale, client.Right, client.Bottom, _mode);
        if (rect == _pictureRect)
        {
            return;
        }

        var resized = (rect.Width, rect.Height) != PictureSize;
        _pictureRect = rect;
        Native.PlaceChild(Picture, rect);
        if (resized)
        {
            PictureResized?.Invoke(rect.Width, rect.Height);
        }
    }

    private static nint Create(nint parent, int style)
    {
        var window = Native.CreateWindow(0, ClassName, null, Native.WS_CHILD | Native.WS_CLIPSIBLINGS | style, 0, 0, 0, 0, parent, 0,
            Native.GetModuleHandle(null), 0);
        return window != 0 ? window : throw new InvalidOperationException($"Bildfenster nicht erstellt ({Marshal.GetLastPInvokeError()}).");
    }

    private static void Register()
    {
        var user32 = NativeLibrary.Load("user32.dll");
        var windowClass = new Native.WindowClass
        {
            Style = 8, // CS_DBLCLKS
            Proc = NativeLibrary.GetExport(user32, "DefWindowProcW"),
            Instance = Native.GetModuleHandle(null),
            Background = GetStockObject(4), // BLACK_BRUSH
            Name = ClassName,
        };
        Native.RegisterClass(ref windowClass);
    }

    [DllImport("gdi32.dll")]
    private static extern nint GetStockObject(int index);
}
