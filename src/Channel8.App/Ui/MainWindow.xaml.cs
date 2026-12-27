using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using Channel8.Logic;
using Channel8.Logic.Ui;
using Channel8.Theme;
using static Channel8.Logic.Ui.Translation;

namespace Channel8.Ui;

/// <summary>Das Fenster mit dem Bild. Steuert alle kleinen Fenster darüber. Rahmen und Vollbild: MainWindow.Frame.cs.</summary>
internal sealed partial class MainWindow : Window
{
    private const double TitleHeight = 40;
    private const double BarHeight = 64;
    private const double PanelWidth = 380;

    private static readonly TimeSpan KeyboardRest = TimeSpan.FromSeconds(10);

    private readonly Session _session;
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly BarVisibility _visibility = new();
    private readonly WheelSteps _wheel = new();
    private readonly DispatcherTimer _tick = new() { Interval = TimeSpan.FromMilliseconds(100) };
    private readonly DispatcherTimer _stats = new() { Interval = TimeSpan.FromMilliseconds(500) };
    private readonly Backdrop _backdrop;
    private Overlays? _overlays;
    private EngineStatus? _shownStatus;
    private AppLanguage _shownLanguage;
    private StateAction _stateAction;
    private TimeSpan _lastKey;

    private sealed record Overlays(TitleWindow Title, BarWindow Bar, SettingsWindow Settings, NoteWindow Volume, NoteWindow Stats, NoteWindow Hint, NoteWindow Protected)
    {
        public IEnumerable<NoteWindow> Notes => [Volume, Stats, Hint, Protected];
    }

    public MainWindow(Session session, Updater updater)
    {
        _session = session;
        Updater = updater;
        InitializeComponent();
        _backdrop = new(StateView, Panel.BackgroundProperty, "StateBackdrop", covered: false);
        Picture.IsEdge = (x, y) => EdgeAt(x, y) != Native.HTNOWHERE;
        Picture.PointerMoved += OnPointerMoved;
        Picture.Pressed += FocusPicture;
        Picture.DoublePressed += ToggleFullscreen;
        Picture.Wheel += HandleWheel;
        _tick.Tick += (_, _) => OnTick();
        _stats.Tick += (_, _) => ShowStats();
        _displayChanged.Tick += (_, _) => OnDisplayChanged();
        Loaded += (_, _) => Begin();
    }

    public bool IsClosing { get; private set; }

    public Updater Updater { get; }

    public bool StatsVisible => _overlays?.Stats.IsOpen == true;

    private TimeSpan Now => _clock.Elapsed;

    /// <summary>Für den zweiten Programmstart.</summary>
    public void BringToFront()
    {
        if (Native.IsIconic(_handle))
        {
            Native.ShowWindow(_handle, Native.SW_RESTORE);
        }

        Activate();
    }

    public void HandleWheel(int delta, bool fine)
    {
        var steps = _wheel.Add(delta);
        if (steps != 0)
        {
            ChangeVolume(steps, fine);
        }
    }

    /// <summary>Tasten aus allen Fenstern, soweit das Bedienelement mit dem Fokus sie nicht selbst braucht.</summary>
    public void HandleKey(KeyEventArgs e)
    {
        if (_overlays is not { } o || (Keyboard.Modifiers & (ModifierKeys.Alt | ModifierKeys.Windows)) != 0)
        {
            return;
        }

        if (o.Bar.IsKeyboardFocusWithin || o.Title.IsKeyboardFocusWithin || o.Settings.IsKeyboardFocusWithin)
        {
            HoldForKeyboard();
        }

        var control = Keyboard.Modifiers.HasFlag(ModifierKeys.Control);
        if (Keyboard.FocusedElement is TextBox && !control && e.Key is >= Key.A and <= Key.Z)
        {
            return; // Im Farbcode sind F, M und Q Buchstaben
        }

        e.Handled = true;
        switch (e.Key)
        {
            case Key.Up or Key.Down when !o.Settings.IsKeyboardFocusWithin:
                ChangeVolume(e.Key == Key.Up ? 1 : -1, control);
                break;
            case Key.F11 or Key.F when !control:
                Once(ToggleFullscreen);
                break;
            case Key.Escape:
                Once(OnEscape);
                break;
            case Key.M when !control:
                Once(() => ToggleMuted(note: true));
                break;
            case Key.Q when !control:
                Once(OpenSourceMenu);
                break;
            case Key.OemComma when control:
                Once(TogglePanel);
                break;
            case Key.F3:
                Once(ToggleStats);
                break;
            case Key.F5:
                Once(_session.Engine.Retry);
                break;
            default:
                e.Handled = false;
                break;
        }

        void Once(Action action)
        {
            if (!e.IsRepeat)
            {
                action();
            }
        }
    }

    public void ToggleMuted(bool note)
    {
        _session.Change(_session.Settings with { Muted = !_session.Settings.Muted });
        if (note)
        {
            ShowVolume();
        }
    }

    public void SetMenuOpen(bool open)
    {
        _visibility.SetHold(BarHold.Menu, open, Now);
        UpdateChrome();
    }

    public void TogglePanel()
    {
        if (_overlays is not { } o)
        {
            return;
        }

        if (o.Settings.IsVisible)
        {
            ClosePanel();
            return;
        }

        var byKeyboard = LastInput.IsKeyboard;
        _visibility.SetHold(BarHold.Panel, true, Now);
        o.Settings.Refresh();
        UpdateChrome();
        if (byKeyboard)
        {
            HoldForKeyboard();
            o.Settings.FocusFirst();
        }
    }

    public void ClosePanel()
    {
        if (_overlays is not { } o)
        {
            return;
        }

        var byKeyboard = o.Settings.IsKeyboardFocusWithin && LastInput.IsKeyboard;
        _visibility.SetHold(BarHold.Panel, false, Now);
        UpdateChrome();
        if (byKeyboard)
        {
            o.Bar.FocusSettings();
        }
        else
        {
            FocusPicture();
        }
    }

    public void ToggleStats()
    {
        if (_overlays is not { } o)
        {
            return;
        }

        if (o.Stats.IsOpen)
        {
            _stats.Stop();
            o.Stats.Dismiss();
        }
        else
        {
            _stats.Start();
            ShowStats();
        }

        o.Settings.Refresh();
    }

    public bool CopyReport()
    {
        try
        {
            Clipboard.SetDataObject(_session.Engine.BuildReport(), copy: true);
            return true;
        }
        catch (ExternalException ex)
        {
            Log.Write($"Zwischenablage belegt: {ex.Message}");
            return false;
        }
    }

    protected override void OnStateChanged(EventArgs e)
    {
        base.OnStateChanged(e);
        Refresh();

        // Windows blendet die Leisten beim Wiederherstellen von selbst ein, auch wenn sie vorher ausgeblendet waren
        UpdateChrome();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        OnPointerMoved();
    }

    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        base.OnMouseWheel(e);
        HandleWheel(e.Delta, Keyboard.Modifiers.HasFlag(ModifierKeys.Control));
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Key == Key.Tab)
        {
            e.Handled = true;
            FocusNext(forward: !Keyboard.Modifiers.HasFlag(ModifierKeys.Shift));
            return;
        }

        HandleKey(e);
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        if (IsClosing)
        {
            return;
        }

        IsClosing = true;
        _session.Changed -= Refresh;
        _tick.Stop();
        _stats.Stop();
        _displayChanged.Stop();
        Picture.PictureResized -= _session.Engine.Resize;
        RememberPlace();

        // Der Kern braucht das Bildfenster noch beim Aufräumen, das kann einen Moment dauern
        Native.ShowWindow(_handle, 0);
        _session.Dispose();
    }

    private void Begin()
    {
        _overlays = new(new(this), new(this, _session), new(this, _session),
            new(this, "VolumeNote", T("Lautstärke", "Volume"), NotePlace.Bottom), new(this, "StatsNote", T("Messwerte", "Statistics"), NotePlace.BottomLeft, "StatsFont"),
            new(this, "HintNote", T("Hinweis", "Hint"), NotePlace.Top), new(this, "ProtectedNote", T("Hinweis zum schwarzen Bild", "About the black picture"), NotePlace.Top));
        FocusPicture();

        Picture.SetPicture(_session.Settings.Scale, null);
        var (width, height) = Picture.PictureSize;
        _session.Engine.Attach(Picture.Picture, width, height);
        Picture.PictureResized += _session.Engine.Resize;
        ReportMonitor(always: true);
        _session.Engine.Start(_session.Settings);

        _visibility.Show(Now);
        _session.Changed += Refresh;
        Updater.Changed += Refresh;
        Refresh();
        if (_session.Settings.StartFullscreen)
        {
            ToggleFullscreen();
        }
    }

    private void Refresh()
    {
        if (_overlays is not { } o)
        {
            return;
        }

        var status = _session.Engine.Status;
        Picture.SetPicture(_session.Settings.Scale, status.Mode);
        if (status != _shownStatus || Current != _shownLanguage)
        {
            (_shownStatus, _shownLanguage) = (status, Current);
            ShowState(status, o);
        }

        o.Title.Refresh(status.DeviceName);
        o.Bar.Refresh();
        if (o.Settings.IsVisible)
        {
            o.Settings.Refresh();
        }

        UpdateChrome();
    }

    private void ShowState(EngineStatus status, Overlays o)
    {
        var view = StateTexts.For(status, status.State == EngineState.Busy && Process.GetProcessesByName("obs64").Length > 0);
        Picture.Visibility = view is null ? Visibility.Visible : Visibility.Hidden;
        StateView.Visibility = view is null ? Visibility.Collapsed : Visibility.Visible;
        if (view is not null)
        {
            StateTitle.Caption = view.Title;
            StateText.Text = view.Text;
            StateButton.Content = view.Button;
            StateButton.Visibility = view.Button is null ? Visibility.Collapsed : Visibility.Visible;
            StateReportButton.Visibility = status.State == EngineState.Failed ? Visibility.Visible : Visibility.Collapsed;
            StateButtons.Visibility = view.Button is null && status.State != EngineState.Failed ? Visibility.Collapsed : Visibility.Visible;
            _stateAction = view.Action;
            UIElementAutomationPeer.FromElement(StateTitle)?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
        }

        var playing = status.State == EngineState.Running;

        // Kurze Übergänge sollen die Leiste nicht aufblitzen lassen
        _visibility.SetHold(BarHold.NoPicture, !playing && status.State is not (EngineState.Searching or EngineState.Starting), Now);

        if (playing && !status.MaybeProtected && !_session.Settings.HintShown)
        {
            _session.Change(_session.Settings with { HintShown = true }, apply: false);
            o.Hint.Open(T("Maus bewegen: Leiste · Mausrad: Ton · F11: Vollbild", "Move mouse: bar · Mouse wheel: volume · F11: fullscreen"), NoteArea(), TimeSpan.FromSeconds(5));
        }

        if (playing && status.MaybeProtected)
        {
            o.Protected.Open(T("Schon länger schwarz und still. Manche Apps sperren die Aufnahme, Spiele meist nicht.",
                "Black and silent for a while. Some apps block capturing, games usually do not."), NoteArea());
        }
        else if (o.Protected.IsOpen)
        {
            o.Protected.Dismiss();
        }
    }

    private void ChangeVolume(int steps, bool fine)
    {
        var settings = _session.Settings;
        _session.Change(settings with { Volume = Volume.Change(settings.Volume, steps, fine), Muted = false });
        ShowVolume();
    }

    private void ShowVolume() => _overlays?.Volume.Open(
        _session.Settings.Muted ? T("Ton stumm", "Sound muted") : $"{T("Ton", "Sound")} {Labels.Percent(_session.Settings.Volume)}", NoteArea(), TimeSpan.FromSeconds(1));

    private void ShowStats()
    {
        var s = _session.Engine.GetStats();
        _overlays?.Stats.Open(string.Create(Culture, $"""
            {T("Bilder von der Karte", "Frames from the card"),-20}  {s.FramesPerSecond:0.0} fps
            {T("Bilder gezeichnet", "Frames drawn"),-20}  {s.RenderFps:0.0} fps
            {T("Zu spät", "Late"),-20}  {s.LaggedFrames}
            {T("Bildabstand (99 %)", "Frame gap (99%)"),-20}  {s.FrameGapP99Ms:0.0} ms
            {T("Tonpuffer", "Sound buffer"),-20}  {s.AudioBufferMs:0} ms
            {T("Ton-Drift", "Sound drift"),-20}  {s.AudioDriftPpm:+0;-0;0} ppm
            {T("Tonaussetzer", "Sound dropouts"),-20}  {s.AudioDropouts}
            {T("Neu verbunden", "Reconnects"),-20}  {s.Reconnects}
            """), NoteArea());
    }

    private void OnPointerMoved()
    {
        Native.GetCursorPos(out var point);
        if (_visibility.MouseMoved(point.X, point.Y, Now))
        {
            UpdateChrome();
        }
    }

    private void OnTick()
    {
        if (_overlays is not { } o)
        {
            return;
        }

        _visibility.SetHold(BarHold.PointerOnBar, o.Title.IsMouseOver || o.Bar.IsMouseOver || o.Settings.IsMouseOver, Now);
        if (Now - _lastKey > KeyboardRest)
        {
            _visibility.SetHold(BarHold.Keyboard, false, Now);
        }

        if (_visibility.Tick(Now))
        {
            UpdateChrome();
        }
    }

    /// <summary>Bringt Fenster und Mauszeiger auf den Stand von <see cref="_visibility"/>.</summary>
    private void UpdateChrome()
    {
        if (_overlays is not { } o)
        {
            return;
        }

        var visible = _visibility.Visible;
        Picture.PointerHidden = !visible;
        Cursor = visible ? null : Cursors.None;
        LayOutOverlays();
        if (visible)
        {
            _tick.Start();
            return;
        }

        _tick.Stop();
        if (o.Bar.IsKeyboardFocusWithin || o.Title.IsKeyboardFocusWithin)
        {
            FocusPicture();
        }
    }

    private void LayOutOverlays()
    {
        if (_overlays is not { } o || IsClosing || Native.IsIconic(_handle))
        {
            return;
        }

        var (area, scale) = (Native.ClientRect(_handle), Native.Scale(_handle));
        var (title, bar) = ((int)(TitleHeight * scale), (int)(BarHeight * scale));
        _backdrop.Show(new(0, 0, area.Width / scale, area.Height / scale));
        if (_visibility.Visible)
        {
            o.Title.ShowAt(area with { Height = title }, area, scale);
            o.Bar.ShowAt(area with { Y = area.Bottom - bar, Height = bar }, area, scale);
        }
        else
        {
            o.Title.Hide();
            o.Bar.Hide();
        }

        var panel = _visibility.Hold.HasFlag(BarHold.Panel);
        o.Bar.ShowPanelOpen(panel);
        if (panel)
        {
            var width = Math.Min(area.Width, (int)(PanelWidth * scale));
            o.Settings.ShowAt(new(area.Right - width, area.Y + title, width, Math.Max(1, area.Height - title - bar)), area, scale);
        }
        else
        {
            o.Settings.Hide();
        }

        foreach (var note in o.Notes)
        {
            note.LayOut(NoteArea());
        }
    }

    /// <summary>Zwischen Titelzeile und Leiste, auch wenn beide gerade weg sind: Sonst springen die Anzeigen.</summary>
    private PixelRect NoteArea()
    {
        var (area, scale) = (Native.ClientRect(_handle), Native.Scale(_handle));
        var panel = _visibility.Hold.HasFlag(BarHold.Panel) ? (int)(PanelWidth * scale) : 0;
        return new(area.X, area.Y + (int)(TitleHeight * scale), area.Width - panel, area.Height - (int)((TitleHeight + BarHeight) * scale));
    }

    private void OnEscape()
    {
        if (_overlays?.Settings.IsVisible == true)
        {
            ClosePanel();
        }
        else if (IsFullscreen)
        {
            ToggleFullscreen();
        }
        else
        {
            FocusPicture();
        }
    }

    private void OpenSourceMenu()
    {
        _visibility.Show(Now);
        UpdateChrome();
        _overlays?.Bar.OpenSourceMenu();
    }

    private void HoldForKeyboard()
    {
        _lastKey = Now;
        _visibility.SetHold(BarHold.Keyboard, true, Now);
    }

    private void FocusPicture()
    {
        _visibility.SetHold(BarHold.Keyboard, false, Now);
        Keyboard.Focus(Root);
    }

    /// <summary>Tab geht erst durch die Knöpfe im Zustand, dann in die Leiste.</summary>
    private void FocusNext(bool forward)
    {
        List<Button> buttons = [.. StateButtons.Children.OfType<Button>().Where(b => b.IsVisible)];
        var next = buttons.FindIndex(b => b.IsKeyboardFocused) + (forward ? 1 : -1);
        if (next >= 0 && next < buttons.Count)
        {
            Keyboard.Focus(buttons[next]);
            return;
        }

        HoldForKeyboard();
        UpdateChrome();
        _overlays?.Bar.FocusFirst();
    }

    private void OnStateButton(object sender, RoutedEventArgs e)
    {
        if (_stateAction == StateAction.OpenPrivacySettings)
        {
            Process.Start(new ProcessStartInfo("ms-settings:privacy-webcam") { UseShellExecute = true })?.Dispose();
            return;
        }

        if (_stateAction == StateAction.AutomaticMode)
        {
            _session.Change(_session.Settings with { Mode = null });
        }

        _session.Engine.Retry();
    }

    private async void OnStateReport(object sender, RoutedEventArgs e)
    {
        StateReportButton.Content = CopyReport() ? T("Kopiert", "Copied") : T("Ging nicht, nochmal versuchen", "Did not work, try again");
        await Task.Delay(TimeSpan.FromSeconds(2));
        TrExtension.Set(StateReportButton, ContentProperty, "Bericht kopieren", "Copy report");
    }
}
