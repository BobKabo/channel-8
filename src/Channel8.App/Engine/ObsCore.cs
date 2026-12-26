using System.Diagnostics;
using System.Runtime.InteropServices;
using Channel8.Logic;
using ObsKit.NET;
using ObsKit.NET.Audio;
using ObsKit.NET.Core;
using ObsKit.NET.Platform;
using ObsKit.NET.Sources;
using ObsKit.NET.Video;
using ObsSettings = ObsKit.NET.Core.Settings;

namespace Channel8.Engine;

/// <summary>
/// Der OBS-Kern: liest die Karte und zeichnet ihr Bild ohne Umweg über eine Szene ins Fenster.
/// Alles vom selben Thread aufrufen (MTA), außer <see cref="Frames"/>.
/// </summary>
internal sealed class ObsCore : IDisposable
{
    private const string SourceType = "dshow_input";
    private const float StandardWhite = 300;

    /// <summary>Zahlen aus <c>VideoFormat</c> in dshowcapture.hpp.</summary>
    private static readonly Dictionary<long, string> PixelNames = new()
    {
        [100] = "ARGB", [101] = "XRGB", [200] = "I420", [201] = "NV12", [202] = "YV12", [203] = "Y800", [204] = "P010",
        [300] = "YVYU", [301] = "YUY2", [302] = "UYVY", [303] = "HDYC", [400] = "MJPEG", [401] = "H264", [402] = "HEVC",
    };

    private readonly ObsContext _context;
    private PreviewDisplay? _display;
    private nint _window;
    private Source? _source;
    private TickSubscription? _tick;
    private (uint Width, uint Height, uint Num, uint Den, float White) _video = (1920, 1080, 60, 1, StandardWhite);

    /// <summary>Startet OBS. <paramref name="log"/> bekommt jede Zeile seines Protokolls, von irgendeinem Thread.</summary>
    public ObsCore(Action<string> log)
    {
        var folder = AppContext.BaseDirectory;
        if (!File.Exists(Path.Combine(folder, "obs.dll")))
        {
            throw new FileNotFoundException("Der OBS-Kern fehlt. Bitte Channel 8 neu installieren.");
        }

        _context = Obs.Initialize(config => config
            .WithDataPath(Path.Combine(folder, "data", "libobs"))
            .WithModulePath(Path.Combine(folder, "core", "%module%"), Path.Combine(folder, "core", "%module%", "data"))
            .WithModuleConfigPath(Path.Combine(Log.DataFolder, "module"))
            .WithVideo(ApplyVideo)
            .WithAudio(a => a.WithSampleRate(AudioRate))
            .WithLogging((_, message) => log(message))
            .WithCrashHandler(message => Log.Write($"[OBS ABSTURZ] {message}")));
        Obs.AutoDispose = false;

        // Einziger Weg nach außen, um zu merken, ob von der Karte noch Bilder kommen
        Native.source_profiler_enable(true);
        Log.Write($"OBS-Kern {Obs.Version}");
    }

    public const int AudioRate = 48000;

    public static string Version => Obs.Version;

    /// <summary>Wann Bilder der offenen Karte ankamen, gemessen im Bildtakt.</summary>
    public FrameStats Frames { get; } = new();

    /// <summary>Fortlaufende Uhr in Sekunden, dieselbe wie in <see cref="Frames"/>.</summary>
    public static double Now => Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;

    public bool IsDisplayHdr { get; private set; }

    /// <summary>Die offene Karte, solange <see cref="Open"/> gilt.</summary>
    public Source? Source => _source;

    public static PerformanceStats Performance => Obs.GetPerformanceStats();

    public void Attach(nint window, int width, int height)
    {
        _display?.Dispose();
        _display = null;
        _window = window;
        if (window != 0)
        {
            _display = new PreviewDisplay(window, (uint)Math.Max(width, 1), (uint)Math.Max(height, 1)) { Source = _source };
            Resize(width, height);
        }
    }

    public void Resize(int width, int height)
    {
        if (_display is null)
        {
            return;
        }

        // Minimiert: nichts zeichnen, die Karte läuft weiter
        _display.IsEnabled = width > 0 && height > 0;
        if (_display.IsEnabled)
        {
            _display.Resize((uint)width, (uint)height);
        }
    }

    /// <summary>Stellt OBS auf Monitor und Bildgröße ein. Dafür hält OBS seinen Zeichen-Thread kurz an, deshalb nur bei Änderungen.</summary>
    public void SetVideo(VideoMode? mode, double refreshRate)
    {
        var monitor = MonitorCapture.AvailableMonitors.FirstOrDefault(m => m.Handle == Native.MonitorOf(_window));
        IsDisplayHdr = monitor?.IsHdrEnabled ?? false;
        _display?.UpdateColorSpace();

        // Windows nennt der Oberfläche nur ganze Hz. 59 statt 59,94 wäre ein verlorenes Bild pro Sekunde
        var (num, den) = FormatChoice.RenderRate(monitor?.RefreshRateExact is > 1 and var exact && Math.Abs(exact - refreshRate) < 1.5 ? exact : refreshRate);

        // Normales Bild auf einem HDR-Monitor so hell wie alle anderen Fenster, sonst der Standard von OBS
        var wanted = _video with { Num = num, Den = den, White = IsDisplayHdr ? monitor!.SdrWhiteLevelNits : StandardWhite };
        if (mode is not null)
        {
            wanted = wanted with { Width = (uint)mode.Width, Height = (uint)mode.Height };
        }

        if (wanted != _video)
        {
            _video = wanted;
            Obs.SetVideo(ApplyVideo);
        }
    }

    private void ApplyVideo(VideoSettings video)
    {
        video.Resolution(_video.Width, _video.Height).Fps(_video.Num, _video.Den);
        video.SdrWhiteLevel = _video.White;
    }

    /// <summary>Fragt OBS nach allen Formaten der Karte. Dauert, weil DirectShow dafür jedes Bildgerät kurz anfasst.</summary>
    public static IReadOnlyList<VideoMode> ReadModes(string deviceId)
    {
        var properties = Native.obs_get_source_properties(SourceType);
        if (properties == 0)
        {
            return [];
        }

        try
        {
            // OBS füllt die Listen passend zur Auswahl, also jede Auflösung und jedes Pixelformat einmal auswählen
            var modes = new List<VideoMode>();
            Select(properties, deviceId, "", 0);
            foreach (var resolution in Items(properties, "resolution", (list, i) => Marshal.PtrToStringUTF8(Native.obs_property_list_item_string(list, i)) ?? ""))
            {
                if (resolution.Split('x') is not [var w, var h] || !int.TryParse(w, out var width) || !int.TryParse(h, out var height))
                {
                    continue;
                }

                Select(properties, deviceId, resolution, 0);
                foreach (var pixel in Items(properties, "video_format", Native.obs_property_list_item_int).Where(PixelNames.ContainsKey))
                {
                    Select(properties, deviceId, resolution, pixel);

                    // 0 und −1 heißen „höchste“ und „wie OBS“
                    modes.AddRange(Items(properties, "frame_interval", Native.obs_property_list_item_int).Where(i => i > 0)
                        .Select(i => new VideoMode(width, height, FormatChoice.FpsFromInterval(i), PixelNames[pixel])));
                }
            }

            return FormatChoice.Sort(modes);
        }
        finally
        {
            Native.obs_properties_destroy(properties);
        }
    }

    private static void Select(nint properties, string deviceId, string resolution, long pixel)
    {
        // Jedes Mal frisch, weil OBS sich darin Vorschläge merkt
        using var settings = new ObsSettings();
        settings.Set("video_device_id", deviceId).Set("res_type", 1L).Set("resolution", resolution)
            .Set("frame_interval", 0L).Set("video_format", pixel);
        Native.obs_properties_apply_settings(properties, settings.NativeHandle);
    }

    private static List<T> Items<T>(nint properties, string name, Func<nint, nuint, T> read)
    {
        var list = Native.obs_properties_get(properties, name);
        var items = new List<T>();
        for (nuint i = 0; i < Native.obs_property_list_item_count(list); i++)
        {
            if (!Native.obs_property_list_item_disabled(list, i))
            {
                items.Add(read(list, i));
            }
        }

        return items;
    }

    /// <summary>Öffnet die Karte im Hintergrund. Ob es klappt, zeigen <see cref="Frames"/> und das Protokoll.</summary>
    /// <param name="mode">null = Vorgabe der Karte.</param>
    /// <param name="withAudio">Den Ton über DirectShow mitnehmen, wenn die Karte in Windows keinen eigenen Toneingang hat.</param>
    public void Open(VideoDevice device, VideoMode? mode, BlackLevel blackLevel, bool withAudio)
    {
        Close();
        using var settings = new ObsSettings();
        settings.Set("video_device_id", device.Id)
            .Set("buffering", 2L) // aus
            .Set("deactivate_when_not_showing", false)
            .Set("autorotation", false)
            .Set("color_space", mode?.IsHdr == true ? "2100PQ" : "default")
            .Set("color_range", blackLevel switch { BlackLevel.Limited => "partial", BlackLevel.Full => "full", _ => "default" })

            // Für MJPEG gibt es dort keinen Hardware-Weg, und eingeschaltet baut OBS den Entpacker für jedes Bild neu auf
            .Set("hw_decode", false)

            // Eigenes Tongerät ohne Angabe = kein Ton. Sonst öffnet OBS den Ton der Karte neben unserer Aufnahme
            .Set("use_custom_audio_device", !withAudio);
        if (mode is not null)
        {
            settings.Set("res_type", 1L)
                .Set("resolution", $"{mode.Width}x{mode.Height}")
                .Set("frame_interval", (long)Math.Round(10_000_000 / mode.Fps))
                .Set("video_format", PixelNames.FirstOrDefault(p => p.Value == mode.Pixel).Key);
        }

        var source = Source.CreatePrivate(SourceType, "Karte", settings);
        _source = source;
        var handle = source.NativeHandle;
        var result = new Native.ProfilerResult();
        double lastInput = 0;
        _tick = Obs.SubscribeTick(_ =>
        {
            // Der Mittelwert über die Ankunftszeiten (ns) ändert sich genau dann, wenn ein neues Bild dazukam.
            // 0 heißt „noch keine Messung“, auch nach jedem SetVideo, und ist kein Bild
            if (Native.source_profiler_fill_result(handle, ref result) && result.AsyncInput > 0 && result.AsyncInput != lastInput)
            {
                lastInput = result.AsyncInput;
                Frames.Add(Now);
            }
        });
        if (_display is not null)
        {
            _display.Source = source;
        }
    }

    public void Close()
    {
        _tick?.Dispose();
        _tick = null;
        if (_source is not null)
        {
            if (_display is not null)
            {
                _display.Source = null;
            }

            _source.Dispose();
            _source = null;

            // OBS räumt im Hintergrund auf. Ohne Warten wäre die Karte beim nächsten Öffnen noch belegt
            Obs.WaitForDestroyQueue();
        }

        Frames.Reset();
    }

    /// <summary>Ist das Bild gerade schwarz? Prüft einen senkrechten Streifen, das reicht und ist billiger als alles zu holen.</summary>
    public bool IsBlack()
    {
        const int stripe = 320;
        const byte brightest = 20;
        if (_source is not { Width: > stripe } source || source.TakeScreenshot((source.Width - stripe) / 2, 0, stripe, 0) is not { } picture)
        {
            return false;
        }

        for (var i = 0; i < picture.Pixels.Length; i += 4)
        {
            if (Math.Max(picture.Pixels[i], Math.Max(picture.Pixels[i + 1], picture.Pixels[i + 2])) > brightest)
            {
                return false;
            }
        }

        return true;
    }

    public void Dispose()
    {
        Close();
        _display?.Dispose();
        _context.Dispose();
    }
}
