namespace Channel8.Logic.Ui;

public static class Labels
{
    /// <summary>„1080p120“, bei ungewöhnlichem Seitenverhältnis „1920×1200 60“.</summary>
    public static string ShortMode(VideoMode mode)
    {
        var fps = Math.Round(mode.Fps);
        return mode.Width * 9 == mode.Height * 16 ? $"{mode.Height}p{fps}" : $"{mode.Width}×{mode.Height} {fps}";
    }

    public static string Percent(int value) => Translation.T($"{value} %", $"{value}%");

    /// <summary>Wie <see cref="ShortMode"/>, dazu das Pixelformat.</summary>
    public static string Mode(VideoMode mode) => $"{ShortMode(mode)} · {(mode.IsHdr ? "HDR" : mode.Pixel)}";
}
