using System.Net;
using Microsoft.AspNetCore.Hosting;

namespace Swiftwater.Api.IntegrationTests;

/// <summary>
/// Die API mit einer Angular-Oberfläche in wwwroot, wie im IIS-Paket (ADR 0008). Die Dateien entstehen
/// erst beim Paketieren; der Test legt dafür ein eigenes Verzeichnis an.
/// </summary>
public sealed class SwiftwaterApiMitOberflaeche : SwiftwaterApi
{
    private readonly string _webroot = Path.Combine(Path.GetTempPath(), "swr-webroot-" + Guid.NewGuid().ToString("N")[..12]);

    public SwiftwaterApiMitOberflaeche(SqlServerContainer sql) : base(sql)
    {
        Directory.CreateDirectory(_webroot);
        File.WriteAllText(Path.Combine(_webroot, "index.html"), "<!doctype html><title>Swiftwater Rescue</title>");
        File.WriteAllText(Path.Combine(_webroot, "styles-test.css"), "body { margin: 0; }");
        File.WriteAllText(Path.Combine(_webroot, "config.json"), """{ "apiBasis": "" }""");
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseWebRoot(_webroot);
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        Directory.Delete(_webroot, recursive: true);
    }
}

public sealed class OberflaecheTests(SwiftwaterApiMitOberflaeche api) : IClassFixture<SwiftwaterApiMitOberflaeche>
{
    private readonly HttpClient _client = api.CreateClient();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("/")]
    [InlineData("/index.html")]
    [InlineData("/styles-test.css")]
    [InlineData("/config.json")]
    [InlineData("/anmelden")]
    public async Task Oberflaeche_ist_ohne_Anmeldung_abrufbar(string pfad)
    {
        var antwort = await _client.GetAsync(new Uri(pfad, UriKind.Relative), Ct);

        Assert.Equal(HttpStatusCode.OK, antwort.StatusCode);
    }

    [Fact]
    public async Task API_verlangt_weiterhin_eine_Anmeldung()
    {
        var antwort = await _client.GetAsync(new Uri("/api/konto/ich", UriKind.Relative), Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, antwort.StatusCode);
    }
}
