using System.Text.Json;
using System.Text.Json.Serialization;

namespace Channel8.Logic;

/// <summary>Lädt und speichert die Einstellungen als JSON. Eine kaputte Datei führt zu Standardwerten, nie zu einem Absturz.</summary>
public sealed class SettingsStore(string path)
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals, // Fensterposition NaN = noch nie gesetzt
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly Lock _gate = new();

    public AppSettings Load()
    {
        lock (_gate)
        {
            try
            {
                return Repair(JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(path), Options) ?? new AppSettings());
            }
            catch (JsonException)
            {
                KeepBroken();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Noch nie gespeichert oder gesperrt
            }

            return new AppSettings();
        }
    }

    /// <summary>Schreibt erst daneben und tauscht dann, damit ein Absturz nie eine halbe Datei hinterlässt. false = ging nicht.</summary>
    public bool Save(AppSettings settings)
    {
        lock (_gate)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
                var temp = path + ".neu";
                using (var file = File.Create(temp))
                {
                    JsonSerializer.Serialize(file, settings, Options);
                    file.Flush(flushToDisk: true);
                }

                File.Move(temp, path, overwrite: true);
                return true;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return false;
            }
        }
    }

    private void KeepBroken()
    {
        try
        {
            File.Move(path, path + ".kaputt", overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Dann wird sie beim nächsten Speichern überschrieben
        }
    }

    /// <summary>Von Hand geänderte Werte zurück in den erlaubten Bereich.</summary>
    private static AppSettings Repair(AppSettings s)
    {
        var standard = new AppSettings();
        return s with
        {
            Mode = s.Mode is { Width: > 0, Height: > 0, Fps: > 0 and < 1000, Pixel: not null } ? s.Mode : null,
            Hdr = Enum.IsDefined(s.Hdr) ? s.Hdr : standard.Hdr,
            BlackLevel = Enum.IsDefined(s.BlackLevel) ? s.BlackLevel : standard.BlackLevel,
            Scale = Enum.IsDefined(s.Scale) ? s.Scale : standard.Scale,
            Language = s.Language is { } language && Enum.IsDefined(language) ? language : null,
            Design = Enum.IsDefined(s.Design) ? s.Design : standard.Design,
            Clippy = (s.Clippy ?? standard.Clippy).Repair(),
            Volume = Math.Clamp(s.Volume, 0, 100),
            AudioDelayMs = Math.Clamp(s.AudioDelayMs, 0, 200),
            WindowLeft = double.IsFinite(s.WindowLeft) ? s.WindowLeft : double.NaN,
            WindowTop = double.IsFinite(s.WindowTop) ? s.WindowTop : double.NaN,
            WindowWidth = double.IsFinite(s.WindowWidth) && s.WindowWidth > 0 ? s.WindowWidth : standard.WindowWidth,
            WindowHeight = double.IsFinite(s.WindowHeight) && s.WindowHeight > 0 ? s.WindowHeight : standard.WindowHeight,
        };
    }
}
