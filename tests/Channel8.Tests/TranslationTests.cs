using System.Globalization;
using System.Text.RegularExpressions;
using Channel8.Logic;
using Channel8.Logic.Ui;

namespace Channel8.Tests;

[Collection(Collection)]
public class TranslationTests : IDisposable
{
    public const string Collection = "Sprache";

    // Heißt in beiden Sprachen gleich
    private static readonly string[] Same =
        ["Channel 8", "channel 8", "HDR", "Format", "Start", "Design", "Design eyt.to", "Design Clippy", "eyt.to", "Clippy", "Deutsch", "English", "1:1"];

    public void Dispose() => Translation.Current = AppLanguage.German;

    [Theory]
    [InlineData("de-DE", AppLanguage.German)]
    [InlineData("de-AT", AppLanguage.German)]
    [InlineData("en-US", AppLanguage.English)]
    [InlineData("fr-FR", AppLanguage.English)]
    public void Ohne_Wahl_gilt_Windows(string windows, AppLanguage expected)
        => Assert.Equal(expected, Translation.Resolve(null, CultureInfo.GetCultureInfo(windows)));

    [Fact]
    public void Eigene_Wahl_geht_vor()
        => Assert.Equal(AppLanguage.German, Translation.Resolve(AppLanguage.German, CultureInfo.GetCultureInfo("en-US")));

    [Fact]
    public void Jede_Stoerung_ist_uebersetzt()
    {
        foreach (var state in Enum.GetValues<EngineState>().Where(s => s != EngineState.Running))
        {
            Translation.Current = AppLanguage.German;
            var german = StateTexts.For(new(state), obsRunning: false)!;
            Translation.Current = AppLanguage.English;
            var english = StateTexts.For(new(state), obsRunning: false)!;
            Assert.NotEqual(german.Title, english.Title);
            Assert.NotEqual(german.Text, english.Text);
            Assert.Equal(german.Button is null, english.Button is null);
            Assert.Equal(german.Action, english.Action);
        }
    }

    [Fact]
    public void Prozent_steht_auf_Englisch_ohne_Leerzeichen()
    {
        Assert.Equal("70 %", Labels.Percent(70));
        Translation.Current = AppLanguage.English;
        Assert.Equal("70%", Labels.Percent(70));
    }

    [Fact]
    public void Kein_Text_in_der_Oberflaeche_ist_vergessen()
    {
        var folder = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(folder, "CLAUDE.md")))
        {
            folder = Path.GetDirectoryName(folder)!;
        }

        var forgotten =
            from file in Directory.EnumerateFiles(Path.Combine(folder, "src", "Channel8.App", "Ui"), "*.xaml")
            from Match match in Regex.Matches(File.ReadAllText(file),
                """(?<![\w.:])(?:AutomationProperties\.)?(?:Text|Content|ToolTip|Title|Caption|Header|Name|HelpText)="([^"{]+)" """.TrimEnd())
            let text = match.Groups[1].Value
            where !Same.Contains(text)
            select $"{Path.GetFileName(file)}: {text}";
        Assert.Empty(forgotten);
    }
}
