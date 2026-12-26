using System.Net;
using System.Security.Cryptography;
using Channel8.Logic;

namespace Channel8.Tests;

public class UpdatesTests
{
    const string Base = "https://github.com/BobKabo/channel-8/releases";
    static readonly byte[] Setup = [.. Enumerable.Range(0, 200_000).Select(i => (byte)(i * 7))];

    sealed class Server(Func<HttpRequestMessage, HttpResponseMessage> answer) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancel) => Task.FromResult(answer(request));
    }

    sealed class Steps : IProgress<int>
    {
        public List<int> Seen { get; } = [];
        public void Report(int value) => Seen.Add(value);
    }

    static string Json(string tag = "v0.7.0", string name = "Channel8-Setup.exe", string url = Base + "/download/v0.7.0/Channel8-Setup.exe", string digest = "\"sha256:ab12\"")
        => $$"""{"tag_name":"{{tag}}","html_url":"{{Base}}/tag/{{tag}}","assets":[{"name":"x.zip","browser_download_url":"{{Base}}/x"},{"name":"{{name}}","browser_download_url":"{{url}}","digest":{{digest}}}]}""";

    static Release? Parse(string json) => Updates.Parse(json, new Version(0, 6, 0));

    [Fact]
    public void Neue_Version_wird_gefunden()
        => Assert.Equal(new Release(new(0, 7, 0), new($"{Base}/download/v0.7.0/Channel8-Setup.exe"), "ab12", new($"{Base}/tag/v0.7.0")), Parse(Json()));

    [Theory]
    [InlineData("v0.6.0")]
    [InlineData("v0.5.0")]
    [InlineData("v0.7.0-beta")]
    [InlineData("quatsch")]
    public void Gleiche_aeltere_und_unlesbare_Versionen_zaehlen_nicht(string tag) => Assert.Null(Parse(Json(tag)));

    [Fact]
    public void Zehn_ist_neuer_als_neun() => Assert.NotNull(Updates.Parse(Json("v0.10.0"), new Version(0, 9, 0)));

    [Fact]
    public void Ohne_Installer_Pruefsumme_oder_mit_fremder_Adresse_gibt_es_kein_Update()
    {
        Assert.Null(Parse(Json(name: "Anderes.exe")));
        Assert.Null(Parse(Json(digest: "null")));
        Assert.Null(Parse(Json(url: "https://example.com/Channel8-Setup.exe")));
        Assert.Null(Parse(Json(url: "https://github.com/jemand/channel-8/releases/download/v0.7.0/Channel8-Setup.exe")));
    }

    [Fact]
    public async Task Laden_prueft_die_Summe_und_meldet_Prozent()
    {
        var path = Path.GetTempFileName();
        using var http = new HttpClient(new Server(_ => new(HttpStatusCode.OK) { Content = new ByteArrayContent(Setup) }));
        var good = Parse(Json())! with { Sha256 = Convert.ToHexStringLower(SHA256.HashData(Setup)) };
        var steps = new Steps();
        await Updates.DownloadAsync(http, good, path, steps);
        Assert.Equal(Setup, await File.ReadAllBytesAsync(path));
        Assert.Equal(100, steps.Seen[^1]);
        Assert.Equal(steps.Seen.Order().Distinct(), steps.Seen);

        await Assert.ThrowsAsync<InvalidDataException>(() => Updates.DownloadAsync(http, good with { Sha256 = "ab12" }, path, steps));
        Assert.False(File.Exists(path)); // nichts Falsches zum Starten liegen lassen
    }

    [Fact]
    public async Task Privates_Repo_ist_ein_Fehler_und_kein_Update()
    {
        using var http = new HttpClient(new Server(_ => new(HttpStatusCode.NotFound)));
        await Assert.ThrowsAsync<HttpRequestException>(() => Updates.CheckAsync(http, new Version(0, 6, 0)));
    }
}
