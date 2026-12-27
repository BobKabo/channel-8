using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using Channel8.Logic;
using Channel8.Logic.Ui;
using static Channel8.Logic.Ui.Translation;

namespace Channel8.Ui;

/// <summary>Die Auswahllisten von Leiste und Einstellungstafel.</summary>
internal static class Menus
{
    public static void Open(MainWindow main, UIElement target, string id, IEnumerable<MenuItem> items,
        PlacementMode placement = PlacementMode.Bottom)
    {
        var menu = new ContextMenu { ItemsSource = items.ToList(), PlacementTarget = target, Placement = placement };
        AutomationProperties.SetAutomationId(menu, id);
        menu.Closed += (_, _) => main.SetMenuOpen(false);
        main.SetMenuOpen(true);
        menu.IsOpen = true;
    }

    public static IEnumerable<MenuItem> Sources(Session session)
    {
        var settings = session.Settings;
        var devices = session.Engine.VideoDevices;
        yield return Head(T("BILD", "PICTURE"));
        yield return Item("Video_Auto", T("Automatisch", "Automatic"), settings.VideoDeviceId is null, () => ChooseVideo(session, null));
        foreach (var item in Videos(session, captureCard: true))
        {
            yield return item;
        }

        if (settings.VideoDeviceId is not null && devices.All(d => d.Id != settings.VideoDeviceId))
        {
            yield return new MenuItem { Header = $"{settings.VideoDeviceName ?? T("Gewählte Karte", "Chosen card")} {T("(nicht angesteckt)", "(not plugged in)")}", IsChecked = true, IsEnabled = false };
        }

        yield return Head(T("TON", "SOUND"));
        foreach (var item in AudioInputs(session))
        {
            yield return item;
        }

        if (devices.Any(d => !d.IsCaptureCard))
        {
            yield return Head(T("WEITERE GERÄTE", "OTHER DEVICES"));
            foreach (var item in Videos(session, captureCard: false))
            {
                yield return item;
            }
        }

        yield return Head(T("NICHT DABEI?", "NOT LISTED?"));
        yield return Item("SearchAgain", T("Neu suchen", "Search again"), false, session.Engine.Retry);
    }

    public static IEnumerable<MenuItem> AudioInputs(Session session)
    {
        var chosen = session.Settings.AudioInputId;
        yield return Item("Audio_Match", T("Passend zum Bild", "Match the picture"), chosen is null, () => Choose(null));
        yield return Item("Audio_None", T("Kein Ton", "No sound"), chosen is "", () => Choose(""));
        foreach (var (index, device) in session.Engine.AudioInputs.Index())
        {
            yield return Item($"Audio_{index}", device.Name, chosen == device.Id, () => Choose(device.Id));
        }

        void Choose(string? id) => session.Change(session.Settings with { AudioInputId = id });
    }

    public static IEnumerable<MenuItem> AudioOutputs(Session session)
    {
        var chosen = session.Settings.AudioOutputId;
        yield return Item("Output_Default", T("Windows-Standard", "Windows default"), chosen is null, () => Choose(null));
        foreach (var (index, device) in session.Engine.AudioOutputs.Index())
        {
            yield return Item($"Output_{index}", device.Name, chosen == device.Id, () => Choose(device.Id));
        }

        void Choose(string? id) => session.Change(session.Settings with { AudioOutputId = id });
    }

    public static IEnumerable<MenuItem> Modes(Session session)
    {
        var chosen = session.Settings.Mode;
        yield return Item("Mode_Auto", T("Automatisch", "Automatic"), chosen is null, () => Choose(null));
        foreach (var (index, mode) in session.Engine.Modes.Index())
        {
            yield return Item($"Mode_{index}", Labels.Mode(mode), chosen == mode, () => Choose(mode));
        }

        void Choose(VideoMode? mode) => session.Change(session.Settings with
        {
            Mode = mode,
            Hdr = mode is null ? session.Settings.Hdr : mode.IsHdr ? HdrMode.On : HdrMode.Off,
        });
    }

    public static IEnumerable<MenuItem> FullscreenMonitors(Session session)
    {
        var chosen = session.Settings.FullscreenMonitor;
        yield return Item("Monitor_Same", T("Wo das Fenster ist", "Where the window is"), chosen is null, () => Choose(null));
        foreach (var (index, monitor) in Monitors.All().Index())
        {
            yield return Item($"Monitor_{index}", monitor.Label, chosen == monitor.Name, () => Choose(monitor.Name));
        }

        void Choose(string? name) => session.Change(session.Settings with { FullscreenMonitor = name }, apply: false);
    }

    private static IEnumerable<MenuItem> Videos(Session session, bool captureCard) =>
        from entry in session.Engine.VideoDevices.Index()
        where entry.Item.IsCaptureCard == captureCard
        select Item($"Video_{entry.Index}", entry.Item.Name, session.Settings.VideoDeviceId == entry.Item.Id,
            () => ChooseVideo(session, entry.Item));

    /// <summary>Das gewählte Format gehört zur alten Karte, deshalb fängt es wieder bei Automatisch an.</summary>
    private static void ChooseVideo(Session session, VideoDevice? device)
    {
        if (device?.Id != session.Settings.VideoDeviceId)
        {
            session.Change(session.Settings with { VideoDeviceId = device?.Id, VideoDeviceName = device?.Name, Mode = null });
        }
    }

    private static MenuItem Head(string text) => new() { Header = text, Style = (Style)Application.Current.FindResource("MenuHead") };

    private static MenuItem Item(string id, string text, bool chosen, Action run)
    {
        var item = new MenuItem { Header = text, IsChecked = chosen };
        AutomationProperties.SetAutomationId(item, id);
        item.Click += (_, _) => run();
        return item;
    }
}
