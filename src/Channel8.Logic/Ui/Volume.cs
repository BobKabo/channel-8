namespace Channel8.Logic.Ui;

public static class Volume
{
    /// <summary>Lautstärke nach <paramref name="steps"/> Rasten, 5 % oder fein 1 % je Raste.</summary>
    public static int Change(int current, int steps, bool fine) => Math.Clamp(current + steps * (fine ? 1 : 5), 0, 100);
}

/// <summary>Manche Mäuse und Touchpads schicken Bruchteile einer Raste (120). Hier werden daraus ganze.</summary>
public sealed class WheelSteps
{
    private const int Notch = 120;
    private int _rest;

    public int Add(int delta)
    {
        // Richtungswechsel wirkt sofort, ohne erst den alten Rest abzubauen
        if (Math.Sign(delta) != Math.Sign(_rest))
        {
            _rest = 0;
        }

        _rest += delta;
        var steps = _rest / Notch;
        _rest %= Notch;
        return steps;
    }
}
