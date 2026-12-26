using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace Channel8.Tests;

/// <summary>build/ui-testen.ps1 läuft nur unter Windows. Umbenanntes in der Oberfläche soll schon hier auffallen.</summary>
public class UiScriptTests
{
    static readonly string Root = Path.GetFullPath(Path.Combine(Folder(), "..", ".."));
    static readonly string Script = File.ReadAllText(Path.Combine(Root, "build", "ui-testen.ps1"));

    static string Folder([CallerFilePath] string file = "") => Path.GetDirectoryName(file)!;

    static string Sources(string pattern) => string.Join('\n', Directory.GetFiles(Path.Combine(Root, "src", "Channel8.App"), pattern, SearchOption.AllDirectories)
        .Where(f => !Regex.IsMatch(f, @"[\\/](obj|bin)[\\/]")).Select(File.ReadAllText));

    [Fact]
    public void Alle_Bedienelemente_aus_dem_UI_Test_gibt_es()
    {
        var used = Regex.Matches(Script, @"(?:Finde|Hole|LeisteHole|Druecke|LeisteDruecke|Klicke|Regler) ([A-Z]\w+)").Select(m => m.Groups[1].Value)
            .Concat(Regex.Matches(Script, @"foreach \(\$id in ([^)]*)\)").SelectMany(m => Regex.Matches(m.Groups[1].Value, @"\w+")).Select(m => m.Value))
            .Distinct().ToList();
        Assert.True(used.Count > 20, $"nur {used.Count} gefunden, passt das Muster noch?");

        var known = Regex.Matches(Sources("*.xaml"), "AutomationProperties.AutomationId=\"(\\w+)\"").Select(m => m.Groups[1].Value).ToHashSet();
        var code = Sources("*.cs"); // Menüpunkte und Anzeigen, "Video_0" entsteht dort aus $"Video_{…}"
        Assert.All(used, id => Assert.True(known.Contains(id) || code.Contains($"\"{Regex.Replace(id, @"\d+$", "{")}"), $"{id} gibt es in der Oberfläche nicht"));
    }

    [Fact]
    public void UI_Test_und_Programm_meinen_dieselben_Einstellungen()
    {
        var used = Regex.Matches(Script, @"einstellungen[\w-]*\.json").Select(m => m.Value).Distinct().ToList();
        Assert.Equal(2, used.Count);
        Assert.All(used, name => Assert.Contains($"\"{name}\"", Sources("App.xaml.cs")));
    }
}
