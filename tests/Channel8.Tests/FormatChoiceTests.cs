using Channel8.Logic;

namespace Channel8.Tests;

public class FormatChoiceTests
{
    static VideoMode M(int height, double fps, string pixel) => new(height * 16 / 9, height, fps, pixel);

    /// <summary>
    /// Nach dem Datenblatt der GC553Pro und der Rechnung in CLAUDE.md, absichtlich unsortiert.
    /// Welche Liste der Treiber wirklich meldet, ist nicht geprüft.
    /// </summary>
    static readonly VideoMode[] Gc553Pro =
    [
        M(480, 60, "YUY2"), M(720, 60, "YUY2"), M(720, 120, "YUY2"), M(1080, 30, "NV12"), M(1080, 59.94, "NV12"), M(1080, 60, "NV12"),
        M(1080, 60, "YUY2"), M(1080, 120, "NV12"), M(1080, 240, "MJPEG"), M(1440, 60, "NV12"), M(1440, 120, "MJPEG"), M(1440, 30, "P010"),
        M(1080, 60, "P010"), M(2160, 30, "NV12"), M(2160, 60, "MJPEG"), M(2160, 60, "NV12") with { Fps = 24 },
    ];

    [Theory]
    [InlineData(166666, 60)]
    [InlineData(166667, 60)]
    [InlineData(166833, 59.94)]
    [InlineData(83333, 120)]
    [InlineData(333333, 30)]
    [InlineData(69444, 144)]
    [InlineData(41666, 240)]
    public void Bildrate_aus_DirectShow(long interval, double fps)
        => Assert.Equal(fps, FormatChoice.FpsFromInterval(interval), 0.011);

    [Fact]
    public void Automatik_nimmt_fluessig_und_unkomprimiert_nie_HDR_oder_30_Bilder()
    {
        var pick = FormatChoice.Pick(Gc553Pro, null, HdrMode.Off)!;
        Assert.True(pick.Fps >= 59 && pick.Pixel is "NV12" or "YUY2", $"{pick}");
        Assert.Equal(1440, pick.Height);
        Assert.False(pick.IsHdr);
    }

    [Fact]
    public void Gescheiterte_Formate_werden_uebersprungen_bis_keins_mehr_da_ist()
    {
        var broken = new List<VideoMode>();
        while (FormatChoice.Pick(Gc553Pro, null, HdrMode.Off, broken) is { } next)
        {
            Assert.DoesNotContain(next, broken);
            Assert.False(next.IsHdr);
            broken.Add(next);
            Assert.True(broken.Count <= Gc553Pro.Length, "Endlosschleife");
        }
        Assert.True(broken.Count >= 8, $"nur {broken.Count} Formate versucht");
    }

    [Fact]
    public void Gewaehltes_Format_gewinnt_auch_HDR()
    {
        Assert.Equal(M(1080, 60, "P010"), FormatChoice.Pick(Gc553Pro, M(1080, 60, "P010"), HdrMode.On));
        Assert.Equal(M(1080, 120, "NV12"), FormatChoice.Pick(Gc553Pro, M(1080, 120, "NV12"), HdrMode.Off));
    }

    [Fact]
    public void HDR_aus_nimmt_nie_P010_auch_wenn_es_gewaehlt_war()
        => Assert.False(FormatChoice.Pick(Gc553Pro, M(1080, 60, "P010"), HdrMode.Off)!.IsHdr);

    [Fact]
    public void HDR_an_nimmt_HDR_und_ohne_passendes_Format_ein_normales_Bild()
    {
        Assert.True(FormatChoice.Pick(Gc553Pro, null, HdrMode.On)!.IsHdr);
        Assert.True(FormatChoice.Pick(Gc553Pro, M(1080, 120, "NV12"), HdrMode.On)!.IsHdr);
        Assert.Equal(M(1080, 60, "NV12"), FormatChoice.Pick([M(1080, 60, "NV12")], null, HdrMode.On));
    }

    [Fact]
    public void Gescheiterte_HDR_Formate_fuehren_zum_naechsten_HDR_und_dann_zum_normalen_Bild()
    {
        var first = FormatChoice.Pick(Gc553Pro, null, HdrMode.On)!;
        Assert.Equal(M(1080, 60, "P010"), first); // flüssig geht vor scharf
        var second = FormatChoice.Pick(Gc553Pro, null, HdrMode.On, [first])!;
        Assert.Equal(M(1440, 30, "P010"), second);
        Assert.Equal(FormatChoice.Pick(Gc553Pro, null, HdrMode.Off), FormatChoice.Pick(Gc553Pro, null, HdrMode.On, [first, second]));
    }

    [Fact]
    public void Wunsch_wird_versucht_wenn_die_Karte_keine_Formate_nennt()
    {
        Assert.Equal(M(1080, 60, "P010"), FormatChoice.Pick([], M(1080, 60, "P010"), HdrMode.On));
        Assert.Null(FormatChoice.Pick([], M(1080, 60, "P010"), HdrMode.Off));
    }

    [Fact]
    public void Gewaehltes_Format_das_es_nicht_mehr_gibt_faellt_auf_Automatik_zurueck()
        => Assert.Equal(FormatChoice.Pick(Gc553Pro, null, HdrMode.Off), FormatChoice.Pick(Gc553Pro, M(1200, 75, "NV12"), HdrMode.Off));

    [Fact]
    public void Liste_ohne_Doppelte_und_ohne_unbrauchbare_Bildraten()
    {
        var sorted = FormatChoice.Sort([.. Gc553Pro, .. Gc553Pro, M(1080, 5, "YUY2"), M(1080, 0, "NV12")]);
        Assert.Equal(sorted.Distinct().Count(), sorted.Count);
        Assert.All(sorted, m => Assert.True(m.Fps >= 24));
        Assert.DoesNotContain(sorted, m => m.Fps == 59.94); // 60 gibt es auch
        Assert.Contains(sorted, m => m.IsHdr);              // von Hand wählbar
        Assert.Equal(sorted[0], FormatChoice.Pick(Gc553Pro, null, HdrMode.Off));
    }

    [Fact]
    public void Nur_59_94_bleibt_59_94()
        => Assert.Equal(59.94, Assert.Single(FormatChoice.Sort([M(1080, 59.94, "NV12")])).Fps);

    [Fact]
    public void Ohne_Formate_gibt_es_keins()
    {
        Assert.Empty(FormatChoice.Sort([]));
        Assert.Null(FormatChoice.Pick([], null, HdrMode.Off));
    }

    [Theory]
    [InlineData(60, 60)]
    [InlineData(59.94, 59.94)]
    [InlineData(143.98, 143.98)]
    [InlineData(165, 165)]
    [InlineData(360, 240)]
    [InlineData(10, 30)]
    [InlineData(0, 60)]
    [InlineData(-1, 60)]
    [InlineData(double.NaN, 60)]
    [InlineData(double.PositiveInfinity, 60)]
    public void Zeichenrate_folgt_dem_Monitor_in_Grenzen(double hz, double expected)
    {
        var (num, den) = FormatChoice.RenderRate(hz);
        Assert.NotEqual(0u, den);
        Assert.Equal(expected, (double)num / den, 0.05);
    }
}
