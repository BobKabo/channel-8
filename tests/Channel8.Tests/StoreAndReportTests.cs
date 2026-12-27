using Channel8.Logic;

namespace Channel8.Tests;

public sealed class SettingsStoreTests : IDisposable
{
    readonly string _dir = Path.Combine(Path.GetTempPath(), "c8 Prüfung äöü " + Guid.NewGuid());
    string File1 => Path.Combine(_dir, "einstellungen.json");

    public void Dispose() { if (Directory.Exists(_dir)) Directory.Delete(_dir, true); }

    AppSettings LoadText(string text)
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(File1, text);
        return new SettingsStore(File1).Load();
    }

    [Fact]
    public void Fehlende_Datei_ergibt_Standardwerte() => Assert.Equal(new AppSettings(), new SettingsStore(File1).Load());

    [Fact]
    public void Alles_uebersteht_Speichern_und_Laden_auch_Umlaute()
    {
        var settings = new AppSettings
        {
            VideoDeviceId = @"Größe ß 漢字:\\?\usb#1", VideoDeviceName = "Größe ß 漢字", AudioInputId = "", AudioOutputId = "{0.0.0}",
            Mode = new VideoMode(1920, 1080, 59.94, "P010"), Hdr = HdrMode.On, BlackLevel = BlackLevel.Full, Scale = ScaleMode.Fill,
            Design = Design.Clippy, Language = AppLanguage.English, Volume = 0, Muted = true, AudioDelayMs = 200, StartFullscreen = true, FullscreenMonitor = @"\\.\DISPLAY2",
            WindowLeft = -1900.5, WindowTop = 12, WindowWidth = 900, WindowHeight = 600, HintShown = true,
        };
        Assert.True(new SettingsStore(File1).Save(settings));
        Assert.Equal(settings, new SettingsStore(File1).Load());
    }

    [Fact]
    public void Erster_Start_ohne_Fensterlage_laesst_sich_speichern()
    {
        // NaN ist in JSON nicht erlaubt, ohne Vorkehrung wirft Save
        Assert.True(new SettingsStore(File1).Save(new AppSettings()));
        Assert.Equal(new AppSettings(), new SettingsStore(File1).Load());
    }

    [Theory]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("{ \"Volume\": 35, kaputt")]
    [InlineData("\0\0\0\0\0\0")]
    [InlineData("{ \"Volume\": \"laut\" }")]
    [InlineData("{ \"Scale\": \"Quer\" }")]
    [InlineData("{ \"Volume\": 99999999999999 }")]
    public void Kaputte_Datei_ergibt_Standardwerte_und_danach_geht_Speichern(string text)
    {
        Assert.Equal(new AppSettings(), LoadText(text));
        Assert.True(new SettingsStore(File1).Save(new AppSettings { Volume = 12 }));
        Assert.Equal(12, new SettingsStore(File1).Load().Volume);
    }

    [Theory]
    [InlineData("{ \"Volume\": 5000, \"AudioDelayMs\": -40 }")]
    [InlineData("{ \"Volume\": -1, \"AudioDelayMs\": 900000 }")]
    [InlineData("{ \"WindowWidth\": 0, \"WindowHeight\": -5 }")]
    [InlineData("{ \"WindowWidth\": \"NaN\", \"WindowHeight\": \"Infinity\" }")]
    [InlineData("{ \"Hdr\": 77, \"Scale\": 77, \"BlackLevel\": 77, \"Design\": 77, \"Language\": 77 }")]
    public void Unsinnige_Werte_werden_brauchbar(string text)
    {
        var s = LoadText(text);
        Assert.InRange(s.Volume, 0, 100);
        Assert.InRange(s.AudioDelayMs, 0, 200);
        Assert.True(double.IsFinite(s.WindowWidth) && s.WindowWidth >= 100);
        Assert.True(double.IsFinite(s.WindowHeight) && s.WindowHeight >= 100);
        Assert.True(Enum.IsDefined(s.Hdr) && Enum.IsDefined(s.Scale) && Enum.IsDefined(s.BlackLevel) && Enum.IsDefined(s.Design) && s.Language is null);
    }

    [Fact]
    public void Unbekannte_Felder_aus_neueren_Versionen_stoeren_nicht()
        => Assert.Equal(20, LoadText("{ \"Volume\": 20, \"Zukunft\": { \"a\": 1 } }").Volume);

    [Fact]
    public void Unschreibbarer_Ort_wirft_nicht()
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(Path.Combine(_dir, "datei"), "");
        Assert.False(new SettingsStore(Path.Combine(_dir, "datei", "einstellungen.json")).Save(new AppSettings()));
    }
}

public class PrivacyFilterTests
{
    [Theory]
    [InlineData(@"Datei C:\Users\Max Muster\AppData\Local\x.txt fehlt")]
    [InlineData(@"c:\users\max muster\appdata")]
    [InlineData("C:/Users/Max Muster/AppData")]
    [InlineData(@"C:\\Users\\Max Muster\\AppData")]
    [InlineData("Angemeldet als MAX MUSTER.")]
    public void Benutzername_steht_nirgends(string text)
        => Assert.DoesNotContain("max muster", PrivacyFilter.Clean(text, @"C:\Users\Max Muster", "Max Muster"), StringComparison.OrdinalIgnoreCase);

    [Fact]
    public void Profilordner_heisst_anders_als_der_Benutzer()
    {
        var clean = PrivacyFilter.Clean(@"C:\Users\maxmu\Desktop, Benutzer Max", @"C:\Users\maxmu", "Max");
        Assert.DoesNotContain("maxmu", clean);
        Assert.DoesNotContain("Benutzer Max", clean);
        Assert.Contains("Desktop", clean);
    }

    [Theory]
    [InlineData(@"\\?\usb#vid_07ca&pid_2553&mi_00#SN5204712345678#{65e8773d-8f56-11d0-a3b9-00a0c9223196}\global")]
    [InlineData(@"video_device_id: Live Gamer ULTRA S:\\?\usb#vid_07ca&pid_2553&mi_00#SN5204712345678#{65e8773d}, \\?\hid#vid_07ca#SN5204712345678#{1}")]
    public void Seriennummer_der_Karte_fehlt_Hersteller_und_Modell_bleiben(string text)
    {
        var clean = PrivacyFilter.Clean(text, @"C:\Users\Max", "Max");
        Assert.DoesNotContain("5204712345678", clean);
        Assert.Contains("vid_07ca&pid_2553", clean);
    }

    [Theory]
    [InlineData(@"C:\Users\jo\AppData")]
    [InlineData("C:/Users/jo/AppData")]
    public void Kurzer_Name_steht_auch_nicht_im_Pfad(string text)
        => Assert.Equal("%UserProfile%", PrivacyFilter.Clean(text, @"C:\Users\jo", "jo")[..13]);

    [Fact]
    public void Kurzer_Name_zerstoert_keine_anderen_Woerter()
        => Assert.Contains("Format", PrivacyFilter.Clean("Format NV12", @"C:\Users\or", "or"));

    [Theory]
    [InlineData("", "")]
    [InlineData(@"C:\Users\x", "")]
    public void Leere_Angaben_lassen_den_Text_ganz(string profile, string user)
        => Assert.Equal("Karte läuft", PrivacyFilter.Clean("Karte läuft", profile, user));
}

public class ObsLogTests
{
    // Wortlaut aus win-dshow und libdshowcapture von OBS 33.0.3
    [Theory]
    [InlineData("DShow: Run failed, device already in use (0x8007001F): A device attached to the system is not functioning.", EngineState.Busy)]
    [InlineData("Karte: Video format match failed", EngineState.FormatFailed)]
    [InlineData("DShow: Could not set video format (0x800700AA): The requested resource is in use.", EngineState.Busy)]
    [InlineData("DShow: Could not set video format (0x80070057): The parameter is incorrect.", EngineState.FormatFailed)]
    [InlineData("DShow: Run failed (0x80004005): Unspecified error", EngineState.Failed)]
    [InlineData("DShow: Run failed (0x800705aa): Insufficient system resources exist to complete the requested service.", EngineState.Busy)]
    [InlineData("DShow: Run failed (0xC00D3704): Hardware MFT failed to start streaming due to lack of hardware resources.", EngineState.Busy)]
    [InlineData("DShow: ConnectFilters: RenderStream failed (0x80070020): The process cannot access the file.", EngineState.Busy)]
    public void Meldungen_der_Karte_werden_erkannt(string line, EngineState expected) => Assert.Equal(expected, ObsLog.Failure(line));

    [Theory]
    [InlineData("")]
    [InlineData("---------------------------------")]
    [InlineData("[DShow Device: 'Karte'] settings updated: \n\tvideo device: Live Gamer\n\tresolution: 1920x1080\n\tflip: 0")]
    [InlineData("Failed to load 'en-US' text for module: 'win-dshow.dll'")]
    [InlineData("Karte: Audio configuration failed, ignoring audio")]
    public void Harmlose_Zeilen_sind_keine_Stoerung_der_Karte(string line) => Assert.Null(ObsLog.Failure(line));
}

public class WatchTests
{
    [Fact]
    public void Bildrate_und_groesste_Luecken()
    {
        var stats = new FrameStats();
        Assert.Null(stats.Last);
        Assert.Equal(0, stats.Fps(5));
        double t = 10;
        for (int i = 0; i < 600; i++) stats.Add(t += 1 / 60.0);
        Assert.Equal(60, stats.Fps(t), 1.5);
        Assert.Equal(16.7, stats.GapP99Ms, 1.0);
        Assert.Equal(0, stats.Fps(t + 30), 0.5); // ohne neue Bilder fällt der Wert
        stats.Reset();
        Assert.Null(stats.Last);
        Assert.Equal(0, stats.GapP99Ms);
    }

    [Fact]
    public void Einzelne_Haenger_zeigen_sich_im_99_Prozent_Wert()
    {
        var stats = new FrameStats();
        double t = 10;
        for (int i = 0; i < 300; i++) stats.Add(t += i % 20 == 0 ? 0.1 : 1 / 60.0);
        Assert.True(stats.GapP99Ms > 90, $"{stats.GapP99Ms}");
    }

    static bool Watch(double seconds, Func<double, bool> silent, Func<double, bool> black)
    {
        var watch = new ProtectionWatch();
        for (double t = 100; t < 100 + seconds; t += 0.25)
            if (watch.Update(t, silent(t - 100))) watch.Checked(t, black(t - 100));
        return watch.MaybeProtected;
    }

    [Fact]
    public void Schwarz_und_still_ergibt_nach_zehn_Sekunden_den_Hinweis()
    {
        Assert.False(Watch(8, _ => true, _ => true));
        Assert.True(Watch(25, _ => true, _ => true));
    }

    [Fact]
    public void Ladebildschirm_oder_stiller_Moment_allein_ergibt_keinen_Hinweis()
    {
        Assert.False(Watch(60, _ => false, _ => true));
        Assert.False(Watch(60, _ => true, _ => false));
        Assert.False(Watch(60, t => t % 8 > 1, _ => true)); // zwischendurch Ton
    }

    [Fact]
    public void Hinweis_verschwindet_wenn_wieder_ein_Bild_da_ist()
        => Assert.False(Watch(60, t => t < 30, t => t < 30));
}
