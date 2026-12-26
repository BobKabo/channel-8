using System.Runtime.InteropServices;
using Channel8.Logic;
using NAudio.CoreAudioApi;
using NAudio.Wave;
using ObsKit.NET.Audio;
using ObsKit.NET.Sources;

namespace Channel8.Engine;

/// <summary>Spielt den Ton der Karte. Aufnahme und Ausgabe laufen auf eigenen Threads von NAudio, dazwischen liegt eine <see cref="AudioPipe"/>.</summary>
internal sealed class AudioPlayer : IDisposable
{
    /// <summary>Gilt nur, wenn das Gerät den kürzeren Takt von Windows nicht kann.</summary>
    private const int FallbackLatencyMs = 20;

    private readonly MMDeviceEnumerator _devices = new();
    private readonly MMDeviceNotificationClient _notifications;

    private MMDevice? _input;
    private MMDevice? _output;
    private WasapiRecorder? _recorder;
    private WasapiPlayer? _player;
    private SourceAudioSubscription? _embedded;
    private volatile AudioPipe? _pipe;
    private volatile bool _failed;
    private double _lastData;
    private long _oldDropouts;
    private float _gain;
    private int _delayMs;

    public AudioPlayer()
    {
        // Windows hält beim Melden eine Sperre, deshalb hier nur merken
        _notifications = _devices.CreateNotificationClient(false);
        _notifications.DeviceAdded += (_, _) => DevicesDirty = true;
        _notifications.DeviceRemoved += (_, _) => DevicesDirty = true;
        _notifications.DeviceStateChanged += (_, _) => DevicesDirty = true;
        _notifications.DefaultDeviceChanged += (_, _) => DevicesDirty = true;
    }

    /// <summary>Geräteliste oder Standardgerät hat sich geändert, <see cref="ReadDevices"/> aufrufen.</summary>
    public volatile bool DevicesDirty = true;

    public IReadOnlyList<AudioDevice> Inputs { get; private set; } = [];
    public IReadOnlyList<AudioDevice> Outputs { get; private set; } = [];
    public string? DefaultOutputId { get; private set; }

    public AudioPipe? Pipe => _pipe;

    /// <summary>Ein Gerät ist mitten im Betrieb ausgefallen.</summary>
    public bool Failed => _failed;

    public bool IsRunning => _pipe is not null && !_failed && ObsCore.Now - Volatile.Read(ref _lastData) < 1;

    public long Dropouts => _oldDropouts + (_pipe?.Dropouts ?? 0);

    /// <summary>Technische Angaben für den Bericht.</summary>
    public string Description { get; private set; } = "aus";

    /// <summary>Darf von jedem Thread kommen und wirkt sofort.</summary>
    public void SetVolume(float gain, int delayMs)
    {
        Volatile.Write(ref _gain, gain);
        Volatile.Write(ref _delayMs, delayMs);
        if (_pipe is { } pipe)
        {
            pipe.Gain = gain;
            pipe.DelayMs = delayMs;
        }
    }

    public void ReadDevices()
    {
        DevicesDirty = false;
        Inputs = List(DataFlow.Capture);
        Outputs = List(DataFlow.Render);
        DefaultOutputId = null;
        if (_devices.TryGetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia, out var standard))
        {
            using (standard)
            {
                DefaultOutputId = standard.ID;
            }
        }
    }

    private List<AudioDevice> List(DataFlow flow)
    {
        var list = new List<AudioDevice>();
        foreach (var device in _devices.EnumerateAudioEndPoints(flow, DeviceState.Active))
        {
            using (device)
            {
                try
                {
                    list.Add(new AudioDevice(device.ID, device.FriendlyName));
                }
                catch (COMException ex)
                {
                    // Gerade abgezogen
                    Log.Write($"Tongerät übersprungen: {ex.Message}");
                }
            }
        }

        return list;
    }

    /// <summary>Ton aus einem Toneingang von Windows.</summary>
    public void Start(string inputId, string outputId)
    {
        Start(outputId, () =>
        {
            _input = _devices.GetDevice(inputId);
            WaveFormat mix;
            using (var client = _input.CreateAudioClient())
            {
                mix = client.MixFormat;
            }

            var builder = new WasapiRecorderBuilder().WithDevice(_input).WithBufferLength(FallbackLatencyMs).WithMmcssThreadPriority("Pro Audio");

            // Den kurzen Takt gibt es nur im Format des Geräts. Alles außer Stereo rechnet Windows um
            _recorder = mix is { Channels: 2, BitsPerSample: 32 }
                ? builder.WithLowLatency(false).Build()
                : builder.WithFormat(WaveFormat.CreateIeeeFloatWaveFormat(mix.SampleRate, 2)).Build();
            return mix.SampleRate;
        }, pipe =>
        {
            _recorder!.DataAvailable += (data, _, _, _) => Receive(pipe, MemoryMarshal.Cast<byte, float>(data));
            _recorder.RecordingStopped += OnStopped;
            _recorder.StartRecording();
            Description = $"WASAPI {_recorder.WaveFormat.SampleRate} Hz, {_recorder.LatencyMilliseconds} ms";
        });
    }

    /// <summary>Ausweg für Karten ohne eigenen Toneingang: OBS liefert den Ton aus dem Bildgerät.</summary>
    public void Start(Source source, string outputId)
    {
        Start(outputId, () => ObsCore.AudioRate, pipe =>
        {
            var stereo = new float[4096];
            _embedded = source.SubscribeAudio((in RawAudioFrame frame, bool _) =>
            {
                var left = frame.GetFloatPlane(0);
                var right = frame.Channels > 1 ? frame.GetFloatPlane(1) : left;
                if (stereo.Length < left.Length * 2)
                {
                    stereo = new float[left.Length * 2];
                }

                for (var i = 0; i < left.Length; i++)
                {
                    stereo[2 * i] = left[i];
                    stereo[2 * i + 1] = right[i];
                }

                Receive(pipe, stereo.AsSpan(0, left.Length * 2));
            });
            Description = $"DirectShow {ObsCore.AudioRate} Hz";
        });
    }

    private void Start(string outputId, Func<int> openInput, Action<AudioPipe> startInput)
    {
        Stop();
        try
        {
            var inputRate = openInput();
            _output = _devices.GetDevice(outputId);
            _player = new WasapiPlayerBuilder().WithDevice(_output).WithSharedMode().WithEventSync()
                .WithLatency(FallbackLatencyMs).WithLowLatency(false).WithMmcssThreadPriority("Pro Audio").Build();
            var outputRate = _player.DeviceMixFormat.SampleRate;

            var pipe = new AudioPipe(inputRate, outputRate);
            _pipe = pipe;
            SetVolume(Volatile.Read(ref _gain), Volatile.Read(ref _delayMs));
            _player.PlaybackStopped += OnStopped;
            _player.Init(new PipeReader(pipe, outputRate));
            _player.Play();
            startInput(pipe);
            Description += $" -> {outputRate} Hz, {_player.LatencyMilliseconds} ms{(_player.LowLatencyActive ? "" : $" (normal: {_player.LowLatencyUnavailableReason})")}";
        }
        catch
        {
            Stop();
            throw;
        }
    }

    private void Receive(AudioPipe pipe, ReadOnlySpan<float> stereo)
    {
        pipe.Write(stereo);
        Volatile.Write(ref _lastData, ObsCore.Now);
    }

    private void OnStopped(object? sender, StoppedEventArgs e)
    {
        Log.Write($"Ton angehalten: {e.Exception?.Message ?? "ohne Angabe"}");
        _failed = true;
    }

    public void Stop()
    {
        _embedded?.Dispose();
        _embedded = null;
        if (_recorder is not null)
        {
            _recorder.RecordingStopped -= OnStopped;
            _recorder.Dispose();
            _recorder = null;
        }

        if (_player is not null)
        {
            _player.PlaybackStopped -= OnStopped;
            _player.Dispose();
            _player = null;
        }

        _input?.Dispose();
        _input = null;
        _output?.Dispose();
        _output = null;
        _oldDropouts += _pipe?.Dropouts ?? 0;
        _pipe = null;
        _failed = false;
        Description = "aus";
    }

    public void Dispose()
    {
        Stop();
        _notifications.Dispose();
        _devices.Dispose();
    }

    private sealed class PipeReader(AudioPipe pipe, int rate) : IWaveProvider
    {
        public WaveFormat WaveFormat { get; } = WaveFormat.CreateIeeeFloatWaveFormat(rate, 2);

        public int Read(Span<byte> buffer)
        {
            pipe.Read(MemoryMarshal.Cast<byte, float>(buffer));
            return buffer.Length;
        }
    }
}
