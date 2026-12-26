namespace Channel8.Logic;

/// <summary>OBS meldet ein gescheitertes Öffnen der Karte nur im Protokoll.</summary>
public static class ObsLog
{
    // Diese Zeilen heißen „jemand anderes hat die Karte“: Gerät hängt, keine Ressourcen mehr, Video-Hardware belegt, wird verwendet
    private static readonly string[] BusyCodes = ["8007001F", "800705AA", "C00D3704", "80070020", "800700AA"];

    private static readonly string[] FormatLines =
    [
        "Video format match failed", "Could not get closest video media type", "Could not set video format", "ResolutionValid failed",
        "Frame width or height are zero",
    ];

    // „ConnectPins: failed“ gehört nicht dazu, danach probiert OBS noch einen zweiten Weg
    private static readonly string[] OtherLines =
    [
        "ConnectFilters: RenderStream failed", "Run failed", "data.GetDevice failed", "Could not get video filter", "Could not get video pin",
        "Could not get IAMStreamConfig", "Failed to create IGraphBuilder", "Video configuration failed",
    ];

    /// <summary>null = die Zeile bedeutet kein gescheitertes Öffnen.</summary>
    public static EngineState? Failure(string line)
    {
        var format = FormatLines.Any(line.Contains);
        return !format && !OtherLines.Any(line.Contains) ? null
            : BusyCodes.Any(c => line.Contains(c, StringComparison.OrdinalIgnoreCase)) ? EngineState.Busy
            : format ? EngineState.FormatFailed
            : EngineState.Failed;
    }
}
