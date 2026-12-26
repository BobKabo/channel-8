using Channel8.Logic;

namespace Channel8.Tests;

public class ConnectionLogicTests
{
    /// <summary>Kleine Welt drumherum: Gerät, Signal und ein anderes Programm lassen sich schalten, die Uhr läuft in 100-ms-Schritten.</summary>
    sealed class World
    {
        public readonly ConnectionLogic Logic = new();
        public readonly List<double> Opened = [];
        public readonly List<EngineState> States = [];
        public double Now = 1000;
        public bool Present = true, Signal = true, Busy;
        bool _open;
        double? _lastFrame;

        public World() => Logic.Restart(Now);

        public World Run(double seconds)
        {
            for (int i = 0; i < Math.Round(seconds * 10); i++)
            {
                Now += 0.1;
                if (_open && Present && Signal) _lastFrame = Now;
                var action = Logic.Tick(Now, Present, _lastFrame);
                if (action == ConnectionAction.Open)
                {
                    Assert.True(Present, "Öffnen ohne Gerät");
                    Opened.Add(Now);
                    _lastFrame = null;
                    _open = !Busy;
                    if (Busy) Logic.Fail(Now, EngineState.Busy, "belegt");
                }
                else if (action == ConnectionAction.Close) { _open = false; _lastFrame = null; }
                if (States.Count == 0 || States[^1] != Logic.State) States.Add(Logic.State);
            }
            return this;
        }
    }

    [Fact]
    public void Karte_da_heisst_sofort_oeffnen_und_laufen()
    {
        var w = new World().Run(1);
        Assert.Equal(EngineState.Running, w.Logic.State);
        Assert.InRange(Assert.Single(w.Opened), 1000, 1000.3);
        Assert.Equal(0, w.Logic.Reconnects);
    }

    [Fact]
    public void Ohne_Karte_steht_NoDevice_und_nichts_wird_geoeffnet()
    {
        var w = new World { Present = false }.Run(60);
        Assert.Equal(EngineState.NoDevice, w.Logic.State);
        Assert.Empty(w.Opened);
    }

    [Fact]
    public void Karte_spaeter_angesteckt_laeuft_von_selbst()
    {
        var w = new World { Present = false }.Run(60);
        w.Present = true;
        w.Run(6);
        Assert.Equal(EngineState.Running, w.Logic.State);
    }

    [Fact]
    public void Kabel_ab_und_an()
    {
        var w = new World().Run(5);
        w.Present = false;
        w.Run(3);
        Assert.Equal(EngineState.DeviceLost, w.Logic.State);
        w.Run(120);
        Assert.Equal(EngineState.DeviceLost, w.Logic.State);
        w.Present = true;
        w.Run(6);
        Assert.Equal(EngineState.Running, w.Logic.State);
        Assert.Equal(2, w.Opened.Count);
        Assert.Equal(1, w.Logic.Reconnects);
    }

    [Fact]
    public void Wackelkontakt_zehnmal_erholt_sich_jedes_Mal()
    {
        var w = new World().Run(3);
        for (int i = 0; i < 10; i++)
        {
            w.Present = false; w.Run(2);
            w.Present = true; w.Run(8);
            Assert.Equal(EngineState.Running, w.Logic.State);
        }
    }

    [Fact]
    public void Belegt_versucht_es_nach_1_2_und_dann_alle_5_Sekunden()
    {
        var w = new World { Busy = true }.Run(30);
        Assert.Equal(EngineState.Busy, w.Logic.State);
        Assert.Equal("belegt", w.Logic.Detail);
        var gaps = w.Opened.Zip(w.Opened.Skip(1), (a, b) => b - a).ToList();
        Assert.True(gaps.Count >= 6, $"nur {gaps.Count} neue Versuche");
        Assert.Equal(1, gaps[0], 0.25);
        Assert.Equal(2, gaps[1], 0.25);
        Assert.All(gaps.Skip(2), g => Assert.Equal(5, g, 0.25));
    }

    [Fact]
    public void Belegt_bleibt_beim_Neuversuch_ruhig_stehen()
    {
        // Sonst flackert die Meldung alle 5 s zwischen „startet“ und „belegt“
        var w = new World { Busy = true }.Run(2);
        w.States.Clear();
        w.Run(30);
        Assert.Equal([EngineState.Busy], w.States);
    }

    [Fact]
    public void Nach_OBS_kommt_das_Bild_von_selbst()
    {
        var w = new World { Busy = true }.Run(60);
        w.Busy = false;
        w.Run(6);
        Assert.Equal(EngineState.Running, w.Logic.State);
        Assert.Null(w.Logic.Detail);
    }

    [Fact]
    public void Wartezeit_faengt_nach_gutem_Lauf_wieder_klein_an()
    {
        var w = new World { Busy = true }.Run(60);
        w.Busy = false; w.Run(30);
        w.Busy = true;
        w.Logic.Fail(w.Now, EngineState.Busy);
        w.Opened.Clear();
        var failed = w.Now;
        w.Run(2);
        Assert.Equal(1, w.Opened[0] - failed, 0.25);
    }

    [Fact]
    public void Nochmal_versuchen_wartet_nicht()
    {
        var w = new World { Busy = true }.Run(20);
        w.Busy = false;
        w.Opened.Clear();
        w.Logic.Restart(w.Now);
        w.Run(0.3);
        Assert.Single(w.Opened);
    }

    [Fact]
    public void Kabel_ab_direkt_nach_einem_Neustart_laesst_die_Karte_nicht_offen()
    {
        // Karte läuft, Nutzer drückt „Neu suchen“ oder ändert ein Format und die Karte verschwindet im selben Moment
        var w = new World().Run(5);
        w.Logic.Restart(w.Now);
        Assert.Equal(ConnectionAction.Close, w.Logic.Tick(w.Now + 0.1, false, w.Now));
    }

    [Fact]
    public void Neustart_bei_offener_Karte_oeffnet_genau_einmal_neu()
    {
        var w = new World().Run(5);
        w.Opened.Clear();
        w.Logic.Restart(w.Now);
        w.Run(5);
        Assert.Single(w.Opened);
        Assert.Equal(EngineState.Running, w.Logic.State);
        Assert.Equal(0, w.Logic.Reconnects); // vom Nutzer gewollt, keine Störung
    }

    [Fact]
    public void Nach_einem_Neustart_wird_nur_einmal_geschlossen()
    {
        var w = new World().Run(5);
        w.Logic.Restart(w.Now);
        w.Logic.Restart(w.Now); // zwei schnelle Klicks
        Assert.Equal(ConnectionAction.Close, w.Logic.Tick(w.Now + 0.1, false, null));
        Assert.Equal(ConnectionAction.None, w.Logic.Tick(w.Now + 0.2, false, null));
    }

    [Fact]
    public void Gescheitert_nach_einem_Neustart_schliesst_nicht_nochmal()
    {
        var w = new World().Run(5);
        w.Logic.Restart(w.Now);
        w.Logic.Fail(w.Now, EngineState.Failed); // der Aufrufer hat schon geschlossen
        Assert.Equal(ConnectionAction.None, w.Logic.Tick(w.Now + 0.1, false, null));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Standby_gibt_die_Karte_frei_auch_direkt_nach_einem_Neustart(bool restarted)
    {
        var w = new World().Run(5);
        if (restarted) w.Logic.Restart(w.Now);
        w.Logic.Suspend();
        Assert.Equal(ConnectionAction.Close, w.Logic.Tick(w.Now + 0.1, true, w.Now));
        Assert.Equal(ConnectionAction.None, w.Logic.Tick(w.Now + 0.2, true, null));
    }

    [Fact]
    public void Solange_Bilder_kommen_zaehlt_eine_lueckenhafte_Geraeteliste_nicht()
    {
        var w = new World().Run(5);
        Assert.Equal(ConnectionAction.None, w.Logic.Tick(w.Now + 0.1, false, w.Now));
        Assert.Equal(EngineState.Running, w.Logic.State);
    }

    [Fact]
    public void Ohne_Signal_wird_alle_30_Sekunden_neu_geoeffnet()
    {
        // Manche Karten bleiben nach einem Wechsel an der Konsole hängen
        var w = new World().Run(5);
        w.Signal = false;
        w.Opened.Clear();
        w.Run(100);
        var gaps = w.Opened.Zip(w.Opened.Skip(1), (a, b) => b - a).ToList();
        Assert.Equal(3, w.Opened.Count);
        Assert.All(gaps, g => Assert.Equal(30, g, 0.25));
    }

    [Fact]
    public void Konsole_aus_heisst_NoSignal_und_kommt_wieder()
    {
        var w = new World().Run(5);
        w.Signal = false;
        w.Run(5);
        Assert.Equal(EngineState.NoSignal, w.Logic.State);
        w.States.Clear();
        w.Run(600);
        Assert.Equal([EngineState.NoSignal], w.States); // zehn Minuten ohne Flackern
        w.Signal = true;
        w.Run(2);
        Assert.Equal(EngineState.Running, w.Logic.State);
    }

    [Fact]
    public void Start_ohne_Signal_wird_NoSignal_statt_ewig_Starting()
    {
        var w = new World { Signal = false }.Run(2);
        Assert.Equal(EngineState.Starting, w.Logic.State);
        w.Run(5);
        Assert.Equal(EngineState.NoSignal, w.Logic.State);
    }

    [Fact]
    public void Kurzer_Haenger_ist_noch_kein_verlorenes_Signal()
    {
        var w = new World().Run(5);
        w.States.Clear();
        w.Signal = false; w.Run(0.5);
        w.Signal = true; w.Run(3);
        Assert.Equal([EngineState.Running], w.States);
        Assert.Single(w.Opened);
    }

    [Fact]
    public void Standby_oeffnet_nichts_und_danach_laeuft_es_wieder()
    {
        var w = new World().Run(5);
        w.Logic.Suspend();
        w.Signal = false;
        w.Opened.Clear();
        w.Run(20);
        Assert.Empty(w.Opened);
        w.Now += 8 * 3600; // die Uhr springt beim Schlafen
        w.Present = false;
        w.Logic.Resume(w.Now);
        w.Run(3); // USB ist nach dem Aufwachen noch nicht da
        w.Present = w.Signal = true;
        w.Run(10);
        Assert.Equal(EngineState.Running, w.Logic.State);
    }

    [Fact]
    public void Nach_dem_Aufwachen_beginnen_die_Wartezeiten_von_vorn()
    {
        var logic = new ConnectionLogic();
        logic.Restart(0);
        for (int i = 0; i < 5; i++) logic.Fail(i, EngineState.Busy);
        logic.Suspend();
        logic.Tick(10, true, null);
        logic.Resume(20);
        Assert.Equal(ConnectionAction.Open, logic.Tick(20, true, null));
        logic.Fail(20, EngineState.Busy);
        Assert.Equal(ConnectionAction.None, logic.Tick(20.9, true, null));
        Assert.Equal(ConnectionAction.Open, logic.Tick(21, true, null));
    }

    [Fact]
    public void Nach_langem_Spielen_wird_erst_30_Sekunden_nach_dem_letzten_Bild_neu_geoeffnet()
    {
        var w = new World().Run(100);
        w.Signal = false;
        w.Run(29);
        Assert.Single(w.Opened);
        w.Run(2);
        Assert.Equal(2, w.Opened.Count);
    }
}
