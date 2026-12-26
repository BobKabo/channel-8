namespace Channel8.Logic;

/// <summary>
/// Karte und Kopfhörer haben je eine eigene Uhr. Ohne Ausgleich läuft der Tonpuffer nach Minuten leer oder über.
/// Der Regler liest unhörbar schneller oder langsamer, damit der Puffer bei seinem Ziel bleibt.
/// </summary>
public sealed class DriftControl
{
    private const double MaxCorrection = 0.003;

    // Ein Fehler von 10 ms ist nach gut 10 s ausgeglichen. Das Verhältnis der beiden Werte verhindert Überschwingen
    private const double PerMs = 1e-4;
    private const double PerMsSecond = 2.5e-6;

    /// <summary>Der Puffer springt mit jedem Paket um bis zu 10 ms, geregelt wird nach dem Mittel.</summary>
    private const double SmoothingSeconds = 1;

    private double? _smoothed;
    private double _learned;

    /// <summary>Gelernter Unterschied der Uhren in Millionstel. Positiv = die Karte läuft schneller.</summary>
    public double DriftPpm => _learned * 1e6;

    /// <param name="seconds">Zeit seit dem letzten Aufruf.</param>
    /// <returns>Korrektur des Lesetempos, positiv = schneller lesen.</returns>
    public double Update(double bufferMs, double targetMs, double seconds)
    {
        _smoothed += (bufferMs - _smoothed) * Math.Min(1, seconds / SmoothingSeconds);
        _smoothed ??= bufferMs;
        var error = _smoothed.Value - targetMs;
        _learned = Math.Clamp(_learned + error * PerMsSecond * seconds, -MaxCorrection, MaxCorrection);
        return Math.Clamp(error * PerMs + _learned, -MaxCorrection, MaxCorrection);
    }

    /// <summary>Der Puffer wurde neu gefüllt. Die gelernte Drift bleibt, die Uhren sind ja dieselben.</summary>
    public void Reset() => _smoothed = null;
}
