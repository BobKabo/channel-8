using System.Windows;
using System.Windows.Threading;
using Channel8.Logic;

namespace Channel8.Ui;

/// <summary>Kern und Einstellungen für alle Fenster. Änderungen wirken sofort, gespeichert wird kurz danach.</summary>
internal sealed class Session : IDisposable
{
    private readonly SettingsStore _store;
    private readonly DispatcherTimer _save = new() { Interval = TimeSpan.FromMilliseconds(500) };

    public Session(ICaptureEngine engine, SettingsStore store)
    {
        Engine = engine;
        _store = store;
        Settings = store.Load();
        _save.Tick += (_, _) => Save();
        engine.StatusChanged += OnEngineEvent;
        engine.DevicesChanged += OnDevicesChanged;
    }

    private bool _disposed;

    public ICaptureEngine Engine { get; }
    public AppSettings Settings { get; private set; }

    /// <summary>Einstellungen, Zustand oder Geräte haben sich geändert. Immer auf dem Oberflächen-Thread.</summary>
    public event Action? Changed;

    /// <param name="apply">false für alles, was nur die Oberfläche angeht.</param>
    public void Change(AppSettings settings, bool apply = true)
    {
        if (settings == Settings)
        {
            return;
        }

        Settings = settings;
        if (apply)
        {
            Engine.Apply(settings);
        }

        _save.Stop();
        _save.Start();
        Changed?.Invoke();
    }

    public void Save()
    {
        _save.Stop();
        _store.Save(Settings);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        Engine.StatusChanged -= OnEngineEvent;
        Engine.DevicesChanged -= OnDevicesChanged;
        Save();
        Engine.Dispose();
    }

    private void OnEngineEvent(EngineStatus status) => OnDevicesChanged();

    private void OnDevicesChanged() => _save.Dispatcher.BeginInvoke(() => Changed?.Invoke());
}
