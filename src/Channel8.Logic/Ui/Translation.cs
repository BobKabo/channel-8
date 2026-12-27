using System.ComponentModel;
using System.Globalization;

namespace Channel8.Logic.Ui;

/// <summary>
/// Die Sprache der Oberfläche. Beide Fassungen eines Textes stehen immer nebeneinander, so kann keine fehlen.
/// Protokoll und Bericht bleiben deutsch.
/// </summary>
public static class Translation
{
    private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE"), English = CultureInfo.GetCultureInfo("en-US");
    private static AppLanguage _current;

    /// <summary>Darauf hören die Bindungen aus <c>{theme:Tr}</c>.</summary>
    public static event EventHandler<PropertyChangedEventArgs>? StaticPropertyChanged;

    public static AppLanguage Current
    {
        get => _current;
        set
        {
            if (value != _current)
            {
                _current = value;
                StaticPropertyChanged?.Invoke(null, new(nameof(Current)));
            }
        }
    }

    /// <summary>Für Zahlen mit Komma oder Punkt.</summary>
    public static CultureInfo Culture => Current == AppLanguage.German ? German : English;

    /// <summary>Ohne eigene Wahl gilt die Sprache von Windows: Deutsch oder für alle anderen Englisch.</summary>
    public static AppLanguage Resolve(AppLanguage? chosen, CultureInfo windows) =>
        chosen ?? (windows.TwoLetterISOLanguageName == "de" ? AppLanguage.German : AppLanguage.English);

    public static string T(string german, string english) => Current == AppLanguage.German ? german : english;
}
