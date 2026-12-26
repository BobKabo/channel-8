namespace Channel8.Logic;

/// <summary>Merkt sich, wann die letzten Bilder kamen. Threadsicher, denn OBS meldet Bilder auf seinem eigenen Thread.</summary>
public sealed class FrameStats
{
    private readonly Lock _gate = new();
    private readonly double[] _times = new double[600];
    private long _count;

    /// <summary>Zeit des letzten Bilds in Sekunden, null = noch keins.</summary>
    public double? Last { get { lock (_gate) { return _count == 0 ? null : _times[(_count - 1) % _times.Length]; } } }

    /// <summary>99 % der Abstände zwischen zwei Bildern sind höchstens so lang.</summary>
    public double GapP99Ms
    {
        get
        {
            var times = Recent();
            if (times.Length < 2)
            {
                return 0;
            }

            var gaps = times.Zip(times.Skip(1), (a, b) => b - a).Order().ToArray();
            return gaps[(int)Math.Ceiling(gaps.Length * 0.99) - 1] * 1000;
        }
    }

    public void Add(double now)
    {
        lock (_gate)
        {
            _times[_count++ % _times.Length] = now;
        }
    }

    /// <summary>Bilder in der letzten Sekunde.</summary>
    public double Fps(double now) => Recent().Count(t => t > now - 1);

    public void Reset()
    {
        lock (_gate)
        {
            _count = 0;
        }
    }

    private double[] Recent()
    {
        lock (_gate)
        {
            var length = (int)Math.Min(_count, _times.Length);
            var times = new double[length];
            for (var i = 0; i < length; i++)
            {
                times[i] = _times[(_count - length + i) % _times.Length];
            }

            return times;
        }
    }
}
