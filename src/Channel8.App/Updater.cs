using System.Diagnostics;
using System.Net.Http;
using System.Reflection;
using Channel8.Logic;

namespace Channel8;

/// <summary>Sucht beim Start nach einer neuen Version. Installiert wird nur auf Knopfdruck, nie von selbst mitten im Spiel.</summary>
internal sealed class Updater
{
    private static readonly HttpClient Http = new();
    private static readonly string Folder = Path.Combine(Path.GetTempPath(), "Channel8-Update");

    public static Version Current { get; } = Assembly.GetExecutingAssembly().GetName().Version is { } v ? new(v.Major, v.Minor, v.Build) : new(0, 0, 0);

    /// <summary>Der Installer legt den Deinstaller in den Programmordner. Aus dem ZIP gestartet gibt es ihn nicht.</summary>
    private static bool IsInstalled => File.Exists(Path.Combine(AppContext.BaseDirectory, "unins000.exe"));

    public Release? Available { get; private set; }

    /// <summary>null = lädt gerade nicht.</summary>
    public int? Percent { get; private set; }

    public bool Failed { get; private set; }

    /// <summary>Kommt auf dem Thread, der <see cref="CheckAsync"/> oder <see cref="InstallAsync"/> gerufen hat.</summary>
    public event Action? Changed;

    public void Pretend(Release release) => Available = release;

    public async Task CheckAsync()
    {
        try
        {
            if (Directory.Exists(Folder))
            {
                Directory.Delete(Folder, recursive: true);
            }

            Available = await Updates.CheckAsync(Http, Current);
            Log.Write(Available is { } found ? $"Neue Version: {found.Version}" : "Keine neue Version");
            Changed?.Invoke();
        }
        catch (Exception ex)
        {
            // Kein Internet, GitHub weg oder Repo privat: Spielen geht trotzdem
            Log.Write($"Suche nach neuer Version ging nicht: {ex.Message}");
        }
    }

    /// <summary>true = das Programm muss jetzt zugehen, der Installer wartet darauf und startet es danach neu.</summary>
    public async Task<bool> InstallAsync()
    {
        if (Available is not { } release || Percent is not null)
        {
            return false;
        }

        if (!IsInstalled)
        {
            Start(release.Page.AbsoluteUri);
            return false;
        }

        (Percent, Failed) = (0, false);
        Changed?.Invoke();
        try
        {
            Directory.CreateDirectory(Folder);
            var setup = Path.Combine(Folder, Updates.SetupName);
            await Updates.DownloadAsync(Http, release, setup, new Progress<int>(p =>
            {
                if (Percent is not null)
                {
                    Percent = p;
                    Changed?.Invoke();
                }
            }));
            Log.Write($"Starte Installer für {release.Version}");
            Start(setup, "/SILENT /SUPPRESSMSGBOXES /NORESTART /NOCANCEL /UPDATE");
            return true;
        }
        catch (Exception ex)
        {
            Log.Write($"Update ging nicht: {ex.Message}");
            (Percent, Failed) = (null, true);
            Changed?.Invoke();
            return false;
        }
    }

    private static void Start(string what, string arguments = "") => Process.Start(new ProcessStartInfo(what, arguments) { UseShellExecute = true })?.Dispose();
}
