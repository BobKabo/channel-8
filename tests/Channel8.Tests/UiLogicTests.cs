using Channel8.Logic;
using Channel8.Logic.Ui;

namespace Channel8.Tests;

[Collection(TranslationTests.Collection)] // Die Sprache gilt für den ganzen Prozess
public class UiLogicTests
{
    [Theory]
    [InlineData(70, 1, false, 75)]
    [InlineData(70, -2, false, 60)]
    [InlineData(70, 1, true, 71)]
    [InlineData(98, 3, false, 100)]
    [InlineData(3, -1, false, 0)]
    [InlineData(100, 1, true, 100)]
    public void Lautstaerke_bleibt_zwischen_0_und_100(int now, int steps, bool fine, int expected)
        => Assert.Equal(expected, Volume.Change(now, steps, fine));

    [Fact]
    public void Feines_Rad_sammelt_Teilschritte()
    {
        var wheel = new WheelSteps();
        Assert.Equal(1, wheel.Add(120));
        Assert.Equal(-2, wheel.Add(-240));
        Assert.Equal(1, wheel.Add(40) + wheel.Add(40) + wheel.Add(40));
        Assert.Equal(-1, wheel.Add(-60) + wheel.Add(-60));
    }

    [Fact]
    public void Jede_Stoerung_hat_Titel_und_Text_nur_ein_laufendes_Bild_nicht()
    {
        foreach (var state in Enum.GetValues<EngineState>())
            foreach (var obs in new[] { false, true })
            {
                var view = StateTexts.For(new EngineStatus(state), obs);
                if (state == EngineState.Running) { Assert.Null(view); continue; }
                Assert.NotNull(view);
                Assert.False(string.IsNullOrWhiteSpace(view.Title), $"{state}: Titel fehlt");
                Assert.False(string.IsNullOrWhiteSpace(view.Text), $"{state}: Text fehlt");
                // Ein Knopf ohne Wirkung oder eine Wirkung ohne Knopf wäre ein Fehler
                Assert.Equal(view.Button is null, view.Action == StateAction.None);
            }
    }

    [Fact]
    public void Belegt_nennt_OBS_nur_wenn_OBS_laeuft()
    {
        var busy = new EngineStatus(EngineState.Busy, "Live Gamer");
        var with = StateTexts.For(busy, true)!;
        var without = StateTexts.For(busy, false)!;
        Assert.Contains("OBS", with.Title + with.Text);
        Assert.NotEqual(with, without);
    }

    [Fact]
    public void Gescheitertes_Format_bietet_die_Automatik_an()
    {
        var view = StateTexts.For(new EngineStatus(EngineState.FormatFailed, Mode: new VideoMode(1920, 1080, 60, "P010")), false)!;
        Assert.Contains("1080p60 · HDR", view.Text);
        Assert.Equal(StateAction.AutomaticMode, view.Action);
    }

    [Fact]
    public void Hinweis_auf_Kopierschutz_verdeckt_das_Bild_nicht()
        => Assert.Null(StateTexts.For(new EngineStatus(EngineState.Running) { MaybeProtected = true }, false));

    [Fact]
    public void Demo_Schalter()
    {
        Assert.False(DemoOptions.Parse([]).Enabled);
        Assert.Equal(new DemoOptions(true, EngineState.Running, false, false, false), DemoOptions.Parse(["--demo"]));
        foreach (var state in Enum.GetValues<EngineState>())
            Assert.Equal(state, DemoOptions.Parse(["--demo", "--zustand=" + state.ToString().ToLowerInvariant()]).State);
        var all = DemoOptions.Parse(["--hdr", "--demo", "--geschuetzt"]);
        Assert.True(all is { Hdr: true, MaybeProtected: true });
        Assert.Throws<ArgumentException>(() => DemoOptions.Parse(["--demo", "--zustand=quatsch"]));
        Assert.Throws<ArgumentException>(() => DemoOptions.Parse(["--demo", "--zustand=99"]));
    }

    [Fact]
    public void Formattext_nennt_Groesse_und_Bildrate()
    {
        foreach (var fps in new[] { 60, 59.94, 119.88, 120 })
        {
            var text = Labels.Mode(new VideoMode(1920, 1080, fps, "NV12"));
            Assert.Contains("1080", text);
            Assert.Contains(fps >= 100 ? "1" : "6", text);
            Assert.DoesNotContain("59.94000", text);
            Assert.False(string.IsNullOrWhiteSpace(Labels.ShortMode(new VideoMode(2560, 1440, fps, "MJPEG"))));
        }
    }
}
