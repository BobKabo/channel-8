using System.Reflection;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using Channel8.Logic;
using Channel8.Logic.Ui;

namespace Channel8.Ui;

internal sealed partial class SettingsWindow : OverlayWindow
{
    private const string CopyReport = "Bericht kopieren";

    private readonly MainWindow _main;
    private readonly Session _session;
    private bool _refreshing;

    public SettingsWindow(MainWindow main, Session session) : base(main)
    {
        _main = main;
        _session = session;
        InitializeComponent();
        CopyReportButton.Content = CopyReport;
        VersionText.Text = $"Channel 8 · Version {Assembly.GetExecutingAssembly().GetName().Version?.ToString(3)}";
    }

    public void Refresh()
    {
        var (settings, engine) = (_session.Settings, _session.Engine);
        SetChoice(FormatButton, "Format", settings.Mode is { } mode ? Labels.Mode(mode)
            : engine.Status.Mode is { } current ? $"Automatisch ({Labels.ShortMode(current)})" : "Automatisch");
        SetChoice(AudioInputButton, "Toneingang", settings.AudioInputId switch
        {
            null => engine.Status.AudioName is { } name ? $"Passend ({name})" : "Passend zum Bild",
            "" => "Kein Ton",
            var id => NameOf(engine.AudioInputs, id),
        });
        SetChoice(AudioOutputButton, "Tonausgabe", settings.AudioOutputId is { } output ? NameOf(engine.AudioOutputs, output) : "Windows-Standard");
        SetChoice(MonitorButton, "Monitor für das Vollbild", settings.FullscreenMonitor is { } monitor
            ? Monitors.All().Find(m => m.Name == monitor)?.Label ?? "Nicht angeschlossen" : "Wo das Fenster ist");

        Check(settings.Hdr, HdrAuto, HdrOff);
        Check(settings.Scale, ScaleFit, ScaleFill, ScaleOneToOne);
        Check(settings.BlackLevel, BlackAuto, BlackLimited, BlackFull);
        StartFullscreenBox.IsChecked = settings.StartFullscreen;
        StatsBox.IsChecked = _main.StatsVisible;
        _refreshing = true;
        DelaySlider.Value = settings.AudioDelayMs;
        _refreshing = false;
        DelayText.Text = $"{settings.AudioDelayMs} ms";
    }

    public void FocusFirst() => Keyboard.Focus(FormatButton);

    private static string NameOf(IReadOnlyList<AudioDevice> devices, string id) => devices.FirstOrDefault(d => d.Id == id)?.Name ?? "Nicht angeschlossen";

    private static void SetChoice(Button button, string label, string value)
    {
        button.Content = value;
        AutomationProperties.SetName(button, $"{label}: {value}");
    }

    private static void Check(object value, params RadioButton[] buttons)
    {
        foreach (var button in buttons)
        {
            button.IsChecked = button.Tag.Equals(value);
        }
    }

    private static T Chosen<T>(object button) => (T)((RadioButton)button).Tag;

    private void OnClosePanel(object sender, RoutedEventArgs e) => _main.ClosePanel();

    private void OnFormat(object sender, RoutedEventArgs e) => Menus.Open(_main, FormatButton, "FormatMenu", Menus.Modes(_session));

    private void OnAudioInput(object sender, RoutedEventArgs e) => Menus.Open(_main, AudioInputButton, "AudioInputMenu", Menus.AudioInputs(_session));

    private void OnAudioOutput(object sender, RoutedEventArgs e) => Menus.Open(_main, AudioOutputButton, "AudioOutputMenu", Menus.AudioOutputs(_session));

    private void OnMonitor(object sender, RoutedEventArgs e) => Menus.Open(_main, MonitorButton, "MonitorMenu", Menus.FullscreenMonitors(_session));

    private void OnHdr(object sender, RoutedEventArgs e) => _session.Change(_session.Settings with { Hdr = Chosen<HdrMode>(sender) });

    private void OnScale(object sender, RoutedEventArgs e) => _session.Change(_session.Settings with { Scale = Chosen<ScaleMode>(sender) }, apply: false);

    private void OnBlackLevel(object sender, RoutedEventArgs e) => _session.Change(_session.Settings with { BlackLevel = Chosen<BlackLevel>(sender) });

    private void OnDelay(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!_refreshing)
        {
            _session.Change(_session.Settings with { AudioDelayMs = (int)Math.Round(e.NewValue) });
        }
    }

    private void OnStartFullscreen(object sender, RoutedEventArgs e) =>
        _session.Change(_session.Settings with { StartFullscreen = StartFullscreenBox.IsChecked == true }, apply: false);

    private void OnStats(object sender, RoutedEventArgs e) => _main.ToggleStats();

    private async void OnCopyReport(object sender, RoutedEventArgs e)
    {
        CopyReportButton.Content = _main.CopyReport() ? "Kopiert" : "Ging nicht, nochmal versuchen";
        await Task.Delay(TimeSpan.FromSeconds(2));
        CopyReportButton.Content = CopyReport;
    }
}
