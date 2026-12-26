namespace Channel8.Logic;

public static class VolumeCurve
{
    /// <summary>Quadratisch, weil das Ohr leise Unterschiede stärker hört: 50 % klingt etwa halb so laut (−12 dB).</summary>
    public static float Gain(int volume, bool muted)
    {
        var level = Math.Clamp(volume, 0, 100) / 100f;
        return muted ? 0 : level * level;
    }
}
