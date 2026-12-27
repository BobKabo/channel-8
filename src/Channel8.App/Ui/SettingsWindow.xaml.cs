using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using Channel8.Logic;
using Channel8.Logic.Ui;
using Channel8.Theme;
using static Channel8.Logic.Ui.Translation;

namespace Channel8.Ui;

internal sealed partial class SettingsWindow : OverlayWindow
{
    private readonly MainWindow _main;
    private readonly Session _session;
    private bool _refreshing;

    public SettingsWindow(MainWindow main, Session session) : base(main)
    {
        _main = main;
        _session = session;
        InitializeComponent();
        ClippyPanel.Attach(session);
        VersionText.Text = $"Channel 8 · Version {Updater.Current}";
    }

    public void Refresh()
    {
        var (settings, engine) = (_session.Settings, _session.Engine);
        SetChoice(FormatButton, "Format", settings.Mode is { } mode ? Labels.Mode(mode)
            : engine.Status.Mode is { } current ? T("Automatisch", "Automatic") + $" ({Labels.ShortMode(current)})" : T("Automatisch", "Automatic"));
        SetChoice(AudioInputButton, T("Toneingang", "Sound input"), settings.AudioInputId switch
        {
            null => engine.Status.AudioName is { } name ? $"{T("Passend", "Matching")} ({name})" : T("Passend zum Bild", "Match the picture"),
            "" => T("Kein Ton", "No sound"),
            var id => NameOf(engine.AudioInputs, id),
        });
        SetChoice(AudioOutputButton, T("Tonausgabe", "Sound output"), settings.AudioOutputId is { } output ? NameOf(engine.AudioOutputs, output) : T("Windows-Standard", "Windows default"));
        SetChoice(MonitorButton, T("Monitor für das Vollbild", "Monitor for fullscreen"), settings.FullscreenMonitor is { } monitor
            ? Monitors.All().Find(m => m.Name == monitor)?.Label ?? T("Nicht angeschlossen", "Not connected") : T("Wo das Fenster ist", "Where the window is"));

        _refreshing = true;
        Check(settings.Hdr, HdrOff, HdrOn);
        Check(settings.Scale, ScaleFit, ScaleFill, ScaleOneToOne);
        Check(settings.BlackLevel, BlackAuto, BlackLimited, BlackFull);
        Check(Current, LanguageGerman, LanguageEnglish);
        Check(settings.Design, DesignEyt, DesignClippy);
        StartFullscreenBox.IsChecked = settings.StartFullscreen;
        StatsBox.IsChecked = _main.StatsVisible;
        DelaySlider.Value = settings.AudioDelayMs;
        _refreshing = false;
        DelayText.Text = $"{settings.AudioDelayMs} ms";
        ClippyPanel.Refresh();
        ClippyPanel.Visibility = settings.Design == Design.Clippy ? Visibility.Visible : Visibility.Collapsed;
    }

    protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.Property != IsVisibleProperty || !IsInitialized)
        {
            return;
        }

        if (!IsVisible)
        {
            ClippyPanel.CloseWheels();
        }
        else if (_session.Settings.Design == Design.Clippy)
        {
            Motion.SlideIn(Cards.Children.Cast<UIElement>());
        }
    }

    public void FocusFirst() => Keyboard.Focus(FormatButton);

    private static string NameOf(IReadOnlyList<AudioDevice> devices, string id) => devices.FirstOrDefault(d => d.Id == id)?.Name ?? T("Nicht angeschlossen", "Not connected");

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

    /// <summary>Beim Durchgehen mit Tab etwas weiter rollen, sonst schneidet die Kante den Fokus-Rahmen und die Beschriftung ab.</summary>
    private void OnBringIntoView(object sender, RequestBringIntoViewEventArgs e)
    {
        if (LastInput.IsKeyboard && e.TargetRect.IsEmpty && e.TargetObject is FrameworkElement element)
        {
            e.Handled = true;
            element.BringIntoView(new Rect(0, -32, element.ActualWidth, element.ActualHeight + 44));
        }
    }

    private void OnClosePanel(object sender, RoutedEventArgs e) => _main.ClosePanel();

    private void OnFormat(object sender, RoutedEventArgs e) => Menus.Open(_main, FormatButton, "FormatMenu", Menus.Modes(_session));

    private void OnAudioInput(object sender, RoutedEventArgs e) => Menus.Open(_main, AudioInputButton, "AudioInputMenu", Menus.AudioInputs(_session));

    private void OnAudioOutput(object sender, RoutedEventArgs e) => Menus.Open(_main, AudioOutputButton, "AudioOutputMenu", Menus.AudioOutputs(_session));

    private void OnMonitor(object sender, RoutedEventArgs e) => Menus.Open(_main, MonitorButton, "MonitorMenu", Menus.FullscreenMonitors(_session));

    private void OnHdr(object sender, RoutedEventArgs e) => Change(_session.Settings with { Hdr = Chosen<HdrMode>(sender), Mode = null });

    private void OnScale(object sender, RoutedEventArgs e) => Change(_session.Settings with { Scale = Chosen<ScaleMode>(sender) }, apply: false);

    private void OnBlackLevel(object sender, RoutedEventArgs e) => Change(_session.Settings with { BlackLevel = Chosen<BlackLevel>(sender) });

    private void OnDesign(object sender, RoutedEventArgs e) => Change(_session.Settings with { Design = Chosen<Design>(sender) }, apply: false);

    private void OnLanguage(object sender, RoutedEventArgs e) => Change(_session.Settings with { Language = Chosen<AppLanguage>(sender) }, apply: false);

    private void OnDelay(object sender, RoutedPropertyChangedEventArgs<double> e) =>
        Change(_session.Settings with { AudioDelayMs = (int)Math.Round(e.NewValue) });

    private void OnStartFullscreen(object sender, RoutedEventArgs e) =>
        Change(_session.Settings with { StartFullscreen = StartFullscreenBox.IsChecked == true }, apply: false);

    private void OnStats(object sender, RoutedEventArgs e)
    {
        if (!_refreshing)
        {
            _main.ToggleStats();
        }
    }

    /// <summary>Beim Auffrischen melden sich die Bedienelemente auch, dann hat aber niemand etwas geändert.</summary>
    private void Change(AppSettings settings, bool apply = true)
    {
        if (!_refreshing && IsInitialized)
        {
            _session.Change(settings, apply);
        }
    }

    private async void OnCopyReport(object sender, RoutedEventArgs e)
    {
        CopyReportButton.Content = _main.CopyReport() ? T("Kopiert", "Copied") : T("Ging nicht, nochmal versuchen", "Did not work, try again");
        await Task.Delay(TimeSpan.FromSeconds(2));
        TrExtension.Set(CopyReportButton, ContentProperty, "Bericht kopieren", "Copy report");
    }
}
