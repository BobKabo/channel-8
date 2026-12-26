namespace Channel8.Logic;

/// <summary>Liest Stereo-Ton an beliebigen Stellen zwischen zwei Abtastwerten (gefensterter Sinc), ohne die Höhen zu dämpfen.</summary>
public sealed class Resampler
{
    /// <summary>So viele Werte braucht jede Stelle davor und danach.</summary>
    public const int Half = 16;
    private const int Taps = 2 * Half;
    private const int Phases = 256;

    private readonly float[] _table = new float[(Phases + 1) * Taps];

    /// <param name="step">Eingangsrate durch Ausgangsrate. Über 1 werden Töne weggefiltert, die der Ausgang nicht darstellen kann.</param>
    public Resampler(double step)
    {
        var cutoff = Math.Min(1, 1 / step);
        for (var phase = 0; phase <= Phases; phase++)
        {
            var row = _table.AsSpan(phase * Taps, Taps);
            double sum = 0;
            for (var tap = 0; tap < Taps; tap++)
            {
                var x = tap - (Half - 1) - (double)phase / Phases;
                var window = 0.42 + 0.5 * Math.Cos(Math.PI * x / Half) + 0.08 * Math.Cos(2 * Math.PI * x / Half);
                var value = x == 0 ? cutoff : Math.Sin(Math.PI * cutoff * x) / (Math.PI * x);
                row[tap] = (float)(value * window);
                sum += row[tap];
            }

            for (var tap = 0; tap < Taps; tap++)
            {
                row[tap] /= (float)sum;
            }
        }
    }

    /// <param name="stereo">Links und rechts abwechselnd. Rund um <paramref name="position"/> müssen <see cref="Half"/> Werte vorhanden sein.</param>
    /// <param name="position">Stelle in Abtastwerten je Kanal.</param>
    public (float Left, float Right) At(ReadOnlySpan<float> stereo, double position)
    {
        var whole = (int)position;
        var phase = (position - whole) * Phases;
        var row = (int)phase;
        var blend = (float)(phase - row);
        var near = _table.AsSpan(row * Taps, Taps);
        var next = _table.AsSpan((row + 1) * Taps, Taps);
        var source = stereo.Slice((whole - Half + 1) * 2, Taps * 2);

        float left = 0, right = 0;
        for (var tap = 0; tap < Taps; tap++)
        {
            var weight = near[tap] + (next[tap] - near[tap]) * blend;
            left += source[2 * tap] * weight;
            right += source[2 * tap + 1] * weight;
        }

        return (left, right);
    }
}
