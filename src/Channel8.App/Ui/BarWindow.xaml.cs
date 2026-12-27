using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Channel8.Logic;
using Channel8.Logic.Ui;
using static Channel8.Logic.Ui.Translation;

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

        SourceText.Text = status.DeviceName ?? settings.VideoDeviceName ?? T("Quelle wählen", "Choose source");
        AutomationProperties.SetName(SourceButton, $"{T("Quelle", "Source")}: {SourceText.Text}");
        FormatText.Text = !running || status.Mode is not { } mode ? ""
            : Labels.ShortMode(mode) + (status.AudioRunning ? "" : T(" · kein Ton", " · no sound"));

        HdrBadge.Visibility = running && status.HdrInput ? Visibility.Visible : Visibility.Collapsed;
        HdrBadge.ToolTip = status.HdrOutput ? T("HDR ist an", "HDR is on")
            : T("Die Konsole schickt HDR, dein Monitor zeigt es ohne HDR", "The console is sending HDR, but your monitor is showing it without HDR");
        var hdrColor = status.HdrOutput ? "SignalBright" : "Muted";
        HdrText.SetResourceReference(TextBlock.ForegroundProperty, hdrColor);
        HdrBadge.SetResourceReference(Border.BorderBrushProperty, hdrColor);

        _refreshing = true;
        VolumeSlider.Value = settings.Volume;
        _refreshing = false;
        VolumeSlider.Opacity = settings.Muted ? 0.4 : 1;
        VolumeText.Text = settings.Muted ? T("stumm", "muted") : Labels.Percent(settings.Volume);
        MuteIcon.Data = Shape(settings.Muted || settings.Volume == 0 ? "IconMuted" : "IconSound");
        SetLabel(MuteButton, settings.Muted ? T("Ton an", "Unmute") : T("Stumm", "Mute"), "M");

        var updater = _main.Updater;
        UpdateButton.Visibility = updater.Available is null ? Visibility.Collapsed : Visibility.Visible;
        UpdateButton.IsEnabled = updater.Percent is null;
        UpdateButton.Content = updater.Percent is { } percent ? $"{T("Lädt", "Downloading")} {Labels.Percent(percent)}" : updater.Failed ? T("Nochmal versuchen", "Try again") : "Update";
        UpdateButton.ToolTip = updater.Failed ? T("Das Update ging nicht. Ist das Internet da?", "Update failed. Are you online?")
            : T($"Version {updater.Available?.Version} ist da. Channel 8 startet dafür kurz neu.", $"Version {updater.Available?.Version} is available. Channel 8 will restart to install it.");

        FullscreenIcon.Data = Shape(_main.IsFullscreen ? "IconWindowed" : "IconFullscreen");
        SetLabel(FullscreenButton, _main.IsFullscreen ? T("Vollbild verlassen", "Exit fullscreen") : T("Vollbild", "Fullscreen"), "F11");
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
