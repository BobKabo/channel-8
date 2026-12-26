namespace Channel8.Logic;

/// <summary>
/// Puffer zwischen Toneingang und Tonausgang (Stereo, float). Gleicht die Uhren aus und regelt Lautstärke und Verzögerung.
/// Schreiben und Lesen dürfen auf verschiedenen Threads laufen.
/// </summary>
public sealed class AudioPipe
{
    private const double SmallestTargetMs = 25;
    private const double LargestTargetMs = 60;
    private const double TargetStepMs = 10;

    /// <summary>So viel mehr als das Ziel darf sich stauen, bevor übersprungen statt ausgeglichen wird.</summary>
    private const double MaxExcessMs = 60;
    private const double VolumeRampSeconds = 0.02;
    private const double FadeSeconds = 0.005;

    private readonly Lock _gate = new();
    private readonly DriftControl _drift = new();
    private readonly Resampler _resampler;
    private readonly int _inputRate;
    private readonly int _outputRate;

    // _position und _end zählen Abtastwerte je Kanal ab Anfang von _data
    private readonly float[] _data;
    private double _position = Resampler.Half;
    private int _end = Resampler.Half;

    private double _baseTargetMs = SmallestTargetMs;
    private int _delayMs;
    private bool _waiting = true;
    private bool _delayChanged;
    private float _gain;
    private float _currentGain;
    private float _peak;
    private long _dropouts;

    public AudioPipe(int inputRate, int outputRate)
    {
        _inputRate = inputRate;
        _outputRate = outputRate;
        _resampler = new Resampler((double)inputRate / outputRate);
        _data = new float[inputRate * 2]; // 1 s
    }

    /// <summary>Verstärkung 0 bis 1, wird in 20 ms angefahren, damit es nicht knackt.</summary>
    public float Gain
    {
        get { lock (_gate) { return _gain; } }
        set { lock (_gate) { _gain = value; } }
    }

    /// <summary>Zusätzliche Verzögerung, 0 bis 200 ms.</summary>
    public int DelayMs
    {
        get { lock (_gate) { return _delayMs; } }
        set
        {
            lock (_gate)
            {
                _delayChanged |= value != _delayMs;
                _delayMs = value;
            }
        }
    }

    public double BufferMs { get { lock (_gate) { return BufferedMs; } } }
    public double TargetMs { get { lock (_gate) { return CurrentTargetMs; } } }
    public double DriftPpm { get { lock (_gate) { return _drift.DriftPpm; } } }

    /// <summary>So oft war der Puffer leer oder übergelaufen.</summary>
    public long Dropouts { get { lock (_gate) { return _dropouts; } } }

    private double BufferedMs => (_end - _position - Resampler.Half) * 1000 / _inputRate;
    private double CurrentTargetMs => _baseTargetMs + _delayMs;

    /// <summary>Lautester Eingangswert seit dem letzten Aufruf, unabhängig von der Lautstärke.</summary>
    public float TakePeak()
    {
        lock (_gate)
        {
            var peak = _peak;
            _peak = 0;
            return peak;
        }
    }

    public void Write(ReadOnlySpan<float> stereo)
    {
        lock (_gate)
        {
            foreach (var value in stereo)
            {
                _peak = Math.Max(_peak, Math.Abs(value));
            }

            var capacity = _data.Length / 2;
            var frames = stereo.Length / 2;
            if (frames > capacity - _end)
            {
                MakeRoom(frames);
            }

            if (frames > capacity - _end)
            {
                return; // Mehr als eine Sekunde am Stück: unbrauchbar
            }

            stereo[..(frames * 2)].CopyTo(_data.AsSpan(_end * 2));
            _end += frames;
        }
    }

    /// <summary>Füllt immer alles, notfalls mit Stille.</summary>
    public void Read(Span<float> stereo)
    {
        lock (_gate)
        {
            stereo.Clear();
            var target = CurrentTargetMs;
            var starting = _waiting;
            if (_waiting)
            {
                if (BufferedMs < target)
                {
                    return;
                }

                _position = _end - Resampler.Half - target * _inputRate / 1000;
                _drift.Reset();
                _waiting = _delayChanged = false;
            }

            var frames = stereo.Length / 2;
            var step = (double)_inputRate / _outputRate * (1 + _drift.Update(BufferedMs, target, (double)frames / _outputRate));
            var available = Math.Max(0, (int)((_end - Resampler.Half - _position) / step));
            var empty = available < frames;
            var overfull = BufferedMs > target + MaxExcessMs;

            // Statt mitten im Ton abzubrechen: diesen Block ausblenden, neu füllen oder überspringen, dann wieder einblenden
            _waiting = empty || overfull || _delayChanged;
            Render(stereo[..(Math.Min(frames, available) * 2)], step, fadeIn: starting, fadeOut: _waiting);
            if (empty)
            {
                _baseTargetMs = Math.Min(_baseTargetMs + TargetStepMs, LargestTargetMs);
            }

            if (empty || (overfull && !_delayChanged))
            {
                _dropouts++;
            }
        }
    }

    private void Render(Span<float> stereo, double step, bool fadeIn, bool fadeOut)
    {
        var frames = stereo.Length / 2;
        var fade = Math.Max(1, Math.Min(frames, (int)(FadeSeconds * _outputRate)));
        var ramp = (float)(1 / (VolumeRampSeconds * _outputRate));
        for (var i = 0; i < frames; i++)
        {
            _currentGain += Math.Clamp(_gain - _currentGain, -ramp, ramp);
            var gain = _currentGain;
            if (fadeIn && i < fade)
            {
                gain *= (float)i / fade;
            }

            if (fadeOut && frames - 1 - i < fade)
            {
                gain *= (float)(frames - 1 - i) / fade;
            }

            var (left, right) = _resampler.At(_data, _position);
            stereo[2 * i] = left * gain;
            stereo[2 * i + 1] = right * gain;
            _position += step;
        }
    }

    /// <summary>Schiebt Ungelesenes nach vorne. Reicht das nicht, liest niemand mehr und das Älteste fliegt raus.</summary>
    private void MakeRoom(int frames)
    {
        var keep = Math.Clamp(_data.Length / 2 - frames, 0, _end - (int)_position + Resampler.Half);
        var start = _end - keep;
        Array.Copy(_data, start * 2, _data, 0, keep * 2);
        _position = Math.Max(_position - start, Resampler.Half);
        _end = keep;
    }
}
