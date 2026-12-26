using System.Runtime.InteropServices;
using System.Windows.Threading;
using Channel8.Logic;
using Channel8.Logic.Ui;

namespace Channel8.Ui;

/// <summary>
/// Künstlicher Kern für <c>--demo</c>: Oberfläche bedienen und fotografieren ohne Karte und ohne OBS.
/// Zeichnet Farbbalken mit einem wandernden Strich.
/// </summary>
internal sealed class DemoEngine : ICaptureEngine
{
    private static readonly VideoDevice Card = new("demo-karte", "Live Gamer ULTRA S", true);
    private static readonly AudioDevice CardAudio = new("demo-ton", "Live Gamer ULTRA S Audio");

    // Farben als 0x00BBGGRR
    private static readonly int[] Bars = [0xC0C0C0, 0x00C0C0, 0xC0C000, 0x00C000, 0xC000C0, 0x0000C0, 0xC00000];

    private readonly DemoOptions _options;
    private readonly DispatcherTimer _paint = new() { Interval = TimeSpan.FromMilliseconds(40) };
    private readonly DispatcherTimer _starting = new() { Interval = TimeSpan.FromMilliseconds(400) };
    private AppSettings _settings = new();
    private nint _window;
    private int _width, _height, _frame;

    public DemoEngine(DemoOptions options)
    {
        _options = options;
        Modes =
        [
            new(1920, 1080, 120, "NV12"), new(2560, 1440, 60, "NV12"), new(1920, 1080, 60, "P010"),
            new(3840, 2160, 60, "MJPEG"), new(1920, 1200, 60, "NV12"),
        ];
        _paint.Tick += (_, _) => Paint();
        _starting.Tick += (_, _) =>
        {
            _starting.Stop();
            Show(options.State);
        };
    }

    public event Action<EngineStatus>? StatusChanged;
    public event Action? DevicesChanged;

    public EngineStatus Status { get; private set; } = new(EngineState.Searching);
    public IReadOnlyList<VideoDevice> VideoDevices { get; } = [Card, new("demo-webcam", "Webcam mit einem ziemlich langen Namen", false)];
    public IReadOnlyList<AudioDevice> AudioInputs { get; } = [CardAudio, new("demo-mikro", "Mikrofon")];
    public IReadOnlyList<AudioDevice> AudioOutputs { get; } = [new("demo-lautsprecher", "Lautsprecher"), new("demo-kopfhoerer", "Kopfhörer")];
    public IReadOnlyList<VideoMode> Modes { get; }

    public void Attach(nint window, int width, int height)
    {
        _window = window;
        Resize(width, height);
    }

    public void Resize(int width, int height) => (_width, _height) = (width, height);

    public void MonitorChanged(double refreshRate) => Log.Write($"Demo: Monitor mit {refreshRate:0.##} Hz");

    public void Start(AppSettings settings)
    {
        _settings = settings;
        Retry();
    }

    public void Apply(AppSettings settings)
    {
        var (before, known) = (_settings, Status.State == _options.State);
        _settings = settings;
        if (before.VideoDeviceId != settings.VideoDeviceId || before.Mode != settings.Mode)
        {
            Retry();
        }
        else if (known && (before.AudioInputId != settings.AudioInputId || before.Hdr != settings.Hdr))
        {
            Show(_options.State);
        }
    }

    public void Retry()
    {
        Show(EngineState.Starting);
        _starting.Stop();
        _starting.Start();
        DevicesChanged?.Invoke();
    }

    public EngineStats GetStats() => new(59.94, 119.9, 3, 17.2, 24, -12, 0, 1);

    public string BuildReport() => $"Channel 8, Demo\nZustand: {Status}\nEinstellungen: {_settings}";

    public void Dispose()
    {
        _paint.Stop();
        _starting.Stop();
    }

    private void Show(EngineState state)
    {
        var device = VideoDevices.FirstOrDefault(d => d.Id == _settings.VideoDeviceId) ?? Card;
        var running = state == EngineState.Running;
        var mode = _settings.Mode ?? Modes[_options.Hdr ? 2 : 0];
        var hdr = running && _options.Hdr && _settings.Hdr == HdrMode.Auto;
        var audio = _settings.AudioInputId is { } id ? AudioInputs.FirstOrDefault(a => a.Id == id) : CardAudio;
        Status = new(state, state is EngineState.Searching or EngineState.NoDevice ? null : device.Name, mode,
            hdr, hdr, running && audio is not null, audio?.Name)
        {
            MaybeProtected = running && _options.MaybeProtected,
        };
        _paint.IsEnabled = running;
        StatusChanged?.Invoke(Status);
    }

    private void Paint()
    {
        var mode = Status.Mode!;
        var factor = Math.Min((double)_width / mode.Width, (double)_height / mode.Height);
        var picture = new PixelRect(0, 0, (int)(mode.Width * factor), (int)(mode.Height * factor));
        if (picture.Width < Bars.Length || picture.Height < 1)
        {
            return;
        }

        // Erst in ein Bild im Speicher, sonst flackert es
        var target = GetDC(_window);
        var memory = CreateCompatibleDC(target);
        var bitmap = CreateCompatibleBitmap(target, picture.Width, picture.Height);
        var before = SelectObject(memory, bitmap);
        if (!_options.MaybeProtected)
        {
            for (var i = 0; i < Bars.Length; i++)
            {
                var left = picture.Width * i / Bars.Length;
                Fill(memory, new(left, 0, picture.Width * (i + 1) / Bars.Length - left, picture.Height), Bars[i]);
            }

            var line = Math.Max(2, picture.Width / 200);
            _frame = (_frame + line) % picture.Width;
            Fill(memory, new(_frame, 0, line, picture.Height), 0xFFFFFF);
        }

        BitBlt(target, (_width - picture.Width) / 2, (_height - picture.Height) / 2, picture.Width, picture.Height, memory, 0, 0, 0xCC0020); // SRCCOPY
        SelectObject(memory, before);
        DeleteObject(bitmap);
        DeleteDC(memory);
        _ = ReleaseDC(_window, target);
    }

    private static void Fill(nint dc, PixelRect rect, int color)
    {
        var brush = CreateSolidBrush(color);
        var native = Native.Rect.From(rect);
        _ = FillRect(dc, ref native, brush);
        DeleteObject(brush);
    }

    [DllImport("user32.dll")] private static extern nint GetDC(nint window);
    [DllImport("user32.dll")] private static extern int ReleaseDC(nint window, nint dc);
    [DllImport("user32.dll")] private static extern int FillRect(nint dc, ref Native.Rect rect, nint brush);
    [DllImport("gdi32.dll")] private static extern nint CreateCompatibleDC(nint dc);
    [DllImport("gdi32.dll")] private static extern nint CreateCompatibleBitmap(nint dc, int width, int height);
    [DllImport("gdi32.dll")] private static extern nint SelectObject(nint dc, nint item);
    [DllImport("gdi32.dll")] private static extern nint CreateSolidBrush(int color);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(nint item);
    [DllImport("gdi32.dll")] private static extern bool DeleteDC(nint dc);
    [DllImport("gdi32.dll")] private static extern bool BitBlt(nint target, int x, int y, int width, int height, nint source, int sourceX, int sourceY, uint operation);
}
