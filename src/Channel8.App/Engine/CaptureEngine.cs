using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Text;
using Channel8.Logic;
using Microsoft.Win32;
using ObsKit.NET.Sources;

namespace Channel8.Engine;

/// <summary>
/// Hält Karte, Bild und Ton am Laufen. Alles läuft auf einem eigenen Thread, der etwa viermal pro Sekunde nach dem Rechten sieht.
/// So blockiert die Oberfläche nie, auch wenn ein Treiber hängt.
/// </summary>
public sealed class CaptureEngine : ICaptureEngine
{
    private const double TickSeconds = 0.25;
    private const double DeviceScanSeconds = 1;
    private const double AudioRetrySeconds = 2;

    /// <summary>Leiser ist digitale Stille (etwa −66 dB).</summary>
    private const float Silence = 0.0005f;

    private readonly BlockingCollection<Action> _work = [];
    private readonly Thread _thread;
    private readonly ConnectionLogic _connection = new();
    private readonly ProtectionWatch _protection = new();
    private readonly HashSet<VideoMode> _brokenModes = [];

    // Ab hier nur auf dem eigenen Thread, außer was volatile ist
    private ObsCore? _obs;
    private volatile AudioPlayer? _audio;
    private volatile AppSettings _volumeSettings = new();
    private AppSettings _settings = new();
    private bool _started;
    private string? _startError;
    private double _refreshRate = 60;
    private (nint Window, int Width, int Height) _target;
    private double _nextScan;
    private double _nextAudioTry;
    private (string? Input, string Output)? _playing;
    private string? _audioError;
    private bool _awake;
    private VideoDevice? _device;
    private VideoMode? _mode;
    private bool _sourceHasAudio;
    private bool _sourceAudioBroken;
    private volatile int _opening; // Zählt jedes Öffnen, damit späte Protokollzeilen nicht das nächste treffen

    private volatile EngineStatus _status = new(EngineState.Searching);
    private volatile EngineStats _stats = new(0, 0, 0, 0, 0, 0, 0, 0);
    private volatile IReadOnlyList<VideoDevice> _videoDevices = [];
    private volatile IReadOnlyList<AudioDevice> _audioInputs = [];
    private volatile IReadOnlyList<AudioDevice> _audioOutputs = [];
    private volatile IReadOnlyList<VideoMode> _modes = [];
    private volatile string _technical = "";
    private bool _disposed;

    public CaptureEngine()
    {
        _thread = new Thread(Run) { IsBackground = true, Name = "Channel 8 Kern" };
        _thread.SetApartmentState(ApartmentState.MTA);
        _thread.Start();
    }

    public event Action<EngineStatus>? StatusChanged;
    public event Action? DevicesChanged;

    public EngineStatus Status => _status;
    public IReadOnlyList<VideoDevice> VideoDevices => _videoDevices;
    public IReadOnlyList<AudioDevice> AudioInputs => _audioInputs;
    public IReadOnlyList<AudioDevice> AudioOutputs => _audioOutputs;
    public IReadOnlyList<VideoMode> Modes => _modes;
    public EngineStats GetStats() => _stats;

    public void Attach(nint window, int width, int height) => Post(() =>
    {
        _target = (window, width, height);
        _obs?.Attach(window, width, height);
        _obs?.SetVideo(_mode, _refreshRate);
    });

    public void Resize(int width, int height) => Post(() =>
    {
        _target = _target with { Width = width, Height = height };
        _obs?.Resize(width, height);
    });

    public void MonitorChanged(double refreshRate) => Post(() =>
    {
        _refreshRate = refreshRate;
        _obs?.SetVideo(_mode, refreshRate);
    });

    public void Start(AppSettings settings)
    {
        _volumeSettings = settings;
        Post(() =>
        {
            _settings = settings;
            _started = true;
            _connection.Restart(ObsCore.Now);
            StartCore();
        });
    }

    public void Apply(AppSettings settings)
    {
        // Nicht hinten anstellen: Der Regler soll auch wirken, während die Karte gerade öffnet
        _volumeSettings = settings;
        SetVolume();
        Post(() =>
        {
            var old = _settings;
            _settings = settings;
            if (NeedsReopen(old, settings))
            {
                ForgetFailures();
                _connection.Restart(ObsCore.Now);
            }
        });
    }

    public void Retry() => Post(() =>
    {
        ForgetFailures();
        _connection.Restart(ObsCore.Now);
        _nextScan = _nextAudioTry = 0;
        if (_started)
        {
            StartCore();
        }
    });

    public string BuildReport()
    {
        var status = _status;
        var stats = _stats;
        var text = new StringBuilder();
        text.AppendLine($"Channel 8 {typeof(CaptureEngine).Assembly.GetName().Version?.ToString(3)}, {RuntimeInformation.OSDescription}");
        text.AppendLine($"Status: {status.State}, Gerät: {status.DeviceName ?? "keins"}, Format: {Describe(status.Mode)}{(status.Detail is null ? "" : $", {status.Detail}")}");
        text.AppendLine($"HDR: Eingang {(status.HdrInput ? "ja" : "nein")}, Monitor {(status.HdrOutput ? "ja" : "nein")}");
        text.AppendLine($"Bild: {stats.FramesPerSecond:0} fps, gezeichnet {stats.RenderFps:0.0} fps, verspätet {stats.LaggedFrames}, Abstand P99 {stats.FrameGapP99Ms:0.0} ms, neu verbunden {stats.Reconnects}x");
        text.AppendLine($"Ton: {(status.AudioRunning ? "läuft" : "aus")}, {status.AudioName ?? "kein Eingang"}, Puffer {stats.AudioBufferMs:0} ms, Drift {stats.AudioDriftPpm:0} ppm, Aussetzer {stats.AudioDropouts}");
        text.AppendLine(_technical);
        text.AppendLine($"Bildgeräte: {string.Join("; ", _videoDevices.Select(d => d.Name + (d.IsCaptureCard ? " (Karte)" : "")))}");
        text.AppendLine($"Toneingänge: {string.Join("; ", _audioInputs.Select(d => d.Name))}");
        text.AppendLine($"Formate: {string.Join(", ", _modes.Select(Describe))}");
        text.AppendLine().AppendLine("Protokoll:").Append(Log.Tail());
        return PrivacyFilter.Clean(text.ToString(), Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), Environment.UserName);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _work.CompleteAdding();

        // Hängt ein Treiber, endet das Programm trotzdem: Der Thread ist ein Hintergrund-Thread.
        // Kürzer als die 5 s, die ein neu gestartetes Channel 8 auf das alte wartet
        if (!_thread.Join(TimeSpan.FromSeconds(4)))
        {
            Log.Write("Der Kern ließ sich nicht sauber beenden");
        }
    }

    private void Post(Action action)
    {
        try
        {
            _work.Add(action);
        }
        catch (InvalidOperationException)
        {
            // Wird gerade beendet
        }
    }

    private void Run()
    {
        SystemEvents.PowerModeChanged += OnPowerChanged;
        double nextTick = 0;
        while (!_work.IsAddingCompleted)
        {
            var wait = Math.Clamp(nextTick - ObsCore.Now, 0, TickSeconds);
            if (_work.TryTake(out var action, TimeSpan.FromSeconds(wait)))
            {
                Guard(action);
            }

            if (ObsCore.Now >= nextTick && !_work.IsAddingCompleted)
            {
                Guard(Tick);
                nextTick = ObsCore.Now + TickSeconds;
            }
        }

        SystemEvents.PowerModeChanged -= OnPowerChanged;
        Guard(() => _audio?.Dispose());
        Guard(() => _obs?.Dispose());
        Native.KeepAwake(false);
    }

    private static void Guard(Action action)
    {
        try
        {
            action();
        }
        catch (Exception ex)
        {
            Log.Write($"Fehler im Kern: {ex}");
        }
    }

    private void StartCore()
    {
        if (_obs is not null)
        {
            return;
        }

        try
        {
            Log.Write($"Channel 8 {typeof(CaptureEngine).Assembly.GetName().Version?.ToString(3)}, {RuntimeInformation.OSDescription}");
            _startError = null;
            _obs = new ObsCore(OnObsLog);
            if (_target.Window != 0)
            {
                _obs.Attach(_target.Window, _target.Width, _target.Height);
            }
        }
        catch (Exception ex)
        {
            Log.Write($"OBS-Kern startet nicht: {ex}");
            _startError = ex.Message;
            Guard(() => _obs?.Dispose());
            _obs = null;
            return;
        }

        _audio = new AudioPlayer();
        SetVolume();
    }

    private void SetVolume()
    {
        var settings = _volumeSettings;
        _audio?.SetVolume(VolumeCurve.Gain(settings.Volume, settings.Muted), settings.AudioDelayMs);
    }

    private bool NeedsReopen(AppSettings old, AppSettings wanted)
    {
        if (old.BlackLevel != wanted.BlackLevel)
        {
            return true;
        }

        if (old.VideoDeviceId != wanted.VideoDeviceId && DeviceChoice.PickVideo(_videoDevices, wanted.VideoDeviceId, wanted.VideoDeviceName) != _device)
        {
            return true;
        }

        // Ton aus dem Bildgerät gibt es nur, wenn es damit geöffnet wurde
        if (old.AudioInputId is not null && wanted.AudioInputId is null && !_sourceHasAudio && FindInput() is null)
        {
            return true;
        }

        return (old.Mode != wanted.Mode || old.Hdr != wanted.Hdr)
            && (_obs?.Source is null || FormatChoice.Pick(_modes, wanted.Mode, wanted.Hdr, _brokenModes) != _mode);
    }

    private void Tick()
    {
        if (_obs is null)
        {
            if (_startError is not null)
            {
                Publish(new EngineStatus(EngineState.Failed, Detail: _startError));
            }

            return;
        }

        var now = ObsCore.Now;
        ScanDevices(now);

        // Offen zählt nur die offene Karte, auch wenn inzwischen eine andere da ist
        var open = _obs.Source is not null;
        var found = DeviceChoice.PickVideo(_videoDevices, _settings.VideoDeviceId, _settings.VideoDeviceName);
        var present = open ? _videoDevices.Contains(_device!) : found is not null;
        switch (_connection.Tick(now, present, _obs.Frames.Last))
        {
            case ConnectionAction.Close:
                CloseCard();
                break;
            case ConnectionAction.Open:
                // Nach einem Neustart mit anderer Auswahl ist noch die alte Karte offen
                if (found is null)
                {
                    CloseCard();
                    _connection.Restart(now);
                }
                else
                {
                    OpenCard(found);
                }

                break;
        }

        KeepAudio(now);
        WatchProtection(now);
        KeepAwake(_connection.State == EngineState.Running);
        Publish(now);
    }

    private void ScanDevices(double now)
    {
        var changed = false;
        if (now >= _nextScan)
        {
            _nextScan = now + DeviceScanSeconds;

            // Liest nur Namen aus der Registry und öffnet nichts
            var devices = WebcamCapture.ListDevices(includeVirtualDevices: true)
                .Select(d => new VideoDevice(d.DeviceId, d.Name, DeviceChoice.Classify(d.Name, d.DeviceId) == DeviceKind.Card)).ToList();
            if (!devices.SequenceEqual(_videoDevices))
            {
                _videoDevices = devices;
                changed = true;
                Log.Write($"Bildgeräte: {string.Join("; ", devices.Select(d => d.Name))}");
            }
        }

        if (_audio is { DevicesDirty: true } audio)
        {
            ReadAudioDevices(audio);
            _nextAudioTry = 0;
            if (!audio.Inputs.SequenceEqual(_audioInputs) || !audio.Outputs.SequenceEqual(_audioOutputs))
            {
                _audioInputs = audio.Inputs;
                _audioOutputs = audio.Outputs;
                changed = true;
            }
        }

        if (changed)
        {
            DevicesChanged?.Invoke();
        }
    }

    private static void ReadAudioDevices(AudioPlayer audio)
    {
        try
        {
            audio.ReadDevices();
        }
        catch (Exception ex)
        {
            // Beim nächsten Durchgang nochmal
            audio.DevicesDirty = true;
            Log.WriteOnce($"Tongeräte nicht lesbar: {ex.Message}");
        }
    }

    private void OpenCard(VideoDevice device)
    {
        CloseCard();
        try
        {
            if (Native.IsCameraBlocked())
            {
                _connection.Fail(ObsCore.Now, EngineState.AccessDenied);
                return;
            }

            if (device != _device || _modes.Count == 0)
            {
                // Nur bei einer anderen Karte: Sind die Formate nicht lesbar, kommt das hier bei jedem Versuch
                _sourceAudioBroken &= device == _device;
                _device = device;
                _brokenModes.Clear();
                _modes = ObsCore.ReadModes(device.Id);
                Log.Write($"Formate von {device.Name}: {string.Join(", ", _modes.Select(Describe))}");
            }

            _mode = FormatChoice.Pick(_modes, _settings.Mode, _settings.Hdr, _brokenModes);
            _sourceHasAudio = !_sourceAudioBroken && _settings.AudioInputId is null && FindInput() is null;
            Log.Write($"Öffne {device.Name}: {Describe(_mode)}{(_sourceHasAudio ? ", Ton über DirectShow" : "")}");
            _obs!.SetVideo(_mode, _refreshRate);
            _opening++;
            _obs.Open(device, _mode, _settings.BlackLevel, _sourceHasAudio);
        }
        catch (Exception ex)
        {
            Log.Write($"Öffnen gescheitert: {ex}");
            CloseCard();
            _connection.Fail(ObsCore.Now, EngineState.Failed, ex.Message);
        }
    }

    /// <summary>Beim nächsten Öffnen wieder alles versuchen.</summary>
    private void ForgetFailures()
    {
        _brokenModes.Clear();
        _sourceAudioBroken = false;
    }

    private void CloseCard()
    {
        // Zuerst der Ton, er kann an der Bildquelle hängen
        StopAudio();
        _obs!.Close();
        _protection.Reset();
    }

    /// <summary>Kommt von OBS-Threads.</summary>
    private void OnObsLog(string message)
    {
        Log.Write($"[OBS] {message}");
        if (ObsLog.Failure(message) is { } failure)
        {
            var opening = _opening;
            Post(() => OnOpenFailed(opening, failure, message));
        }
    }

    private void OnOpenFailed(int opening, EngineState failure, string message)
    {
        if (opening != _opening || _obs?.Source is null)
        {
            return;
        }

        // In der Automatik erst das nächstbeste Format versuchen, zuletzt die Vorgabe der Karte
        if (failure == EngineState.FormatFailed && _mode is not null && _mode != _settings.Mode)
        {
            _brokenModes.Add(_mode);
            OpenCard(_device!);
            return;
        }

        // OBS öffnet Bild und Ton zusammen: Scheitert der Ton, gäbe es auch kein Bild. Deshalb einmal ohne Ton versuchen
        if (failure != EngineState.FormatFailed && _sourceHasAudio)
        {
            _sourceAudioBroken = true;
            OpenCard(_device!);
            return;
        }

        // Geht auch die Vorgabe nicht, liegt es nicht am Format. Sonst liefe die Karte nachher bis zum Neustart in der Vorgabe statt im besten
        ForgetFailures();
        CloseCard();
        _connection.Fail(ObsCore.Now, failure, message.Trim());
    }

    /// <summary>Der gewählte Toneingang, solange er da ist, sonst der passende zur Karte.</summary>
    private AudioDevice? FindInput() =>
        _audioInputs.FirstOrDefault(i => i.Id == _settings.AudioInputId) ?? DeviceChoice.PickAudio(_device?.Name ?? "", _audioInputs);

    private void KeepAudio(double now)
    {
        if (_audio is not { } audio)
        {
            return;
        }

        var input = _settings.AudioInputId == "" ? null : FindInput();
        var output = _audioOutputs.FirstOrDefault(o => o.Id == _settings.AudioOutputId)?.Id ?? audio.DefaultOutputId;
        var hasInput = input is not null || (_sourceHasAudio && _settings.AudioInputId != "");
        if (_obs!.Source is not { } source || !hasInput || output is null)
        {
            StopAudio();
            return;
        }

        var wanted = (input?.Id, output);
        if ((wanted == _playing && !audio.Failed) || now < _nextAudioTry)
        {
            return;
        }

        _nextAudioTry = now + AudioRetrySeconds;
        _playing = wanted;
        try
        {
            if (input is not null)
            {
                audio.Start(input.Id, output);
            }
            else
            {
                audio.Start(source, output);
            }

            _audioError = null;
            Log.Write($"Ton: {input?.Name ?? "aus dem Bildgerät"}, {audio.Description}");
        }
        catch (Exception ex)
        {
            _playing = null;
            var error = $"Ton: {ex.Message}";
            if (error != _audioError)
            {
                _audioError = error;
                Log.Write($"Ton startet nicht: {ex.Message} (0x{ex.HResult:X8})");
            }
        }
    }

    private void StopAudio()
    {
        if (_playing is not null)
        {
            _audio?.Stop();
            _playing = null;
        }

        _audioError = null;
    }

    private void WatchProtection(double now)
    {
        var peak = _audio?.Pipe?.TakePeak() ?? 0;
        if (_connection.State != EngineState.Running || _audio?.IsRunning != true)
        {
            _protection.Reset();
        }
        else if (_protection.Update(now, peak < Silence))
        {
            _protection.Checked(now, _obs!.IsBlack());
        }
    }

    private void KeepAwake(bool on)
    {
        if (on != _awake)
        {
            _awake = on;
            Native.KeepAwake(on);
        }
    }

    private void Publish(double now)
    {
        var state = _connection.State;
        var pipe = _audio?.Pipe;
        var open = _obs!.Source is not null;
        var performance = ObsCore.Performance;
        _stats = new EngineStats(_obs.Frames.Fps(now), performance.ActiveFps, performance.LaggedFrames, _obs.Frames.GapP99Ms,
            pipe?.BufferMs ?? 0, pipe?.DriftPpm ?? 0, _audio?.Dropouts ?? 0, _connection.Reconnects);
        _technical = $"OBS {ObsCore.Version}, Monitor {_refreshRate:0.##} Hz, Ton {_audio?.Description}, Ziel {pipe?.TargetMs ?? 0:0} ms";
        if (state == EngineState.DeviceLost)
        {
            _modes = [];
            ForgetFailures();
        }

        Publish(new EngineStatus(state, state == EngineState.NoDevice ? null : _device?.Name ?? _settings.VideoDeviceName, open ? _mode : null,
            open && _mode?.IsHdr == true, _obs.IsDisplayHdr, _audio?.IsRunning == true,
            _playing is not { } playing ? null : _audioInputs.FirstOrDefault(i => i.Id == playing.Input)?.Name ?? _device?.Name,
            _connection.Detail ?? _audioError) { MaybeProtected = _protection.MaybeProtected });
    }

    private void Publish(EngineStatus status)
    {
        if (status == _status)
        {
            return;
        }

        if (status.State != _status.State)
        {
            Log.Write($"Status: {status.State}{(status.Detail is null ? "" : $" ({status.Detail})")}");
        }

        _status = status;
        StatusChanged?.Invoke(status);
    }

    /// <summary>Vor dem Schlafen die Karte loslassen, viele Treiber überstehen das sonst nicht. Kommt von einem Windows-Thread.</summary>
    private void OnPowerChanged(object sender, PowerModeChangedEventArgs e)
    {
        if (e.Mode == PowerModes.Resume)
        {
            Post(() => _connection.Resume(ObsCore.Now));
        }
        else if (e.Mode == PowerModes.Suspend)
        {
            // Windows wartet nur kurz auf uns
            var closed = new ManualResetEventSlim();
            Post(() =>
            {
                _connection.Suspend();
                Tick();
                if (_obs is not null)
                {
                    CloseCard();
                }

                closed.Set();
            });
            closed.Wait(TimeSpan.FromSeconds(1.5));
        }
    }

    private static string Describe(VideoMode? mode) => mode is null ? "Vorgabe der Karte" : $"{mode.Width}x{mode.Height} {mode.Fps:0.##} {mode.Pixel}";
}
