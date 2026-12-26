using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;

namespace Channel8.Logic;

/// <param name="Page">Seite bei GitHub, für alle, die ohne Installer arbeiten.</param>
public sealed record Release(Version Version, Uri Setup, string Sha256, Uri Page);

/// <summary>Neue Versionen aus den GitHub-Releases. Geht nur, solange das Repo öffentlich ist, sonst findet er nie etwas.</summary>
public static class Updates
{
    public const string SetupName = "Channel8-Setup.exe";
    private const string Repo = "BobKabo/channel-8";

    /// <summary>null = nichts Neues.</summary>
    public static async Task<Release?> CheckAsync(HttpClient http, Version current, CancellationToken cancel = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"https://api.github.com/repos/{Repo}/releases/latest");
        request.Headers.UserAgent.Add(new ProductInfoHeaderValue("Channel8", current.ToString()));
        using var response = await http.SendAsync(request, cancel);
        response.EnsureSuccessStatusCode();
        return Parse(await response.Content.ReadAsStringAsync(cancel), current);
    }

    /// <summary>Ohne Installer oder Prüfsumme gilt ein Release nicht. Beides muss aus unserem Repo kommen.</summary>
    public static Release? Parse(string json, Version current)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        if (!Version.TryParse(root.GetProperty("tag_name").GetString()?.TrimStart('v'), out var version) || version <= current)
        {
            return null;
        }

        foreach (var asset in root.GetProperty("assets").EnumerateArray())
        {
            if (asset.GetProperty("name").GetString() == SetupName
                && asset.TryGetProperty("digest", out var digest) && digest.GetString() is { } sum && sum.StartsWith("sha256:", StringComparison.Ordinal)
                && OwnUrl(asset.GetProperty("browser_download_url")) is { } setup && OwnUrl(root.GetProperty("html_url")) is { } page)
            {
                return new(version, setup, sum["sha256:".Length..], page);
            }
        }

        return null;
    }

    /// <summary>Lädt den Installer und löscht ihn wieder, wenn die Prüfsumme nicht stimmt.</summary>
    /// <param name="progress">Prozent</param>
    public static async Task DownloadAsync(HttpClient http, Release release, string path, IProgress<int> progress, CancellationToken cancel = default)
    {
        using var response = await http.GetAsync(release.Setup, HttpCompletionOption.ResponseHeadersRead, cancel);
        response.EnsureSuccessStatusCode();
        var total = response.Content.Headers.ContentLength;
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        await using (var source = await response.Content.ReadAsStreamAsync(cancel))
        await using (var target = File.Create(path))
        {
            var buffer = new byte[81920];
            var (done, shown) = (0L, -1);
            while (await source.ReadAsync(buffer, cancel) is var read and > 0)
            {
                hash.AppendData(buffer, 0, read);
                await target.WriteAsync(buffer.AsMemory(0, read), cancel);
                done += read;
                if (total > 0 && (int)(done * 100 / total) is var percent && percent != shown)
                {
                    progress.Report(shown = percent);
                }
            }
        }

        if (!Convert.ToHexString(hash.GetHashAndReset()).Equals(release.Sha256, StringComparison.OrdinalIgnoreCase))
        {
            File.Delete(path);
            throw new InvalidDataException("Die Prüfsumme des Installers stimmt nicht");
        }
    }

    private static Uri? OwnUrl(JsonElement element) =>
        element.GetString() is { } url && url.StartsWith($"https://github.com/{Repo}/releases/", StringComparison.OrdinalIgnoreCase) ? new Uri(url) : null;
}
