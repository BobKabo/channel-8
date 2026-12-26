namespace Channel8.Ui;

/// <summary>Protokoll des letzten Starts, damit man bei Problemen etwas zum Weiterschicken hat.</summary>
internal static class Log
{
    private static readonly Lock Gate = new();
    private static readonly string Home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

    public static string FilePath { get; private set; } = "";

    public static void Start(string folder)
    {
        FilePath = Path.Combine(folder, "protokoll.txt");
        try
        {
            Directory.CreateDirectory(folder);

            // Nach einem Absturz startet man neu: Das Protokoll davon soll dann noch da sein
            if (File.Exists(FilePath))
            {
                File.Move(FilePath, Path.Combine(folder, "protokoll-davor.txt"), overwrite: true);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Dann eben ohne Protokoll
        }
    }

    /// <summary>Von jedem Thread aus, wirft nie.</summary>
    public static void Write(string text)
    {
        // Das Protokoll schickt man weiter: Der Windows-Name muss nicht drinstehen
        text = Home.Length == 0 ? text : text.Replace(Home, "%UserProfile%", StringComparison.OrdinalIgnoreCase);
        lock (Gate)
        {
            try
            {
                File.AppendAllText(FilePath, $"{DateTime.Now:HH:mm:ss.fff} {text.TrimEnd()}{Environment.NewLine}");
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
            {
                // Ohne Protokoll weiter
            }
        }
    }
}
