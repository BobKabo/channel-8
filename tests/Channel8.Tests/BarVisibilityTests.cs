using Channel8.Logic.Ui;

namespace Channel8.Tests;

public class BarVisibilityTests
{
    static TimeSpan S(double seconds) => TimeSpan.FromSeconds(seconds);

    static BarVisibility Hidden()
    {
        var bar = new BarVisibility();
        bar.Tick(S(100));
        Assert.False(bar.Visible);
        return bar;
    }

    [Fact]
    public void Maus_zeigt_die_Leiste_und_nach_zwei_Sekunden_Ruhe_ist_sie_weg()
    {
        var bar = Hidden();
        bar.MouseMoved(100, 100, S(200));
        Assert.True(bar.MouseMoved(200, 200, S(200.1)) || bar.Visible);
        Assert.True(bar.Visible);
        Assert.False(bar.Tick(S(201.9)));
        Assert.True(bar.Tick(S(202.2)));
        Assert.False(bar.Visible);
    }

    [Fact]
    public void Zitternde_Maus_zeigt_die_Leiste_nicht()
    {
        var bar = Hidden();
        bar.MouseMoved(100, 100, S(200));
        bar.Tick(S(300));
        for (int i = 0; i < 50; i++) bar.MouseMoved(100 + i % 3, 100 - i % 2, S(300 + i * 0.1));
        Assert.False(bar.Visible);
    }

    [Fact]
    public void Windows_meldet_Bewegung_ohne_Bewegung_beim_Verstecken()
    {
        // Beim Verstecken eines Fensters schickt Windows WM_MOUSEMOVE an derselben Stelle: darf nicht flackern
        var bar = Hidden();
        bar.MouseMoved(500, 500, S(200));
        bar.MouseMoved(600, 600, S(200.1));
        bar.Tick(S(203));
        Assert.False(bar.Visible);
        Assert.False(bar.MouseMoved(600, 600, S(203.01)));
        Assert.False(bar.Visible);
    }

    [Theory]
    [InlineData(BarHold.PointerOnBar)]
    [InlineData(BarHold.Menu)]
    [InlineData(BarHold.Keyboard)]
    [InlineData(BarHold.Panel)]
    [InlineData(BarHold.NoPicture)]
    public void Jeder_Grund_haelt_die_Leiste_und_danach_bleiben_zwei_Sekunden(BarHold reason)
    {
        var bar = Hidden();
        Assert.True(bar.SetHold(reason, true, S(200)));
        Assert.False(bar.Tick(S(9000)));
        Assert.True(bar.Visible);
        bar.SetHold(reason, false, S(9000));
        bar.Tick(S(9001.9));
        Assert.True(bar.Visible);
        bar.Tick(S(9002.1));
        Assert.False(bar.Visible);
    }

    [Fact]
    public void Zwei_Gruende_halten_bis_beide_weg_sind()
    {
        var bar = Hidden();
        bar.SetHold(BarHold.Panel, true, S(200));
        bar.SetHold(BarHold.Menu, true, S(201));
        bar.SetHold(BarHold.Panel, false, S(202));
        bar.Tick(S(300));
        Assert.True(bar.Visible);
        Assert.Equal(BarHold.Menu, bar.Hold);
    }

    [Fact]
    public void Wiederholtes_Loslassen_verlaengert_die_Anzeige_nicht_ewig()
    {
        // Die Oberfläche meldet Zustände oft mehrfach, z. B. „kein Menü offen“ bei jedem Takt
        var bar = Hidden();
        bar.Show(S(200));
        for (double t = 200; t < 205; t += 0.1)
        {
            bar.SetHold(BarHold.Menu, false, S(t));
            bar.Tick(S(t));
        }
        Assert.False(bar.Visible);
    }
}
