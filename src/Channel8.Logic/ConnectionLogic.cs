namespace Channel8.Logic;

public enum ConnectionAction { None, Open, Close }

/// <summary>
/// Entscheidet, wann die Karte geöffnet, geschlossen oder neu versucht wird, und welcher Status dabei gilt.
/// Zeiten sind Sekunden einer beliebigen, fortlaufenden Uhr. Nicht threadsicher.
/// </summary>
public sealed class ConnectionLogic
{
    private const double NoSignalAfter = 1;
    private const double FirstFrameTimeout = 5;
    private const double ReopenAfter = 30;
    private static readonly double[] RetryDelays = [1, 2, 5];

    private bool _open;

    /// <summary>Nach <see cref="Restart"/> ist die Karte noch offen, zählt aber nicht mehr.</summary>
    private bool _stale;

    private bool _suspended;
    private bool _deviceSeen;
    private bool _ranBefore;
    private bool _reopened;
    private int _failures;
    private double _nextTry;
    private double _openedAt;

    public EngineState State { get; private set; } = EngineState.Searching;
    public string? Detail { get; private set; }

    /// <summary>So oft kam das Bild von selbst wieder.</summary>
    public int Reconnects { get; private set; }

    /// <summary>Von vorne: Beim nächsten <see cref="Tick"/> wird sofort geöffnet, auch wenn schon etwas offen ist.</summary>
    public void Restart(double now)
    {
        State = EngineState.Searching;
        Detail = null;
        _stale |= _open;
        _open = _deviceSeen = _ranBefore = _reopened = false;
        _failures = 0;
        _nextTry = now;
    }

    /// <summary>Der PC geht schlafen: schließen und bis <see cref="Resume"/> geschlossen lassen.</summary>
    public void Suspend() => _suspended = true;

    public void Resume(double now)
    {
        _suspended = false;
        _failures = 0;
        _nextTry = now;
    }

    /// <summary>Das Öffnen ist gescheitert. Der Aufrufer hat die Karte schon wieder geschlossen.</summary>
    public void Fail(double now, EngineState reason, string? detail = null)
    {
        State = reason;
        Detail = detail;
        _open = _stale = false;
        _nextTry = now + RetryDelays[Math.Min(_failures++, RetryDelays.Length - 1)];
    }

    /// <summary>Regelmäßig aufrufen und die Antwort ausführen. „Open“ heißt: Altes schließen, neu öffnen.</summary>
    /// <param name="lastFrame">Wann das letzte Bild kam, null = seit dem Öffnen noch keins.</param>
    public ConnectionAction Tick(double now, bool devicePresent, double? lastFrame)
    {
        if (_suspended)
        {
            return Leave(EngineState.Searching);
        }

        // Solange Bilder kommen, ist die Karte da, egal was die Geräteliste sagt
        if (_open && now - lastFrame < NoSignalAfter)
        {
            if (_reopened)
            {
                Reconnects++;
                _reopened = false;
            }

            State = EngineState.Running;
            Detail = null;
            _deviceSeen = _ranBefore = true;
            _failures = 0;
            return ConnectionAction.None;
        }

        if (!devicePresent)
        {
            _nextTry = now;
            return Leave(_deviceSeen ? EngineState.DeviceLost : EngineState.NoDevice);
        }

        _deviceSeen = true;
        if (!_open)
        {
            return now >= _nextTry ? Open(now) : ConnectionAction.None;
        }

        if (State == EngineState.Running || now - _openedAt >= FirstFrameTimeout)
        {
            State = EngineState.NoSignal;
            Detail = null;
        }

        // Manche Karten bleiben nach einem Wechsel an der Konsole hängen, ein neuer Start löst das
        return State == EngineState.NoSignal && now - Math.Max(_openedAt, lastFrame ?? 0) >= ReopenAfter ? Open(now) : ConnectionAction.None;
    }

    private ConnectionAction Open(double now)
    {
        _open = true;
        _stale = false;
        _openedAt = now;
        _reopened = _ranBefore;

        // Bei einem neuen Versuch bleibt die Fehlermeldung stehen, sonst flackert sie alle paar Sekunden
        if (State is EngineState.Searching or EngineState.NoDevice or EngineState.DeviceLost)
        {
            State = EngineState.Starting;
        }

        return ConnectionAction.Open;
    }

    private ConnectionAction Leave(EngineState state)
    {
        State = state;
        Detail = null;
        var wasOpen = _open || _stale;
        _open = _stale = false;
        return wasOpen ? ConnectionAction.Close : ConnectionAction.None;
    }
}
