using Channel8.Logic;

namespace Channel8.Tests;

public class DeviceChoiceTests
{
    const string Usb = @":\\?\usb#vid_07ca&pid_2553&mi_00#7&1a2b3c&0&0000#{65e8773d-8f56-11d0-a3b9-00a0c9223196}\global";

    static VideoDevice Device(string name, string path = Usb)
    {
        var id = name + path;
        return new(id, name, DeviceChoice.Classify(name, id) == DeviceKind.Card);
    }

    [Theory]
    [InlineData("Live Gamer Ultra S")]
    [InlineData("Live Gamer Ultra S-Video")]
    [InlineData("AVerMedia Live Gamer ULTRA S GC553Pro")]
    [InlineData("AVerMedia GC553Pro")]
    [InlineData("Live Gamer ULTRA GC553")]
    [InlineData("Game Capture HD60 X")]
    [InlineData("Cam Link 4K")]
    [InlineData("USB3.0 HDMI Capture")]
    public void Karten_werden_erkannt(string name)
        => Assert.Equal(DeviceKind.Card, DeviceChoice.Classify(name, name + Usb));

    [Theory]
    [InlineData("Logitech BRIO")]
    [InlineData("HD Pro Webcam C920")]
    [InlineData("Integrated Camera")]
    [InlineData("Logitech StreamCam")]
    [InlineData("Elgato Facecam")]
    [InlineData("AVerMedia PW513 Webcam")]
    [InlineData("Live Streamer CAM 313")]
    [InlineData("Unbekanntes Gerät")]
    public void Webcams_und_Unbekanntes_gelten_nie_als_Karte(string name)
        => Assert.NotEqual(DeviceKind.Card, DeviceChoice.Classify(name, name + Usb));

    [Theory]
    [InlineData("OBS Virtual Camera", "OBS Virtual Camera:")]
    [InlineData("AVerMedia Virtual Capture", "AVerMedia Virtual Capture:")]
    public void Virtuelle_Kameras_gelten_nie_als_Karte(string name, string id)
        => Assert.Equal(DeviceKind.Virtual, DeviceChoice.Classify(name, id));

    [Fact]
    public void Automatik_nimmt_die_Karte_auch_hinter_der_Webcam()
    {
        var card = Device("Live Gamer Ultra S");
        Assert.Equal(card, DeviceChoice.PickVideo([Device("HD Pro Webcam C920"), Device("OBS Virtual Camera", ":"), card], null, null));
    }

    [Fact]
    public void Nur_Webcam_da_heisst_keine_Karte()
        => Assert.Null(DeviceChoice.PickVideo([Device("HD Pro Webcam C920"), Device("OBS Virtual Camera", ":")], null, null));

    [Fact]
    public void Gewaehlte_Karte_weg_wechselt_nicht_auf_ein_anderes_Geraet()
        => Assert.Null(DeviceChoice.PickVideo([Device("HD Pro Webcam C920"), Device("Cam Link 4K")], "Live Gamer Ultra S" + Usb, "Live Gamer Ultra S"));

    [Fact]
    public void Gewaehlte_Karte_wird_am_anderen_USB_Anschluss_wiedergefunden()
    {
        var moved = Device("Live Gamer Ultra S", Usb.Replace("1a2b3c", "9f9f9f"));
        Assert.Equal(moved, DeviceChoice.PickVideo([Device("Cam Link 4K"), moved], "Live Gamer Ultra S" + Usb, "Live Gamer Ultra S"));
    }

    [Fact]
    public void Von_Hand_gewaehlte_Webcam_bleibt_gewaehlt()
    {
        var cam = Device("HD Pro Webcam C920");
        Assert.Equal(cam, DeviceChoice.PickVideo([Device("Live Gamer Ultra S"), cam], cam.Id, cam.Name));
    }

    static readonly AudioDevice Mic = new("1", "Mikrofon (HyperX QuadCast)");
    static readonly AudioDevice BrioMic = new("2", "Mikrofon (Logitech BRIO)");

    [Theory]
    [InlineData("Live Gamer Ultra S", "HDMI (Live Gamer Ultra S)")]
    [InlineData("Live Gamer Ultra S-Video", "Digitale Audioschnittstelle (Live Gamer Ultra S-Audio)")]
    [InlineData("AVerMedia Live Gamer ULTRA S", "HDMI/Line In (3- Live Gamer ULTRA S)")]
    [InlineData("Game Capture HD60 X", "Digital Audio Interface (2- Game Capture HD60 X)")]
    public void Ton_gehoert_zum_Bild(string video, string audio)
    {
        var card = new AudioDevice("3", audio);
        Assert.Equal(card, DeviceChoice.PickAudio(video, [Mic, BrioMic, card]));
    }

    [Fact]
    public void Von_zwei_Eingaengen_der_Karte_gewinnt_der_HDMI_Ton()
    {
        var line = new AudioDevice("5", "Line In (Live Gamer Ultra S)");
        var hdmi = new AudioDevice("6", "HDMI (Live Gamer Ultra S)");
        Assert.Equal(hdmi, DeviceChoice.PickAudio("Live Gamer Ultra S", [Mic, line, hdmi]));
    }

    [Theory]
    [InlineData("Live Gamer Ultra S")]
    [InlineData("USB Video")]
    [InlineData("")]
    public void Ohne_passenden_Ton_wird_nie_ein_fremdes_Mikrofon_genommen(string video)
    {
        Assert.Null(DeviceChoice.PickAudio(video, [Mic, BrioMic, new("4", "Mikrofon (USB Audio Device)")]));
        Assert.Null(DeviceChoice.PickAudio(video, []));
    }
}
