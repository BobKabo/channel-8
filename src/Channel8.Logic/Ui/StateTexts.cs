using static Channel8.Logic.Ui.Translation;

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
        EngineState.Searching => new(T("Suche Karte", "Looking for card"), T("Einen Moment.", "One moment.")),
        EngineState.Starting => new(T("Gleich da", "Almost there"),
            T($"{status.DeviceName ?? "Die Karte"} startet.", $"{status.DeviceName ?? "The card"} is starting.")),
        EngineState.NoDevice => new(T("Keine Karte", "No card"),
            T("Steck deine Capture Card per USB an. Sie wird von selbst gefunden.", "Plug in your capture card via USB. It will be found automatically."),
            T("Neu suchen", "Search again"), StateAction.Retry),
        EngineState.DeviceLost => new(T("Karte weg", "Card disconnected"),
            T("Prüf das USB-Kabel. Sobald die Karte wieder da ist, geht es weiter.", "Check the USB cable. The picture returns as soon as the card is back."),
            T("Neu suchen", "Search again"), StateAction.Retry),
        EngineState.NoSignal => new(T("Kein Signal", "No signal"),
            T("Schalte die Konsole ein und prüf das HDMI-Kabel. Das Bild kommt dann von selbst.", "Turn on the console and check the HDMI cable. The picture will then appear on its own.")),
        EngineState.Busy => new(T("Karte belegt", "Card in use"), obsRunning
            ? T("OBS benutzt sie gerade. Schließ OBS oder schalte die Quelle dort aus.", "OBS is using it right now. Close OBS or turn off the source there.")
            : T("Ein anderes Programm benutzt sie gerade. Schließ es, dann kommt das Bild.", "Another program is using it right now. Close it and the picture will appear."),
            T("Nochmal versuchen", "Try again"), StateAction.Retry),
        EngineState.FormatFailed => new(T("Format geht nicht", "Format unavailable"), status.Mode is { } mode
            ? T($"Die Karte liefert {Labels.Mode(mode)} gerade nicht. Nimm das automatische Format.", $"The card is not delivering {Labels.Mode(mode)} right now. Use the automatic format.")
            : T("Die Karte liefert dieses Format gerade nicht. Nimm das automatische.", "The card is not delivering this format right now. Use the automatic one."),
            T("Automatisch nehmen", "Use automatic"), StateAction.AutomaticMode),
        EngineState.AccessDenied => new(T("Kein Zugriff", "No access"),
            T("Windows sperrt die Karte wie eine Kamera. Erlaube Desktop-Apps den Kamerazugriff.", "Windows treats the card as a camera and is blocking it. Allow desktop apps to access your camera."),
            T("Windows-Einstellungen öffnen", "Open Windows settings"), StateAction.OpenPrivacySettings),
        _ => new(T("Hat nicht geklappt", "That did not work"),
            T("Versuch es nochmal. Hilft das nicht, zieh die Karte kurz ab und steck sie wieder an.", "Try again. If that does not help, unplug the card briefly and plug it back in."),
            T("Nochmal versuchen", "Try again"), StateAction.Retry),
    };
}
