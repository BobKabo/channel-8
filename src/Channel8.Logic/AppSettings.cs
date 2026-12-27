namespace Channel8.Logic;

/// <summary>Alles, was sich das Programm merkt. Unveränderlich, geändert wird mit <c>with</c>.</summary>
public sealed record AppSettings
{
    /// <summary>null = automatisch die erste Capture Card.</summary>
    public string? VideoDeviceId { get; init; }
    public string? VideoDeviceName { get; init; }

    /// <summary>null = passend zum Bild, "" = kein Ton.</summary>
    public string? AudioInputId { get; init; }

    /// <summary>null = Windows-Standard, folgt einem Wechsel.</summary>
    public string? AudioOutputId { get; init; }

    /// <summary>null = automatisch.</summary>
    public VideoMode? Mode { get; init; }

    /// <summary>Muss man selbst einschalten: Ob die Konsole HDR schickt, verrät die Karte nicht.</summary>
    public HdrMode Hdr { get; init; } = HdrMode.Off;
    public BlackLevel BlackLevel { get; init; } = BlackLevel.Auto;
    public ScaleMode Scale { get; init; } = ScaleMode.Fit;

    /// <summary>0 bis 100.</summary>
    public int Volume { get; init; } = 70;
    public bool Muted { get; init; }

    /// <summary>Ton später abspielen, 0 bis 200 ms.</summary>
    public int AudioDelayMs { get; init; }

    /// <summary>null = wie Windows.</summary>
    public AppLanguage? Language { get; init; }

    public Design Design { get; init; } = Design.Eyt;

    /// <summary>Gilt nur beim Design Clippy, bleibt beim Umschalten aber erhalten.</summary>
    public ClippyLook Clippy { get; init; } = new();

    public bool StartFullscreen { get; init; }

    /// <summary>Gerätename des Monitors, null = der, auf dem das Fenster liegt.</summary>
    public string? FullscreenMonitor { get; init; }

    public double WindowLeft { get; init; } = double.NaN;
    public double WindowTop { get; init; } = double.NaN;
    public double WindowWidth { get; init; } = 1280;
    public double WindowHeight { get; init; } = 720;
    public bool WindowMaximized { get; init; }
    public bool HintShown { get; init; }
}
