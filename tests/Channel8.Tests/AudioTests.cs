using Channel8.Logic;

namespace Channel8.Tests;

public class VolumeCurveTests
{
    [Fact]
    public void Leise_ist_still_voll_ist_voll_und_dazwischen_steigt_es()
    {
        Assert.Equal(0f, VolumeCurve.Gain(0, false));
        Assert.Equal(1f, VolumeCurve.Gain(100, false), 1e-6f);
        for (int v = 1; v <= 100; v++) Assert.True(VolumeCurve.Gain(v, false) > VolumeCurve.Gain(v - 1, false));
        Assert.Equal(0f, VolumeCurve.Gain(100, true));
        Assert.Equal(0.25f, VolumeCurve.Gain(50, false), 1e-6f); // −12 dB
    }

    [Theory]
    [InlineData(-10)]
    [InlineData(500)]
    public void Nie_lauter_als_100_Prozent(int volume) => Assert.InRange(VolumeCurve.Gain(volume, false), 0f, 1f);
}

public class DriftControlTests
{
    /// <summary>Puffer als reine Rechnung: Eingang läuft um ppm schneller, der Regler liest schneller oder langsamer.</summary>
    [Theory]
    [InlineData(200)]
    [InlineData(-200)]
    [InlineData(0)]
    [InlineData(35)]
    public void Puffer_bleibt_vier_Stunden_am_Ziel(double ppm)
    {
        const double step = 0.01, target = 30;
        var control = new DriftControl();
        var random = new Random(8);
        double buffer = target, min = double.MaxValue, max = 0, correction = 0;
        for (int i = 0; i < 4 * 3600 / step; i++)
        {
            buffer += step * 1000 * ((1 + ppm * 1e-6) - (1 + correction));
            var measured = buffer + (random.NextDouble() - 0.5) * 10; // Blöcke von 10 ms verrauschen die Messung
            correction = control.Update(measured, target, step);
            Assert.InRange(correction, -0.003001, 0.003001);
            if (i * step > 120) { min = Math.Min(min, buffer); max = Math.Max(max, buffer); }
        }
        Assert.InRange(min, target - 5, target + 5);
        Assert.InRange(max, target - 5, target + 5);
        Assert.Equal(ppm, control.DriftPpm, 30.0);
    }

    [Fact]
    public void Gelernte_Drift_ueberlebt_einen_Neustart()
    {
        var control = new DriftControl();
        double buffer = 30, correction = 0;
        for (int i = 0; i < 360000; i++)
        {
            buffer += 10 * (150e-6 - correction);
            correction = control.Update(buffer, 30, 0.01);
        }
        control.Reset();
        Assert.Equal(150, control.DriftPpm, 30.0);
    }
}

public class ResamplerTests
{
    static float[] Sine(int frames, double hz, double rate)
    {
        var data = new float[frames * 2];
        for (int i = 0; i < frames; i++) data[2 * i] = data[2 * i + 1] = (float)(0.5 * Math.Sin(2 * Math.PI * hz * i / rate));
        return data;
    }

    [Theory]
    [InlineData(48000, 48000)]
    [InlineData(48000, 44100)]
    [InlineData(44100, 48000)]
    [InlineData(48000, 96000)]
    [InlineData(48000, 192000)]
    public void Ton_kommt_in_gleicher_Hoehe_und_sauber_heraus(int from, int to)
    {
        const double hz = 1000;
        double ratio = (double)from / to;
        var resampler = new Resampler(ratio);
        var input = Sine(from, hz, from);
        var output = new float[to];
        for (int i = 0; i < output.Length; i++)
        {
            double position = Resampler.Half + i * ratio;
            if (position + Resampler.Half + 1 >= from) break;
            output[i] = resampler.At(input, position).Left;
        }

        // Sinus gleicher Frequenz anpassen, der Rest ist Störung
        int start = to / 10, count = to / 2;
        double s = 0, c = 0, energy = 0;
        for (int i = start; i < start + count; i++)
        {
            double a = 2 * Math.PI * hz * i / to, y = output[i];
            s += y * Math.Sin(a); c += y * Math.Cos(a); energy += y * y;
        }
        double amplitude = 2 * Math.Sqrt(s * s + c * c) / count;
        double rest = Math.Max(energy / count - amplitude * amplitude / 2, 1e-12);
        double snr = 10 * Math.Log10(amplitude * amplitude / 2 / rest);
        Assert.Equal(0.5, amplitude, 0.01);
        Assert.True(snr > 60, $"Störabstand nur {snr:F0} dB");
    }
}

public class AudioPipeTests
{
    [Fact]
    public void Andere_Abtastrate_am_Kopfhoerer()
    {
        var pipe = new AudioPipe(48000, 44100);
        var (input, output) = (new float[960], new float[882]);
        for (int i = 0; i < 60000; i++) { pipe.Write(input); pipe.Read(output); }
        Assert.InRange(pipe.BufferMs, 5, 80);
        Assert.InRange(pipe.Dropouts, 0, 2);
    }

    [Fact]
    public void Aussetzer_erhoehen_das_Ziel_aber_nur_bis_zur_Grenze()
    {
        var pipe = new AudioPipe(48000, 48000);
        var (input, output) = (new float[960], new float[960]);
        for (int i = 0; i < 100; i++) { pipe.Write(input); pipe.Read(output); }
        double before = pipe.TargetMs;
        for (int hole = 0; hole < 30; hole++)
        {
            for (int i = 0; i < 20; i++) pipe.Read(output);
            for (int i = 0; i < 100; i++) { pipe.Write(input); pipe.Read(output); }
        }
        Assert.True(pipe.Dropouts > 0);
        Assert.True(pipe.TargetMs > before, $"Ziel blieb bei {before}");
        Assert.InRange(pipe.TargetMs, before, 61);
    }

    [Fact]
    public void Ohne_Eingang_kommt_Stille_und_nichts_Altes()
    {
        var pipe = new AudioPipe(48000, 48000) { Gain = 1 };
        var output = new float[960];
        Array.Fill(output, 0.7f);
        pipe.Read(output);
        Assert.All(output, x => Assert.Equal(0f, x));
        var loud = new float[960];
        Array.Fill(loud, 0.5f);
        for (int i = 0; i < 50; i++) { pipe.Write(loud); pipe.Read(output); }
        for (int i = 0; i < 50; i++) pipe.Read(output);
        Assert.All(output, x => Assert.Equal(0f, x));
    }

    [Fact]
    public void Rueckstau_wird_abgebaut_statt_fuer_immer_zu_verzoegern()
    {
        // Programm hing 2 s: der Ton darf danach nicht 2 s hinterherlaufen
        var pipe = new AudioPipe(48000, 48000);
        var (input, output) = (new float[960], new float[960]);
        for (int i = 0; i < 100; i++) { pipe.Write(input); pipe.Read(output); }
        for (int i = 0; i < 200; i++) pipe.Write(input);
        for (int i = 0; i < 200; i++) { pipe.Write(input); pipe.Read(output); }
        Assert.True(pipe.BufferMs < 150, $"noch {pipe.BufferMs:F0} ms");
    }

    [Theory]
    [InlineData(1)]
    [InlineData(100000)]
    public void Ungewoehnliche_Blockgroessen_gehen_gut(int frames)
    {
        var pipe = new AudioPipe(48000, 48000);
        for (int i = 0; i < 20; i++) { pipe.Write(new float[frames * 2]); pipe.Read(new float[frames * 2]); }
        pipe.Write([]);
        pipe.Read([]);
        Assert.True(double.IsFinite(pipe.BufferMs));
    }

    [Fact]
    public void Verzoegerung_wird_eingehalten()
    {
        var pipe = new AudioPipe(48000, 48000) { DelayMs = 200 };
        TwoClocks.Simulate(pipe, 0, 60, 30);
        Assert.Equal(200, pipe.BufferMs, 80.0);
        Assert.True(pipe.BufferMs >= 190, $"{pipe.BufferMs}");
        pipe.DelayMs = 0;
        TwoClocks.Simulate(pipe, 0, 60, 30);
        Assert.True(pipe.BufferMs < 80, $"{pipe.BufferMs}");
    }

    [Fact]
    public void Stumm_knackt_nicht_und_ist_schnell_still()
    {
        var pipe = new AudioPipe(48000, 48000) { Gain = 1 };
        var (input, output) = (new float[960], new float[960]);
        Array.Fill(input, 0.5f);
        for (int i = 0; i < 200; i++) { pipe.Write(input); pipe.Read(output); }
        Assert.Equal(0.5f, output[^1], 0.01f);
        pipe.Gain = 0;
        float last = output[^1];
        for (int i = 0; i < 5; i++)
        {
            pipe.Write(input); pipe.Read(output);
            for (int f = 0; f < 480; f++)
            {
                Assert.True(Math.Abs(output[2 * f] - last) < 0.01f, "Sprung im Ton");
                last = output[2 * f];
            }
        }
        Assert.Equal(0f, output[^1], 1e-4f);
    }

    [Fact]
    public void Lautester_Wert_zaehlt_vor_der_Lautstaerke_und_nur_einmal()
    {
        // Darauf baut der Hinweis „schwarz und still“: Stumm in Channel 8 ist keine Stille der Karte
        var pipe = new AudioPipe(48000, 48000) { Gain = 0 };
        pipe.Write([0.1f, -0.6f, 0.2f, 0f]);
        Assert.Equal(0.6f, pipe.TakePeak());
        Assert.Equal(0f, pipe.TakePeak());
    }
}

public class AudioPipeThreadTests
{
    [Fact]
    public async Task Schreiben_und_Lesen_aus_zwei_Threads()
    {
        // Rampe: links und rechts müssen immer gleich sein, sonst sind Frames zerrissen
        var pipe = new AudioPipe(48000, 48000) { Gain = 1 };
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(3));
        var writer = Task.Run(() =>
        {
            var random = new Random(1);
            var data = new float[2048];
            float x = 0;
            while (!stop.IsCancellationRequested)
            {
                int frames = random.Next(1, 1024);
                for (int i = 0; i < frames; i++) { x = (x + 0.001f) % 0.9f; data[2 * i] = data[2 * i + 1] = x; }
                pipe.Write(data.AsSpan(0, frames * 2));
                Thread.SpinWait(200);
            }
        });
        var reader = Task.Run(() =>
        {
            var random = new Random(2);
            var data = new float[2048];
            while (!stop.IsCancellationRequested)
            {
                int frames = random.Next(1, 1024);
                pipe.Read(data.AsSpan(0, frames * 2));
                for (int i = 0; i < frames; i++)
                {
                    Assert.Equal(data[2 * i], data[2 * i + 1]);
                    Assert.InRange(data[2 * i], -0.2f, 1.2f);
                }
            }
        });
        await Task.WhenAll(writer, reader).WaitAsync(TimeSpan.FromSeconds(20));
    }
}

static class TwoClocks
{
    /// <summary>Karte und Kopfhörer mit eigenen Uhren. Liefert die Anzahl Aussetzer nach der Einschwingzeit.</summary>
    public static (double Min, double Max, long Dropouts, double Ppm) Simulate(AudioPipe pipe, double ppm, double seconds, double settle, double jitterMs = 2, int block = 480)
    {
        var random = new Random(8);
        var input = new float[block * 2];
        var output = new float[block * 2];
        double nextWrite = 0, nextRead = 0.05, min = double.MaxValue, max = 0;
        long before = 0;
        bool settled = false;
        double cardTime = 0, ppmSum = 0;
        long reads = 0;
        while (nextRead < seconds)
        {
            if (nextWrite <= nextRead)
            {
                pipe.Write(input);
                cardTime += 0.01 / (1 + ppm * 1e-6);
                nextWrite = cardTime + random.NextDouble() * jitterMs / 1000;
                continue;
            }
            pipe.Read(output);
            nextRead += 0.01;
            if (nextRead < settle) continue;
            if (!settled) { settled = true; before = pipe.Dropouts; }
            min = Math.Min(min, pipe.BufferMs);
            max = Math.Max(max, pipe.BufferMs);
            ppmSum += pipe.DriftPpm;
            reads++;
        }
        // Mittelwert: Die 10-ms-Blöcke beider Seiten wandern gegeneinander, der Momentwert schwankt im Takt dieser Schwebung
        return (min, max, pipe.Dropouts - before, ppmSum / reads);
    }
}

/// <summary>Jeder Dauerlauf hat eine eigene Klasse, denn nur Klassen laufen bei xunit gleichzeitig.</summary>
public abstract class LongRun(double ppm, int rate, double seconds)
{
    [Fact]
    public void Stundenlang_mit_auseinanderlaufenden_Uhren()
    {
        var pipe = new AudioPipe(rate, rate);
        var (min, max, dropouts, measured) = TwoClocks.Simulate(pipe, ppm, seconds, 180, block: rate / 100);
        Assert.Equal(0, dropouts);
        Assert.InRange(pipe.TargetMs, 20, 61);
        Assert.True(min > 0, "Puffer lief leer");
        Assert.True(max < pipe.TargetMs + 25, $"Puffer wuchs auf {max:F0} ms bei Ziel {pipe.TargetMs:F0} ms");
        Assert.Equal(ppm, measured, 20.0);
    }
}

// Vier Stunden mit kleiner Abtastrate, sonst rechnet der Test minutenlang; der Regler kennt nur ms
public class LongRunFastCard() : LongRun(200, 4000, 4 * 3600);
public class LongRunSlowCard() : LongRun(-200, 4000, 4 * 3600);
public class LongRunFastCard48() : LongRun(200, 48000, 600);
public class LongRunSlowCard48() : LongRun(-200, 48000, 600);
