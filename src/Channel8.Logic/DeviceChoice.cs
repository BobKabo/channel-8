using System.Text.RegularExpressions;

namespace Channel8.Logic;

public enum DeviceKind { Card, Webcam, Virtual }

/// <summary>Welches Gerät ist die Karte, und welcher Ton gehört dazu? Windows verrät beides nur über die Namen.</summary>
public static partial class DeviceChoice
{
    private static readonly string[] WebcamWords = ["webcam", "facecam", "camera", "kamera"];
    private static readonly string[] VirtualWords = ["virtual", "virtuell", "nvidia broadcast", "stream engine"];
    private static readonly string[] CardWords =
    [
        "live gamer", "gc5", "capture", "hdmi", "elgato", "cam link", "hd60", "4k60", "magewell", "blackmagic", "decklink",
        "ripsaw", "shadowcast", "ezcap", "avermedia",
    ];

    /// <summary>Stehen in fast jedem Gerätenamen und sagen nichts darüber, ob Bild und Ton zusammengehören.</summary>
    private static readonly HashSet<string> CommonWords =
        ["usb", "usb2", "usb3", "0", "2", "3", "hd", "video", "audio", "capture", "hdmi", "digital", "interface", "device"];

    private static readonly string[] MainInputWords = ["hdmi", "digital"];
    private static readonly string[] SideInputWords = ["line", "mic", "mikro", "chat"];

    /// <param name="id">Kennung wie bei OBS: „Name:Pfad“. Programme ohne echtes Gerät haben keinen Pfad.</param>
    public static DeviceKind Classify(string name, string id)
    {
        if (id.EndsWith(':') || Has(name, VirtualWords))
        {
            return DeviceKind.Virtual;
        }

        // Viele billige Karten melden sich genau als „USB Video“, Webcams als „USB Video Device“
        var card = Has(name, CardWords) || name.Equals("USB Video", StringComparison.OrdinalIgnoreCase);
        return card && !Has(name, WebcamWords) ? DeviceKind.Card : DeviceKind.Webcam;
    }

    /// <summary>Ohne Wunsch die erste Karte, nie von selbst eine Webcam. Am anderen USB-Anschluss ändert sich die Kennung, dann zählt der Name.</summary>
    public static VideoDevice? PickVideo(IReadOnlyList<VideoDevice> devices, string? id, string? name) =>
        id is null
            ? devices.FirstOrDefault(d => d.IsCaptureCard)
            : devices.FirstOrDefault(d => d.Id == id) ?? devices.FirstOrDefault(d => d.Name == name);

    /// <summary>Der Toneingang der Karte. null = keiner passt, denn ein fremdes Mikrofon wäre schlimmer als kein Ton.</summary>
    public static AudioDevice? PickAudio(string videoName, IReadOnlyList<AudioDevice> inputs) =>
        inputs.Where(i => BelongsTogether(videoName, i.Name))
            .OrderByDescending(i => (Has(i.Name, MainInputWords) ? 1 : 0) - (Has(i.Name, SideInputWords) ? 1 : 0))
            .FirstOrDefault();

    private static bool BelongsTogether(string video, string audio)
    {
        if (video != "" && audio.Contains(video, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        var wanted = Words(video);
        return wanted.Count > 0 && wanted.Intersect(Words(audio)).Count() >= wanted.Count * 0.6;
    }

    private static HashSet<string> Words(string name) =>
        [.. WordRegex().Matches(name.ToLowerInvariant()).Select(m => m.Value).Where(w => !CommonWords.Contains(w))];

    private static bool Has(string name, string[] words) => words.Any(w => name.Contains(w, StringComparison.OrdinalIgnoreCase));

    [GeneratedRegex("[a-z0-9]+")]
    private static partial Regex WordRegex();
}
