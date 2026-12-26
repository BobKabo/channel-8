namespace Channel8.Logic.Ui;

public enum StateAction { None, Retry, AutomaticMode, OpenPrivacySettings }

/// <summary>Was statt des Bildes zu sehen ist: ein Titel, was zu tun ist und höchstens ein Knopf.</summary>
public sealed record StateView(string Title, string Text, string? Button = null, StateAction Action = StateAction.None);

public static class StateTexts
{
    /// <summary>null = es gibt ein Bild. <paramref name="obsRunning"/>: OBS wird nur genannt, wenn es auch läuft.</summary>
    public static StateView? For(EngineStatus status, bool obsRunning) => status.State switch
    {
        EngineState.Running => null,
        EngineState.Searching => new("SUCHE KARTE", "Einen Moment."),
        EngineState.Starting => new("GLEICH DA", $"{status.DeviceName ?? "Die Karte"} startet."),
        EngineState.NoDevice => new("KEINE KARTE", "Steck deine Capture Card per USB an. Sie wird von selbst gefunden.",
            "Neu suchen", StateAction.Retry),
        EngineState.DeviceLost => new("KARTE WEG", "Prüf das USB-Kabel. Sobald die Karte wieder da ist, geht es weiter.",
            "Neu suchen", StateAction.Retry),
        EngineState.NoSignal => new("KEIN SIGNAL", "Schalte die Konsole ein und prüf das HDMI-Kabel. Das Bild kommt dann von selbst."),
        EngineState.Busy => new("KARTE BELEGT", obsRunning
            ? "OBS benutzt sie gerade. Schließ OBS oder schalte die Quelle dort aus."
            : "Ein anderes Programm benutzt sie gerade. Schließ es, dann kommt das Bild.",
            "Nochmal versuchen", StateAction.Retry),
        EngineState.FormatFailed => new("FORMAT GEHT NICHT", status.Mode is { } mode
            ? $"Die Karte liefert {Labels.Mode(mode)} gerade nicht. Nimm das automatische Format."
            : "Die Karte liefert dieses Format gerade nicht. Nimm das automatische.",
            "Automatisch nehmen", StateAction.AutomaticMode),
        EngineState.AccessDenied => new("KEIN ZUGRIFF", "Windows sperrt die Karte wie eine Kamera. Erlaube Desktop-Apps den Kamerazugriff.",
            "Windows-Einstellungen öffnen", StateAction.OpenPrivacySettings),
        _ => new("HAT NICHT GEKLAPPT", "Versuch es nochmal. Hilft das nicht, zieh die Karte kurz ab und steck sie wieder an.",
            "Nochmal versuchen", StateAction.Retry),
    };
}
