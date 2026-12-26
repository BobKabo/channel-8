using System.Globalization;
using System.Windows;
using System.Windows.Threading;
using Channel8.Logic;
using Channel8.Logic.Ui;
using Channel8.Theme;
using Channel8.Ui;

namespace Channel8;

internal sealed partial class App : Application
{
    private const string InstanceName = @"Local\Channel8Eyt";

    private Mutex? _instance;
    private EventWaitHandle? _showEvent;
    private Session? _session;
    private bool _crashed;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        _instance = new Mutex(true, InstanceName, out var first);
        _showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, InstanceName + "Zeigen");
        if (!first)
        {
            // Sonst darf sich das andere Fenster nicht nach vorne holen
            Native.AllowSetForegroundWindow(-1);
            _showEvent.Set();
            if (!EndsSoon(_instance))
            {
                Shutdown();
                return;
            }
        }

        CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.DefaultThreadCurrentCulture = CultureInfo.GetCultureInfo("de-DE");
        DispatcherUnhandledException += OnUnhandled;
        AppDomain.CurrentDomain.UnhandledException += (_, a) => Log.Write($"Absturz: {a.ExceptionObject}");
        TaskScheduler.UnobservedTaskException += (_, a) => Log.Write($"Fehler im Hintergrund: {a.Exception}");

        LastInput.Watch();

        var demo = DemoOptions.Parse(e.Args);
        _session = new Session(CreateEngine(demo), new SettingsStore(Path.Combine(Log.DataFolder, demo.Enabled ? "einstellungen-demo.json" : "einstellungen.json")));
        Designs.Apply(_session.Settings.Design);
        _session.Changed += () => Designs.Apply(_session.Settings.Design);
        var updater = new Updater();
        if (!demo.Enabled)
        {
            _ = updater.CheckAsync();
        }
        else if (demo.Update)
        {
            updater.Pretend(new(new(9, 9, 9), new("https://example.com"), "", new("https://example.com")));
        }

        var window = new MainWindow(_session, updater);
        MainWindow = window;
        ThreadPool.RegisterWaitForSingleObject(_showEvent, (_, _) => Dispatcher.BeginInvoke(window.BringToFront), null, -1, false);
        SessionEnding += (_, _) => window.Close();
        window.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _session?.Dispose();
        base.OnExit(e);
    }

    /// <summary>Wer zumacht und gleich wieder öffnet, trifft noch auf das alte Programm, das gerade aufräumt.</summary>
    private static bool EndsSoon(Mutex instance)
    {
        try
        {
            return instance.WaitOne(TimeSpan.FromSeconds(5));
        }
        catch (AbandonedMutexException)
        {
            return true;
        }
    }

    /// <summary>Die einzige Stelle, an der die Oberfläche den echten Kern kennt.</summary>
    private static ICaptureEngine CreateEngine(DemoOptions demo) => demo.Enabled ? new DemoEngine(demo) : new Engine.CaptureEngine();

    private void OnUnhandled(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        Log.Write($"Absturz: {e.Exception}");
        e.Handled = true;
        if (_crashed)
        {
            return; // Die Meldung steht schon, Zeitgeber laufen dahinter weiter
        }

        _crashed = true;
        MessageBox.Show($"Channel 8 muss leider schließen. Starte es einfach neu.\n\nWas passiert ist, steht hier:\n{Log.FilePath}",
            "Channel 8", MessageBoxButton.OK, MessageBoxImage.Error);
        Shutdown(1);
    }
}
