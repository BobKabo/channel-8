using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Channel8.Logic;
using Channel8.Logic.Ui;

namespace Channel8.Ui;

internal sealed partial class BarWindow : OverlayWindow
{
    private readonly MainWindow _main;
    private readonly Session _session;
    private bool _refreshing;

    public BarWindow(MainWindow main, Session session) : base(main)
    {
        _main = main;
        _session = session;
        InitializeComponent();
    }

    public void Refresh()
    {
        var (settings, status) = (_session.Settings, _session.Engine.Status);
        var running = status.State == EngineState.Running;

        SourceText.Text = status.DeviceName ?? settings.VideoDeviceName ?? "Quelle wählen";
        AutomationProperties.SetName(SourceButton, $"Quelle: {SourceText.Text}");
        FormatText.Text = !running || status.Mode is not { } mode ? ""
            : Labels.ShortMode(mode) + (status.AudioRunning ? "" : " · kein Ton");

        HdrBadge.Visibility = running && status.HdrInput ? Visibility.Visible : Visibility.Collapsed;
        HdrBadge.ToolTip = status.HdrOutput ? "HDR ist an" : "Die Konsole schickt HDR, dein Monitor zeigt es ohne HDR";
        var hdrColor = status.HdrOutput ? "SignalBright" : "Muted";
        HdrText.SetResourceReference(TextBlock.ForegroundProperty, hdrColor);
        HdrBadge.SetResourceReference(Border.BorderBrushProperty, hdrColor);

        _refreshing = true;
        VolumeSlider.Value = settings.Volume;
        _refreshing = false;
        VolumeSlider.Opacity = settings.Muted ? 0.4 : 1;
        VolumeText.Text = settings.Muted ? "stumm" : $"{settings.Volume} %";
        MuteIcon.Data = Shape(settings.Muted || settings.Volume == 0 ? "IconMuted" : "IconSound");
        SetLabel(MuteButton, settings.Muted ? "Ton an" : "Stumm", "M");

        var updater = _main.Updater;
        UpdateButton.Visibility = updater.Available is null ? Visibility.Collapsed : Visibility.Visible;
        UpdateButton.IsEnabled = updater.Percent is null;
        UpdateButton.Content = updater.Percent is { } percent ? $"Lädt {percent} %" : updater.Failed ? "Nochmal versuchen" : "Update";
        UpdateButton.ToolTip = updater.Failed ? "Das Update ging nicht. Ist das Internet da?"
            : $"Version {updater.Available?.Version} ist da. Channel 8 startet dafür kurz neu.";

        FullscreenIcon.Data = Shape(_main.IsFullscreen ? "IconWindowed" : "IconFullscreen");
        SetLabel(FullscreenButton, _main.IsFullscreen ? "Vollbild verlassen" : "Vollbild", "F11");
    }

    public void OpenSourceMenu() => Menus.Open(_main, SourceButton, "SourceMenu", Menus.Sources(_session), PlacementMode.Top);

    /// <summary>Hebt den Knopf hervor, solange die Einstellungen offen sind.</summary>
    public void ShowPanelOpen(bool open)
    {
        if (open)
        {
            SettingsButton.SetResourceReference(BackgroundProperty, "OpenFace");
            SettingsButton.SetResourceReference(BorderBrushProperty, "OpenEdge");
        }
        else
        {
            SettingsButton.ClearValue(BackgroundProperty);
            SettingsButton.ClearValue(BorderBrushProperty);
        }
    }

    public void FocusFirst() => Keyboard.Focus(SourceButton);

    public void FocusSettings() => Keyboard.Focus(SettingsButton);

    private Geometry Shape(string key) => (Geometry)FindResource(key);

    private static void SetLabel(FrameworkElement button, string name, string key)
    {
        AutomationProperties.SetName(button, name);
        button.ToolTip = $"{name} ({key})";
    }

    private void OnSource(object sender, RoutedEventArgs e) => OpenSourceMenu();

    private void OnMute(object sender, RoutedEventArgs e) => _main.ToggleMuted(note: false);

    private void OnVolume(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!_refreshing)
        {
            _session.Change(_session.Settings with { Volume = (int)Math.Round(e.NewValue), Muted = false });
        }
    }

    private void OnSettings(object sender, RoutedEventArgs e) => _main.TogglePanel();

    private async void OnUpdate(object sender, RoutedEventArgs e)
    {
        if (await _main.Updater.InstallAsync())
        {
            _main.Close();
        }
    }

    private void OnFullscreen(object sender, RoutedEventArgs e) => _main.ToggleFullscreen();
}
