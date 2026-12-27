namespace Channel8.Logic;

/// <summary>Was gerade mit der Karte los ist. Die Oberfläche macht daraus Titel, Text und Knopf.</summary>
public enum EngineState
{
    Searching, NoDevice, DeviceLost, Starting, Running, NoSignal, Busy, FormatFailed, AccessDenied, Failed,
}

public enum ScaleMode { Fit, Fill, OneToOne }
public enum HdrMode { Off, On }
/// <summary>Das Aussehen des Programms. Jeder Name ist auch der Name der XAML-Datei in Theme.</summary>
public enum Design { Eyt, Clippy }

public enum AppLanguage { German, English }
public enum BlackLevel { Auto, Limited, Full }

/// <summary>Ein Bildgerät. <paramref name="IsCaptureCard"/> = wahrscheinlich Karte statt Webcam.</summary>
public sealed record VideoDevice(string Id, string Name, bool IsCaptureCard);

public sealed record AudioDevice(string Id, string Name);

/// <summary>Ein Bildformat. <paramref name="Pixel"/> wie bei OBS: NV12, YUY2, P010, MJPEG …</summary>
public sealed record VideoMode(int Width, int Height, double Fps, string Pixel)
{
    public bool IsHdr => Pixel == "P010";
}

public sealed record EngineStatus(EngineState State, string? DeviceName = null, VideoMode? Mode = null,
    bool HdrInput = false, bool HdrOutput = false, bool AudioRunning = false, string? AudioName = null, string? Detail = null)
{
    /// <summary>Lange nur schwarz und still: vielleicht HDCP. Nur ein Hinweis, das Bild bleibt.</summary>
    public bool MaybeProtected { get; init; }
}

/// <summary>Messwerte für F3 und den Bericht. Interne Werte, Karte und Monitor stecken nicht drin.</summary>
public sealed record EngineStats(double FramesPerSecond, double RenderFps, long LaggedFrames, double FrameGapP99Ms,
    double AudioBufferMs, double AudioDriftPpm, long AudioDropouts, int Reconnects);

/// <summary>
/// Der Kern hinter der Oberfläche: findet die Karte, zeichnet ihr Bild in ein Fenster und spielt den Ton.
/// Alle Methoden vom Oberflächen-Thread aufrufen, sie blockieren nicht. Ereignisse kommen von irgendeinem Thread.
/// Verbindet sich nach Störungen selbst neu.
/// </summary>
public interface ICaptureEngine : IDisposable
{
    EngineStatus Status { get; }
    event Action<EngineStatus>? StatusChanged;

    /// <summary>Gerätelisten haben sich geändert.</summary>
    event Action? DevicesChanged;

    IReadOnlyList<VideoDevice> VideoDevices { get; }
    IReadOnlyList<AudioDevice> AudioInputs { get; }
    IReadOnlyList<AudioDevice> AudioOutputs { get; }

    /// <summary>Formate der aktuellen Karte, beste zuerst. Leer, solange unbekannt.</summary>
    IReadOnlyList<VideoMode> Modes { get; }

    /// <summary>Fenster, in das gezeichnet wird. Größen in echten Pixeln. Das Bild wird immer eingepasst; „Füllen“ und „1:1“ macht die Oberfläche über die Fenstergröße.</summary>
    void Attach(nint window, int width, int height);
    void Resize(int width, int height);

    /// <summary>Der Monitor hat gewechselt oder HDR wurde umgeschaltet.</summary>
    void MonitorChanged(double refreshRate);

    void Start(AppSettings settings);

    /// <summary>Übernimmt geänderte Einstellungen und baut nur neu auf, was nötig ist. Lautstärke und Stumm wirken sofort.</summary>
    void Apply(AppSettings settings);

    /// <summary>Sofort neu suchen und verbinden.</summary>
    void Retry();

    EngineStats GetStats();

    /// <summary>Bericht zum Kopieren, ohne Benutzernamen und ohne Bild- oder Toninhalte.</summary>
    string BuildReport();
}
