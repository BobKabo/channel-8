using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Channel8.Logic;
using Channel8.Logic.Ui;
using Channel8.Theme;
using static Channel8.Logic.Ui.Translation;

namespace Channel8.Ui;

/// <summary>Was man am Design Clippy einstellen kann: Farbverlauf und Akzentfarbe.</summary>
internal sealed partial class ClippyOptions : UserControl
{

    private static readonly string ClippyFile = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ClipManager", "settings.json");

    private Session _session = null!;
    private bool _refreshing;
    private int _color = -1; // welche Farbe im Kreis offen ist

    public ClippyOptions()
    {
        InitializeComponent();
        foreach (var (index, preset) in ClippyLook.Presets.Index())
        {
            var (start, end) = ClippyPalette.Line(1, 1, preset.Angle);
            var button = new RadioButton
            {
                Style = (Style)Resources["Preset"], GroupName = "Vorlage",
                Background = new LinearGradientBrush(Backdrop.Stops([.. preset.Colors.Select(Rgb.Parse)]), new(start.X, start.Y), new(end.X, end.Y)),
            };
            Describe(button, $"Preset_{index}", $"Vorlage {preset.Name}", $"Preset {preset.EnglishName}");
            button.Click += (_, _) => Change(Look with { Colors = preset.Colors, Angle = preset.Angle });
            var name = new TextBlock { Style = (Style)FindResource("Small"), FontSize = 11, TextAlignment = TextAlignment.Center, Margin = new(0, 0, 0, 4) };
            // weiches Trennzeichen, sonst bricht das lange Wort irgendwo um
            TrExtension.Set(name, TextBlock.TextProperty, preset.Name.Replace("untergang", "\u00ADuntergang"), preset.EnglishName);
            PresetList.Children.Add(new StackPanel { Children = { button, name } });
        }

        GradientWheel.Picked += color => Change(Look with { Colors = [.. Look.Colors.Select((old, i) => i == _color ? color : old)] }, keepWheel: true);
        GradientWheel.Removed += () => Change(Look with { Colors = [.. Look.Colors.Where((_, i) => i != _color)] });
        GradientWheel.Done += CloseWheels;
        AccentWheel.Picked += color => Change(Look with { AccentColor = color, OwnAccents = [.. Look.OwnAccents.Select((old, i) => i == _color ? color : old)] }, keepWheel: true);
        AccentWheel.Removed += () => Change(Look with { Accent = AccentSource.Gradient, OwnAccents = [.. Look.OwnAccents.Where((_, i) => i != _color)] });
        AccentWheel.Done += CloseWheels;
    }

    private ClippyLook Look => _session.Settings.Clippy;

    public void Attach(Session session) => _session = session;

    public void Refresh()
    {
        var look = Look;
        _refreshing = true;
        GradientBox.IsChecked = look.Gradient;
        GradientPanel.Visibility = Show(look.Gradient);
        foreach (var (index, preset) in ClippyLook.Presets.Index())
        {
            var button = (RadioButton)((StackPanel)PresetList.Children[index]).Children[0];
            button.IsChecked = preset.Angle == look.Angle && preset.Colors.SequenceEqual(look.Colors);
        }

        Fill(ColorList, look.Colors, AddColorSwatch);
        AddColorButton.Visibility = Show(look.Colors.Count < ClippyLook.MaxColors);
        AngleSlider.Value = look.Angle;
        AngleText.Text = $"{look.Angle}°";
        StrengthSlider.Value = look.Strength;
        StrengthText.Text = Labels.Percent(look.Strength);

        AccentGradient.IsChecked = look.Accent == AccentSource.Gradient;
        AccentWindows.IsChecked = look.Accent == AccentSource.Windows;
        AccentText.Text = look.Accent switch
        {
            AccentSource.Own => T("Feste Farbe für Knöpfe, Regler und Ränder.", "A fixed color for buttons, sliders and borders."),
            AccentSource.Gradient when look.Gradient => T("Knöpfe in der kräftigsten Farbe des Verlaufs, Ränder im ganzen Verlauf.",
                "Buttons use the strongest color of the gradient, borders use all of it."),
            AccentSource.Gradient => T("Ohne Verlauf gilt die Farbe aus den Windows-Einstellungen.", "Without a gradient, the color from Windows settings is used."),
            _ => T("Die Farbe aus den Windows-Einstellungen.", "The color from Windows settings."),
        };
        Fill(AccentList, [.. ClippyLook.Accents, .. look.OwnAccents], AddAccentSwatch);
        foreach (var swatch in AccentList.Children.OfType<RadioButton>())
        {
            swatch.IsChecked = look.Accent == AccentSource.Own && (string)swatch.Tag == look.AccentColor;
        }

        AddAccentButton.Visibility = Show(look.OwnAccents.Count < ClippyLook.MaxOwnAccents);
        ImportButton.Visibility = Show(File.Exists(ClippyFile));
        _refreshing = false;
    }

    public void CloseWheels()
    {
        _color = -1;
        GradientWheel.Visibility = AccentWheel.Visibility = Visibility.Collapsed;
    }

    private static Visibility Show(bool visible) => visible ? Visibility.Visible : Visibility.Collapsed;

    private static void Describe(FrameworkElement element, string id, string german, string english)
    {
        AutomationProperties.SetAutomationId(element, id);
        TrExtension.Set(element, AutomationProperties.NameProperty, german, english);
        TrExtension.Set(element, ToolTipProperty, german, english);
    }

    /// <summary>
    /// Vorhandene Felder nur umfärben, sonst verlöre das angeklickte den Tastaturfokus. Als Letztes in der Liste bleibt der Knopf „+ Farbe“.
    /// </summary>
    private static void Fill(Panel list, IReadOnlyList<string> colors, Func<int, ButtonBase> create)
    {
        while (list.Children.Count - 1 > colors.Count)
        {
            list.Children.RemoveAt(list.Children.Count - 2);
        }

        while (list.Children.Count - 1 < colors.Count)
        {
            list.Children.Insert(list.Children.Count - 1, create(list.Children.Count - 1));
        }

        foreach (var (index, color) in colors.Index())
        {
            var swatch = (ButtonBase)list.Children[index];
            if (color.Equals(swatch.Tag))
            {
                continue;
            }

            swatch.Tag = color;
            swatch.Background = new SolidColorBrush(Rgb.Parse(color).ToColor());
            Describe(swatch, swatch is RadioButton ? $"Accent_{index}" : $"Color_{index}", $"Farbe {index + 1}: {color}", $"Color {index + 1}: {color}");
        }
    }

    private Button AddColorSwatch(int index)
    {
        var swatch = new Button { Style = (Style)Resources["Swatch"] };
        swatch.Click += (_, _) => OpenWheel(GradientWheel, index, Look.Colors[index], Look.Colors.Count > ClippyLook.MinColors);
        return swatch;
    }

    private RadioButton AddAccentSwatch(int index)
    {
        var swatch = new RadioButton { Style = (Style)Resources["Dot"], GroupName = "Akzentfarbe" };
        swatch.Click += (_, _) =>
        {
            // Der zweite Klick auf eine eigene Farbe öffnet den Kreis
            var (color, own) = ((string)swatch.Tag, index - ClippyLook.Accents.Count);
            if (own >= 0 && Look.Accent == AccentSource.Own && Look.AccentColor == color)
            {
                OpenWheel(AccentWheel, own, color, canRemove: true);
            }
            else
            {
                Change(Look with { Accent = AccentSource.Own, AccentColor = color });
            }
        };
        return swatch;
    }

    private void OpenWheel(ColorWheel wheel, int index, string color, bool canRemove)
    {
        var close = wheel.IsVisible && _color == index;
        CloseWheels();
        if (close)
        {
            return;
        }

        _color = index;
        wheel.Open(color, canRemove);
        wheel.Visibility = Visibility.Visible;
        Motion.SlideIn([wheel]);
        wheel.UpdateLayout();
        wheel.BringIntoView();
    }

    /// <summary>Beim Auffrischen melden sich die Bedienelemente auch, dann hat aber niemand etwas geändert.</summary>
    private void Change(ClippyLook look, bool keepWheel = false)
    {
        if (_refreshing || !IsInitialized)
        {
            return;
        }

        if (!keepWheel)
        {
            CloseWheels();
        }

        _session.Change(_session.Settings with { Clippy = look }, apply: false);
        Refresh(); // auch wenn alles gleich blieb: Die Auswahlknöpfe haben sich schon selbst umgestellt
    }

    private void OnGradient(object sender, RoutedEventArgs e)
    {
        Change(Look with { Gradient = GradientBox.IsChecked == true });
        if (!_refreshing && GradientPanel.IsVisible)
        {
            Motion.SlideIn([GradientPanel]);
        }
    }

    private void OnAddColor(object sender, RoutedEventArgs e)
    {
        Change(Look with { Colors = [.. Look.Colors, Look.Colors[^1]] });
        OpenWheel(GradientWheel, Look.Colors.Count - 1, Look.Colors[^1], canRemove: true);
    }

    private void OnAngle(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!_refreshing && IsInitialized)
        {
            Change(Look with { Angle = (int)Math.Round(e.NewValue) }, keepWheel: true);
        }
    }

    private void OnStrength(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!_refreshing && IsInitialized)
        {
            Change(Look with { Strength = (int)Math.Round(e.NewValue) }, keepWheel: true);
        }
    }

    private void OnAccentSource(object sender, RoutedEventArgs e)
    {
        if (!_refreshing)
        {
            Change(Look with { Accent = (AccentSource)((RadioButton)sender).Tag });
        }
    }

    private void OnAddAccent(object sender, RoutedEventArgs e)
    {
        // Mit der Farbe anfangen, die gerade gilt
        var color = Designs.Palette?.Fill.ToHex() ?? Look.AccentColor;
        Change(Look with { Accent = AccentSource.Own, AccentColor = color, OwnAccents = [.. Look.OwnAccents, color] });
        OpenWheel(AccentWheel, Look.OwnAccents.Count - 1, color, canRemove: true);
    }

    private async void OnImport(object sender, RoutedEventArgs e)
    {
        ClippyLook? look = null;
        try
        {
            look = ClippyLook.FromClippy(File.ReadAllText(ClippyFile));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Write($"Einstellungen von Clippy nicht lesbar: {ex.GetType().Name}");
        }

        if (look is not null)
        {
            Change(look);
        }

        ImportButton.MinWidth = ImportButton.ActualWidth; // sonst rutscht „Zurücksetzen“ unter die Maus
        ImportButton.Content = look is null ? T("Ging nicht", "Import failed") : T("Übernommen", "Imported");
        await Task.Delay(TimeSpan.FromSeconds(2));
        TrExtension.Set(ImportButton, ContentProperty, "Aus Clippy übernehmen", "Import from Clippy");
    }

    private void OnReset(object sender, RoutedEventArgs e) => Change(new() { OwnAccents = Look.OwnAccents });
}
