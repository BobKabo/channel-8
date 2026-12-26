namespace Channel8.Logic;

/// <summary>Lange schwarz und still deutet auf Kopierschutz (HDCP) hin. Prüft nur bei Stille, weil ein Bild zu holen Zeit auf der Grafikkarte kostet.</summary>
public sealed class ProtectionWatch
{
    private const double SilentBeforeCheck = 5;
    private const double HintAfter = 10;
    private const double RecheckBlack = 5;
    private const double RecheckVisible = 10;

    private double? _silentSince;
    private double? _blackSince;
    private double _nextCheck;

    public bool MaybeProtected { get; private set; }

    /// <summary>true = jetzt ein Bild prüfen und <see cref="Checked"/> aufrufen.</summary>
    public bool Update(double now, bool silent)
    {
        if (!silent)
        {
            Reset();
            return false;
        }

        _silentSince ??= now;
        return now - _silentSince >= SilentBeforeCheck && now >= _nextCheck;
    }

    public void Checked(double now, bool black)
    {
        _blackSince = black ? _blackSince ?? now : null;
        MaybeProtected = now - _blackSince >= HintAfter;
        _nextCheck = now + (black ? RecheckBlack : RecheckVisible);
    }

    public void Reset()
    {
        _silentSince = _blackSince = null;
        _nextCheck = 0;
        MaybeProtected = false;
    }
}
