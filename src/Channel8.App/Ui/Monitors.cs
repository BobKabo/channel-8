using System.Runtime.InteropServices;
using Channel8.Logic.Ui;
using static Channel8.Logic.Ui.Translation;

namespace Channel8.Ui;

/// <param name="Name">Gerätename von Windows, z. B. <c>\\.\DISPLAY1</c>.</param>
internal sealed record Monitor(string Name, PixelRect Bounds, PixelRect WorkArea, bool IsPrimary, double Hz)
{
    public string Label =>
        $"Monitor {Name.Replace(@"\\.\DISPLAY", "")} · {Bounds.Width}×{Bounds.Height} · {Hz:0} Hz{(IsPrimary ? T(" · Haupt", " · primary") : "")}";
}

internal static class Monitors
{
    private const uint Nearest = 2;

    public static nint HandleOf(nint window) => MonitorFromWindow(window, Nearest);

    public static Monitor Of(nint window) => Read(HandleOf(window));

    public static Monitor At(PixelRect rect)
    {
        var native = Native.Rect.From(rect);
        return Read(MonitorFromRect(ref native, Nearest));
    }

    public static List<Monitor> All()
    {
        var result = new List<Monitor>();
        EnumDisplayMonitors(0, 0, (monitor, _, _, _) =>
        {
            result.Add(Read(monitor));
            return true;
        }, 0);
        return result;
    }

    private static Monitor Read(nint handle)
    {
        var info = new Info { Size = Marshal.SizeOf<Info>(), Name = "" };
        GetMonitorInfo(handle, ref info);
        var mode = new DisplayMode { Size = (short)Marshal.SizeOf<DisplayMode>(), DeviceName = "", FormName = "" };
        var known = EnumDisplaySettings(info.Name, -1, ref mode) && mode.Frequency > 1; // 0 und 1 heißen „Standard“
        return new(info.Name, info.Bounds.Pixels, info.Work.Pixels, (info.Flags & 1) != 0, known ? mode.Frequency : 60);
    }

    private delegate bool MonitorCallback(nint monitor, nint dc, nint rect, nint data);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct Info
    {
        public int Size;
        public Native.Rect Bounds, Work;
        public int Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Name;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DisplayMode
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string DeviceName;
        public short SpecVersion, DriverVersion, Size, DriverExtra;
        public int Fields, X, Y, Orientation, FixedOutput;
        public short Color, Duplex, YResolution, TrueType, Collate;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string FormName;
        public short LogPixels;
        public int BitsPerPixel, Width, Height, Flags, Frequency, IcmMethod, IcmIntent, MediaType, DitherType, Reserved1, Reserved2,
            PanningWidth, PanningHeight;
    }

    [DllImport("user32.dll")] private static extern nint MonitorFromWindow(nint window, uint flags);
    [DllImport("user32.dll")] private static extern nint MonitorFromRect(ref Native.Rect rect, uint flags);
    [DllImport("user32.dll")] private static extern bool EnumDisplayMonitors(nint dc, nint clip, MonitorCallback callback, nint data);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "GetMonitorInfoW")] private static extern bool GetMonitorInfo(nint monitor, ref Info info);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "EnumDisplaySettingsW")]
    private static extern bool EnumDisplaySettings(string device, int mode, ref DisplayMode result);
}
