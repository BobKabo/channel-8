namespace Channel8.Logic.Ui;

/// <summary>Rechteck in echten Pixeln.</summary>
public readonly record struct PixelRect(int X, int Y, int Width, int Height)
{
    public int Right => X + Width;
    public int Bottom => Y + Height;

    /// <summary>Verschiebt und verkleinert so, dass es ganz in <paramref name="area"/> liegt.</summary>
    public PixelRect Into(PixelRect area)
    {
        var width = Math.Min(Width, area.Width);
        var height = Math.Min(Height, area.Height);
        return new(Math.Clamp(X, area.X, area.Right - width), Math.Clamp(Y, area.Y, area.Bottom - height), width, height);
    }
}

public static class PictureLayout
{
    /// <summary>
    /// Wo das Bildfenster in der Bühne liegt. Der Kern passt das Bild immer in sein Fenster ein,
    /// „Füllen“ und „1:1“ entstehen deshalb über ein Fenster, das größer oder kleiner als die Bühne ist.
    /// </summary>
    public static PixelRect Place(ScaleMode scale, int width, int height, VideoMode? mode)
    {
        width = Math.Max(1, width);
        height = Math.Max(1, height);
        if (scale == ScaleMode.Fit || mode is not { Width: > 0, Height: > 0 })
        {
            return new(0, 0, width, height);
        }

        var (pictureWidth, pictureHeight) = (mode.Width, mode.Height);
        if (scale == ScaleMode.Fill)
        {
            var factor = Math.Max((double)width / mode.Width, (double)height / mode.Height);
            pictureWidth = Math.Max(width, (int)Math.Round(mode.Width * factor));
            pictureHeight = Math.Max(height, (int)Math.Round(mode.Height * factor));
        }

        return new((width - pictureWidth) / 2, (height - pictureHeight) / 2, pictureWidth, pictureHeight);
    }
}
