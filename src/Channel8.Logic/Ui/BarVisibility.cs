namespace Channel8.Logic.Ui;

/// <summary>Warum die Leiste gerade stehen bleibt.</summary>
[Flags]
public enum BarHold { None = 0, PointerOnBar = 1, Menu = 2, Keyboard = 4, Panel = 8, NoPicture = 16 }

/// <summary>Wann Titelzeile, Leiste und Mauszeiger zu sehen sind. Die Zeit kommt von außen, damit es testbar bleibt.</summary>
public sealed class BarVisibility
{
    public const int MovePixels = 4;
    public static readonly TimeSpan HideAfter = TimeSpan.FromSeconds(2);

    // Eine Maus, die auf dem Tisch zittert, soll sich nicht über Minuten zu 4 Pixeln aufsummieren
    private static readonly TimeSpan MoveWindow = TimeSpan.FromMilliseconds(500);

    private (int X, int Y, TimeSpan At)? _anchor;
    private TimeSpan _lastActivity;

    public bool Visible { get; private set; }
    public BarHold Hold { get; private set; }

    /// <summary>Position in echten Pixeln. true = <see cref="Visible"/> hat sich geändert.</summary>
    public bool MouseMoved(int x, int y, TimeSpan now)
    {
        if (_anchor is not { } anchor || now - anchor.At > MoveWindow)
        {
            _anchor = (x, y, now);
            return false;
        }

        if (Math.Abs(x - anchor.X) < MovePixels && Math.Abs(y - anchor.Y) < MovePixels)
        {
            return false;
        }

        _anchor = (x, y, now);
        return Show(now);
    }

    /// <summary>Ein Grund zeigt die Leiste sofort. Fällt er weg, laufen die 2 Sekunden neu.</summary>
    public bool SetHold(BarHold reason, bool on, TimeSpan now)
    {
        if (Hold.HasFlag(reason) == on)
        {
            return false;
        }

        Hold = on ? Hold | reason : Hold & ~reason;
        _lastActivity = now;
        return on && Show(now);
    }

    public bool Show(TimeSpan now)
    {
        _lastActivity = now;
        var changed = !Visible;
        Visible = true;
        return changed;
    }

    public bool Tick(TimeSpan now)
    {
        if (!Visible || Hold != BarHold.None || now - _lastActivity < HideAfter)
        {
            return false;
        }

        Visible = false;
        return true;
    }
}
