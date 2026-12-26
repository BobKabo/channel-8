using Channel8.Logic;
using Channel8.Logic.Ui;

namespace Channel8.Tests;

public class ClippyLookTests
{
    private static readonly Rgb Windows = new(0x00, 0x78, 0xD4);

    [Theory]
    [InlineData("#000000")]
    [InlineData("#FFFFFF")]
    [InlineData("#FC466B")]
    [InlineData("#2B1055")]
    [InlineData("#A8C686")]
    [InlineData("#0B3D2E")]
    public void Farbe_ueberlebt_das_Umrechnen(string hex)
    {
        var color = Rgb.Parse(hex);
        var (h, s, l) = color.ToHsl();
        Assert.Equal(hex, Rgb.FromHsl(h, s, l).ToHex());
        var (hue, saturation, value) = color.ToHsv();
        Assert.Equal(hex, Rgb.FromHsv(hue, saturation, value).ToHex());
    }

    [Theory]
    [InlineData("#12AB9f", true)]
    [InlineData("12AB9F", false)]
    [InlineData("#12AB9", false)]
    [InlineData("#12AB9G", false)]
    [InlineData(null, false)]
    public void Farbcode_wird_erkannt(string? text, bool valid) => Assert.Equal(valid, Rgb.IsHex(text));

    [Fact]
    public void Schrift_bleibt_auf_jedem_Verlauf_lesbar()
    {
        var looks = ClippyLook.Presets.Select(p => new ClippyLook { Colors = p.Colors, Strength = 100 })
            .Append(new() { Colors = ["#FFFFFF", "#FFFF00"], Strength = 100 });
        foreach (var palette in looks.Select(look => ClippyPalette.From(look, Windows)))
        {
            foreach (var color in palette.Covered)
            {
                var glass = color.Mix(Rgb.White, 0.12);
                Assert.True(AccentColor.Contrast(glass.Mix(Rgb.White, 0.78), glass) >= 4.4, color.ToHex());
                Assert.True(AccentColor.Contrast(palette.Bright, color) >= 4.4, color.ToHex());
                Assert.True(AccentColor.Contrast(palette.Rail, color) >= 2.4, color.ToHex());
            }

            Assert.True(AccentColor.Contrast(palette.OnFill, palette.Fill) >= 3);
        }
    }

    [Fact]
    public void Knoepfe_nehmen_die_kraeftigste_Farbe_und_Raender_alle()
    {
        var palette = ClippyPalette.From(new() { Colors = ["#0F2027", "#FC466B", "#808080"] }, Windows);
        Assert.Equal("#FC466B", palette.Fill.ToHex());
        Assert.Equal(3, palette.Glow.Count);
    }

    [Fact]
    public void Dunkle_Akzentfarbe_bleibt_dunkel()
        => Assert.Equal("#6F0000", ClippyPalette.From(new() { Accent = AccentSource.Own, AccentColor = "#6F0000" }, Windows).Fill.ToHex());

    [Fact]
    public void Ohne_Verlauf_gilt_die_Windows_Farbe()
    {
        var palette = ClippyPalette.From(new() { Gradient = false }, Windows);
        Assert.Equal(Windows, palette.Fill);
        Assert.Empty(palette.Covered);
        Assert.Equal(0, palette.Shade);
    }

    [Theory]
    [InlineData(0, 0, 50, 200, 50)]
    [InlineData(90, 100, 0, 100, 100)]
    [InlineData(180, 200, 50, 0, 50)]
    [InlineData(45, 25, -25, 175, 125)]
    public void Verlauf_laeuft_in_die_richtige_Richtung(int angle, double x1, double y1, double x2, double y2)
    {
        var (start, end) = ClippyPalette.Line(200, 100, angle);
        Assert.Equal([x1, y1, x2, y2], new[] { start.X, start.Y, end.X, end.Y }.Select(v => Math.Round(v, 6)));
    }

    [Fact]
    public void Kaputte_Werte_werden_repariert()
    {
        var look = new ClippyLook
        {
            Colors = ["rot", "#123456"], Angle = 999, Strength = 0, Accent = AccentSource.Own, AccentColor = "blau", OwnAccents = null!,
        }.Repair();
        Assert.Equal(new ClippyLook { Angle = 360, Strength = 10 }, look);
    }

    [Fact]
    public void Aussehen_wird_gespeichert()
    {
        var path = Path.Combine(Path.GetTempPath(), $"channel8-{Guid.NewGuid():N}.json");
        try
        {
            var settings = new AppSettings
            {
                Design = Design.Clippy,
                Clippy = new() { Colors = ["#111111", "#222222", "#333333"], Angle = 45, Accent = AccentSource.Own, AccentColor = "#123456", OwnAccents = ["#123456"] },
            };
            Assert.True(new SettingsStore(path).Save(settings));
            Assert.Equal(settings.Clippy, new SettingsStore(path).Load().Clippy);

            File.WriteAllText(path, """{ "Design": "Clippy", "Clippy": null }""");
            Assert.Equal(new ClippyLook(), new SettingsStore(path).Load().Clippy);

            // Datei von vor dieser Einstellung
            File.WriteAllText(path, """{ "Design": "Clippy", "Volume": 35 }""");
            Assert.Equal((new ClippyLook(), 35), (new SettingsStore(path).Load().Clippy, new SettingsStore(path).Load().Volume));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Aussehen_kommt_aus_Clippy()
    {
        var look = ClippyLook.FromClippy("""
            { "ClipFolders": [], "Theme": { "Enabled": true, "Colors": ["#fc466b", "#3F5EFB"], "Angle": 44.6, "Strength": 0.7 },
              "AccentColor": "#ABCDEF", "AccentChoices": ["#FF4D5E", "#010203"] }
            """);
        Assert.Equal(new ClippyLook
        {
            Colors = ["#FC466B", "#3F5EFB"], Angle = 45, Strength = 70, Accent = AccentSource.Own, AccentColor = "#ABCDEF", OwnAccents = ["#ABCDEF", "#010203"],
        }, look);
        Assert.Equal(AccentSource.Windows, ClippyLook.FromClippy(
            """{ "Theme": { "Enabled": false, "Colors": [], "Angle": 0, "Strength": 1 }, "AccentColor": "windows", "AccentChoices": null }""")!.Accent);
    }

    [Theory]
    [InlineData("")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("""{ "Theme": { "Enabled": "ja" } }""")]
    public void Unlesbares_aus_Clippy_wird_abgelehnt(string json) => Assert.Null(ClippyLook.FromClippy(json));
}
