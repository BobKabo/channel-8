using Channel8.Logic;

namespace Channel8;

/// <summary>Protokoll in %LocalAppData%\Channel8, damit man bei Problemen etwas zum Weiterschicken hat. Wirft nie, auch OBS-Threads schreiben hier.</summary>
internal static class Log
{
    private const long MaxBytes = 1_000_000;
    private const int RecentLines = 120;

    private static readonly Lock Gate = new();
    private static readonly string Home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    private static readonly string User = Environment.UserName;
    private static readonly Queue<string> Recent = new();
    private static bool _started;
    private static string? _lastOnce;

    public static string DataFolder { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Channel8");

    public static string FilePath { get; } = Path.Combine(DataFolder, "protokoll.txt");

    public static void Write(string text)
    {
        var line = $"{DateTime.Now:HH:mm:ss.fff} {PrivacyFilter.Clean(text.TrimEnd(), Home, User)}";
        lock (Gate)
        {
            Recent.Enqueue(line);
            if (Recent.Count > RecentLines)
            {
                Recent.Dequeue();
            }

            try
            {
                // Bei jedem Start eine neue Datei. Die davor bleibt, denn nach einem Absturz startet man als Erstes neu
                if (!_started || new FileInfo(FilePath) is { Exists: true, Length: > MaxBytes })
                {
                    _started = true;
                    Directory.CreateDirectory(DataFolder);
                    if (File.Exists(FilePath))
                    {
                        File.Move(FilePath, Path.Combine(DataFolder, "protokoll-davor.txt"), overwrite: true);
                    }
                }

                File.AppendAllText(FilePath, line + Environment.NewLine);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Ohne Protokoll weiter
            }
        }
    }

    /// <summary>Für Fehler, die sich mehrmals pro Sekunde wiederholen können: Gleiches hintereinander steht nur einmal da.</summary>
    public static void WriteOnce(string text)
    {
        if (Interlocked.Exchange(ref _lastOnce, text) != text)
        {
            Write(text);
        }
    }

    /// <summary>Die letzten Zeilen für den Bericht.</summary>
    public static string Tail()
    {
        lock (Gate)
        {
            return string.Join(Environment.NewLine, Recent);
        }
    }
}
