using System.Runtime.InteropServices;
using Channel8.Logic.Ui;

namespace Channel8.Ui;

/// <summary>Was WPF nicht kann: Fensterrahmen, echte Pixel, Monitore, Zeichnen ohne WPF.</summary>
internal static class Native
{
    public const int WM_SIZE = 0x05, WM_SETFOCUS = 0x07, WM_SETCURSOR = 0x20, WM_WINDOWPOSCHANGED = 0x47, WM_DISPLAYCHANGE = 0x7E,
        WM_NCCALCSIZE = 0x83, WM_NCHITTEST = 0x84, WM_NCLBUTTONDOWN = 0xA1, WM_MOUSEMOVE = 0x200, WM_LBUTTONDOWN = 0x201,
        WM_LBUTTONDBLCLK = 0x203, WM_MOUSEWHEEL = 0x20A;
    public const int HTTRANSPARENT = -1, HTNOWHERE = 0, HTCAPTION = 2, HTLEFT = 10, HTRIGHT = 11, HTTOP = 12, HTBOTTOM = 15;
    public const int GWL_STYLE = -16, GWL_EXSTYLE = -20;
    public const int WS_CHILD = 0x40000000, WS_VISIBLE = 0x10000000, WS_DISABLED = 0x08000000, WS_CLIPSIBLINGS = 0x04000000,
        WS_CLIPCHILDREN = 0x02000000, WS_MAXIMIZE = 0x01000000, WS_CAPTION = 0x00C00000, WS_THICKFRAME = 0x00040000;
    public const int WS_EX_TOOLWINDOW = 0x80, WS_EX_NOACTIVATE = 0x08000000;
    public const int SW_RESTORE = 9;
    public const uint ES_SYSTEM = 1, ES_DISPLAY = 2, ES_CONTINUOUS = 0x80000000;

    private const uint SWP_NOSIZE = 1, SWP_NOMOVE = 2, SWP_NOZORDER = 4, SWP_NOACTIVATE = 0x10, SWP_FRAMECHANGED = 0x20;

    [StructLayout(LayoutKind.Sequential)]
    public struct Rect
    {
        public int Left, Top, Right, Bottom;

        public readonly PixelRect Pixels => new(Left, Top, Right - Left, Bottom - Top);
        public static Rect From(PixelRect r) => new() { Left = r.X, Top = r.Y, Right = r.Right, Bottom = r.Bottom };
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct Point
    {
        public int X, Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct Placement
    {
        public int Length, Flags, Show;
        public Point Min, Max;
        public Rect Normal;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct WindowClass
    {
        public uint Style;
        public nint Proc;
        public int ClassExtra, WindowExtra;
        public nint Instance, Icon, Cursor, Background;
        public string? Menu;
        public string Name;
    }

    public static (int X, int Y) Split(nint value) => ((short)(value & 0xFFFF), (short)((value >> 16) & 0xFFFF));

    public static PixelRect WindowRect(nint window)
    {
        GetWindowRect(window, out var rect);
        return rect.Pixels;
    }

    /// <summary>Innenfläche in Bildschirm-Koordinaten.</summary>
    public static PixelRect ClientRect(nint window)
    {
        GetClientRect(window, out var rect);
        var origin = default(Point);
        ClientToScreen(window, ref origin);
        return rect.Pixels with { X = origin.X, Y = origin.Y };
    }

    /// <summary>Setzt ein Fenster auf echte Pixel, ohne es zu aktivieren.</summary>
    public static void Place(nint window, PixelRect rect)
    {
        SetWindowPos(window, 0, rect.X, rect.Y, rect.Width, rect.Height, SWP_NOZORDER | SWP_NOACTIVATE);

        // Beim Wechsel auf einen Monitor mit anderer Skalierung ändert WPF die Größe währenddessen selbst
        if (WindowRect(window) != rect)
        {
            SetWindowPos(window, 0, rect.X, rect.Y, rect.Width, rect.Height, SWP_NOZORDER | SWP_NOACTIVATE);
        }
    }

    public static void PlaceChild(nint window, PixelRect rect) =>
        SetWindowPos(window, 0, rect.X, rect.Y, rect.Width, rect.Height, SWP_NOZORDER | SWP_NOACTIVATE);

    public static void RefreshFrame(nint window) =>
        SetWindowPos(window, 0, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE | SWP_FRAMECHANGED);

    public static double Scale(nint window) => Math.Max(96, GetDpiForWindow(window)) / 96.0;

    public static void SetCorners(nint window, bool round)
    {
        var preference = round ? 3 : 1; // DWMWCP_ROUNDSMALL, DWMWCP_DONOTROUND. Windows 10 kennt es nicht, das ist egal
        _ = DwmSetWindowAttribute(window, 33, ref preference, sizeof(int));
    }

    /// <summary>Ein Pixel Rahmen für den Schatten von Windows, im Vollbild keiner.</summary>
    public static void SetShadow(nint window, bool on)
    {
        var margins = new Rect { Bottom = on ? 1 : 0 };
        _ = DwmExtendFrameIntoClientArea(window, ref margins);
    }

    /// <summary>Sagt der Taskleiste, dass sie hinter dieses Fenster gehört.</summary>
    public static void MarkFullscreen(nint window, bool on)
    {
        if (Activator.CreateInstance(Type.GetTypeFromCLSID(new("56FDF344-FD6D-11d0-958A-006097C9A090"))!) is ITaskbarList2 taskbar)
        {
            taskbar.HrInit();
            taskbar.MarkFullscreenWindow(window, on);
            Marshal.ReleaseComObject(taskbar);
        }
    }

    [ComImport, Guid("602D4995-B13A-429b-A66E-1935E44F4317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ITaskbarList2
    {
        [PreserveSig] int HrInit();
        [PreserveSig] int AddTab(nint window);
        [PreserveSig] int DeleteTab(nint window);
        [PreserveSig] int ActivateTab(nint window);
        [PreserveSig] int SetActiveAlt(nint window);
        [PreserveSig] int MarkFullscreenWindow(nint window, [MarshalAs(UnmanagedType.Bool)] bool on);
    }

    [DllImport("user32.dll")] public static extern bool GetWindowRect(nint window, out Rect rect);
    [DllImport("user32.dll")] public static extern bool GetClientRect(nint window, out Rect rect);
    [DllImport("user32.dll")] public static extern bool ClientToScreen(nint window, ref Point point);
    [DllImport("user32.dll")] public static extern bool GetCursorPos(out Point point);
    [DllImport("user32.dll")] public static extern nint SetCursor(nint cursor);
    [DllImport("user32.dll", EntryPoint = "LoadCursorW")] public static extern nint LoadCursor(nint instance, nint name);
    [DllImport("user32.dll")] public static extern nint SetFocus(nint window);
    [DllImport("user32.dll")] public static extern nint GetParent(nint window);
    [DllImport("user32.dll")] public static extern bool ReleaseCapture();
    [DllImport("user32.dll", EntryPoint = "SendMessageW")] public static extern nint SendMessage(nint window, int message, nint w, nint l);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")] public static extern int GetWindowLong(nint window, int index);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongW")] public static extern int SetWindowLong(nint window, int index, int value);
    [DllImport("user32.dll")] public static extern bool GetWindowPlacement(nint window, ref Placement placement);
    [DllImport("user32.dll")] public static extern bool SetWindowPlacement(nint window, ref Placement placement);
    [DllImport("user32.dll")] public static extern bool ShowWindow(nint window, int show);
    [DllImport("user32.dll")] public static extern bool IsIconic(nint window);
    [DllImport("user32.dll")] public static extern bool IsZoomed(nint window);
    [DllImport("user32.dll")] public static extern bool AllowSetForegroundWindow(int process);
    [DllImport("user32.dll")] private static extern int GetDpiForWindow(nint window);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);
    [DllImport("kernel32.dll")] public static extern uint SetThreadExecutionState(uint state);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "GetModuleHandleW")] public static extern nint GetModuleHandle(string? name);
    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(nint window, int attribute, ref int value, int size);
    [DllImport("dwmapi.dll")] private static extern int DwmExtendFrameIntoClientArea(nint window, ref Rect margins);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "RegisterClassW", SetLastError = true)]
    public static extern ushort RegisterClass(ref WindowClass windowClass);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "CreateWindowExW", SetLastError = true)]
    public static extern nint CreateWindow(int exStyle, string className, string? name, int style, int x, int y, int width, int height,
        nint parent, nint menu, nint instance, nint param);

    [DllImport("user32.dll")] public static extern bool DestroyWindow(nint window);
}
