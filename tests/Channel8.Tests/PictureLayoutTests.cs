using Channel8.Logic;
using Channel8.Logic.Ui;

namespace Channel8.Tests;

public class PictureLayoutTests
{
    static readonly VideoMode FullHd = new(1920, 1080, 60, "NV12");

    [Theory]
    [InlineData(1920, 1080)]
    [InlineData(2560, 1440)]
    [InlineData(1000, 1000)]
    public void Einpassen_nimmt_immer_die_ganze_Buehne(int w, int h)
        => Assert.Equal(new PixelRect(0, 0, w, h), PictureLayout.Place(ScaleMode.Fit, w, h, FullHd));

    [Theory]
    [InlineData(ScaleMode.Fit)]
    [InlineData(ScaleMode.Fill)]
    [InlineData(ScaleMode.OneToOne)]
    public void Ohne_Format_ist_es_die_Buehne(ScaleMode scale)
        => Assert.Equal(new PixelRect(0, 0, 801, 603), PictureLayout.Place(scale, 801, 603, null));

    [Theory]
    [InlineData(1000, 1000)]
    [InlineData(3440, 1440)]
    [InlineData(1921, 1079)]
    [InlineData(333, 777)]
    [InlineData(1920, 1080)]
    public void Fuellen_bedeckt_die_Buehne_mittig_und_verzerrt_nicht(int w, int h)
    {
        var r = PictureLayout.Place(ScaleMode.Fill, w, h, FullHd);
        Assert.True(r.X <= 0 && r.Y <= 0 && r.Right >= w && r.Bottom >= h, $"{r} bedeckt {w}x{h} nicht");
        Assert.InRange(r.Width * 1080.0 / (r.Height * 1920.0), 0.99, 1.01);
        Assert.InRange(r.X + r.Right - w, -2, 2);
        Assert.InRange(r.Y + r.Bottom - h, -2, 2);
        // Kleinste Fläche: eine Seite passt genau
        Assert.True(r.Width - w <= 2 || r.Height - h <= 2, $"{r} ist größer als nötig");
    }

    [Theory]
    [InlineData(2560, 1440, 320, 180)]
    [InlineData(1280, 720, -320, -180)]
    public void Eins_zu_eins_behaelt_die_Groesse_und_liegt_mittig(int w, int h, int x, int y)
        => Assert.Equal(new PixelRect(x, y, 1920, 1080), PictureLayout.Place(ScaleMode.OneToOne, w, h, FullHd));

    [Theory]
    [InlineData(0, 0)]
    [InlineData(0, 500)]
    [InlineData(500, 0)]
    public void Minimiertes_Fenster_ergibt_nie_eine_leere_Flaeche(int w, int h)
    {
        foreach (var scale in Enum.GetValues<ScaleMode>())
            foreach (var mode in new[] { null, FullHd, new VideoMode(0, 0, 0, "NV12") })
            {
                var r = PictureLayout.Place(scale, w, h, mode);
                Assert.True(r.Width >= 1 && r.Height >= 1, $"{scale} {mode}: {r}");
            }
    }

    [Theory]
    [InlineData(-500, -500, 800, 600)]
    [InlineData(5000, 5000, 800, 600)]
    [InlineData(100, 100, 9000, 9000)]
    [InlineData(-3000, 200, 1280, 720)]
    public void Fenster_landet_ganz_auf_dem_Monitor(int x, int y, int w, int h)
    {
        // Zweiter Monitor links vom Hauptmonitor: negative Koordinaten
        foreach (var area in new[] { new PixelRect(0, 0, 1920, 1040), new PixelRect(-2560, -200, 2560, 1400) })
        {
            var r = new PixelRect(x, y, w, h).Into(area);
            Assert.True(r.X >= area.X && r.Y >= area.Y && r.Right <= area.Right && r.Bottom <= area.Bottom, $"{r} nicht in {area}");
        }
    }

    [Fact]
    public void Fenster_das_schon_passt_bleibt_liegen()
    {
        var r = new PixelRect(-2000, 10, 1280, 720);
        Assert.Equal(r, r.Into(new PixelRect(-2560, 0, 2560, 1440)));
    }
}
