using System.Windows;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Media;
using static Channel8.Logic.Ui.Translation;

namespace Channel8.Ui;

internal sealed partial class TitleWindow : OverlayWindow
{
    private readonly MainWindow _main;

    public TitleWindow(MainWindow main) : base(main)
    {
        _main = main;
        InitializeComponent();
    }

    public void Refresh(string? device)
    {
        DeviceText.Text = device is null ? "" : $" / {device}";
        var restore = _main.IsFullscreen || _main.WindowState == WindowState.Maximized;
        MaximizeIcon.Data = (Geometry)FindResource(restore ? "IconRestore" : "IconMaximize");
        var name = _main.IsFullscreen ? T("Vollbild verlassen", "Exit fullscreen")
            : restore ? T("Verkleinern", "Restore") : T("Maximieren", "Maximize");
        MaximizeButton.ToolTip = name;
        AutomationProperties.SetName(MaximizeButton, name);
    }

    private void OnMinimize(object sender, RoutedEventArgs e) => _main.WindowState = WindowState.Minimized;

    private void OnMaximize(object sender, RoutedEventArgs e) => _main.ToggleMaximized();

    private void OnClose(object sender, RoutedEventArgs e) => _main.Close();

    private void OnDrag(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2)
        {
            _main.ToggleMaximized();
        }
        else if (e.ClickCount == 1)
        {
            _main.BeginMove();
        }
    }
}
