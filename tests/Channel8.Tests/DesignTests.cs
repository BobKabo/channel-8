using System.Xml.Linq;
using Channel8.Logic;
using Channel8.Logic.Ui;

namespace Channel8.Tests;

public class DesignTests
{
    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";

    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(0x00, 0x78, 0xD4)]
    [InlineData(0x4A, 0x00, 0x40)]
    [InlineData(0xFF, 0xFF, 0xFF)]
    public void Akzentfarbe_ist_auf_dunklem_Grund_lesbar(byte r, byte g, byte b)
        => Assert.True(AccentColor.Contrast(AccentColor.Readable(new(r, g, b), ClippyPalette.Back), ClippyPalette.Back) >= 4.5);

    [Fact]
    public void Helle_Akzentfarbe_bleibt_wie_sie_ist()
        => Assert.Equal(new Rgb(0x4C, 0xC2, 0xFF), AccentColor.Readable(new(0x4C, 0xC2, 0xFF), ClippyPalette.Back));

    /// <summary>Fehlt in einem Design ein Schlüssel, meldet WPF nichts, das Teil sieht dann nur kaputt aus.</summary>
    [Fact]
    public void Jedes_Design_hat_alle_Schluessel()
    {
        var app = Path.Combine(Root(), "src", "Channel8.App");
        var code = File.ReadAllText(Path.Combine(app, "Theme", "Designs.cs"));
        var used = Directory.EnumerateFiles(Path.Combine(app, "Ui"), "*.xaml")
            .Append(Path.Combine(app, "Theme", "Common.xaml"))
            .SelectMany(file => System.Text.RegularExpressions.Regex.Matches(File.ReadAllText(file), @"\{DynamicResource (\w+)\}"))
            .Select(match => match.Groups[1].Value)
            .Concat(["Panel", "Text", "Font", "StatsFont", "Edge", "FrameThickness", "Signal", "Muted"])
            .Distinct().ToList();
        Assert.NotEmpty(used);

        foreach (var design in Enum.GetValues<Design>())
        {
            var keys = XDocument.Load(Path.Combine(app, "Theme", $"{design}.xaml")).Root!.Elements()
                .Select(element => element.Attribute(X + "Key")?.Value).ToHashSet();
            var missing = used.Where(key => !keys.Contains(key) && !(design == Design.Clippy && code.Contains($"theme[\"{key}\"]")));
            Assert.True(!missing.Any(), $"{design}: {string.Join(", ", missing)}");
        }
    }

    private static string Root()
    {
        var folder = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(folder, "CLAUDE.md")))
        {
            folder = Path.GetDirectoryName(folder)!;
        }

        return folder;
    }
}
