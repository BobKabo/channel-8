namespace Channel8.Logic;

/// <summary>Sortiert die Formate der Karte und wählt eins aus.</summary>
public static class FormatChoice
{
    private const double SlowestFps = 24;
    private const double SmoothFps = 50;
    private const int FallbackHz = 60;

    /// <summary>DirectShow rechnet in 100 ns pro Bild.</summary>
    public static double FpsFromInterval(long interval) => interval > 0 ? Math.Round(10_000_000.0 / interval, 2) : 0;

    /// <summary>
    /// Beste zuerst. Flüssig geht vor scharf, unkomprimiert vor MJPEG (das kostet Bildqualität und Zeit beim Entpacken).
    /// </summary>
    public static IReadOnlyList<VideoMode> Sort(IEnumerable<VideoMode> modes)
    {
        var all = modes.Where(m => m.Fps >= SlowestFps).ToHashSet();

        // 59,94 neben 60 verwirrt nur: Die Konsole gibt das Tempo vor, die Karte nimmt beides an
        return
        [
            .. all.Where(m => m.Fps == Math.Round(m.Fps) || !all.Contains(m with { Fps = Math.Round(m.Fps) }))
                .OrderByDescending(m => m.Fps >= SmoothFps && m.Height >= 720)
                .ThenBy(m => IsCompressed(m.Pixel))
                .ThenByDescending(m => m.Width * m.Height)
                .ThenByDescending(m => m.Fps)
                .ThenBy(m => PixelRank(m.Pixel)),
        ];
    }

    /// <summary>
    /// Der Wunsch, sonst das beste Format. Ob die Konsole HDR schickt, verrät die Karte nicht, und normales Bild sähe als HDR gelesen
    /// falsch aus. Deshalb kommt P010 nur, wenn HDR eingeschaltet ist, und dann immer. Kann die Karte kein HDR, gibt es ein normales Bild.
    /// </summary>
    /// <param name="broken">Formate, mit denen die Karte gerade nicht startet.</param>
    public static VideoMode? Pick(IReadOnlyList<VideoMode> modes, VideoMode? wanted, HdrMode hdr, IReadOnlyCollection<VideoMode>? broken = null)
    {
        // Leere Liste = Formate nicht lesbar, dann den Wunsch trotzdem versuchen
        if (wanted is not null && (modes.Count == 0 || modes.Contains(wanted)) && wanted.IsHdr == (hdr == HdrMode.On))
        {
            return wanted;
        }

        var usable = Sort(modes).Where(m => broken?.Contains(m) != true).ToList();
        return (hdr == HdrMode.On ? usable.Find(m => m.IsHdr) : null) ?? usable.Find(m => !m.IsHdr);
    }

    /// <summary>Bildtakt für OBS als Bruch, passend zum Monitor.</summary>
    public static (uint Num, uint Den) RenderRate(double hz)
    {
        var usable = double.IsFinite(hz) && hz > 1 ? Math.Clamp(hz, 30, 240) : FallbackHz;
        return ((uint)Math.Round(usable * 1000), 1000);
    }

    private static bool IsCompressed(string pixel) => pixel is "MJPEG" or "H264" or "HEVC";

    private static int PixelRank(string pixel) => pixel switch
    {
        "NV12" => 0,
        "YUY2" => 1,
        "P010" => 3,
        _ => 2,
    };
}
