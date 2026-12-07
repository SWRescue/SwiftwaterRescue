using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Swiftwater.Plattform.Contracts;
using Swiftwater.Plattform.Domain.Mandanten;
using Swiftwater.Plattform.Infrastructure.Persistenz;

namespace Swiftwater.Api.IntegrationTests;

public sealed class MandantTests(SwiftwaterApi api) : IClassFixture<SwiftwaterApi>
{
    private readonly HttpClient _client = api.CreateClient();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Start_Mandant_ist_angelegt_und_oeffentlich_abrufbar()
    {
        var info = await _client.GetFromJsonAsync<MandantInfoDto>(new Uri("/api/t/test/info", UriKind.Relative), Ct);

        Assert.Equal(new MandantInfoDto("test", "Testorganisation"), info);
    }

    [Theory]
    [InlineData("gibt-es-nicht")]
    [InlineData("UNGÜLTIG!")]
    [InlineData("api")]
    public async Task Unbekannter_oder_ungueltiger_Mandant_ergibt_404(string kennung)
    {
        var antwort = await _client.GetAsync(new Uri($"/api/t/{Uri.EscapeDataString(kennung)}/info", UriKind.Relative), Ct);

        await PruefeNichtGefunden(antwort);
    }

    [Fact]
    public async Task Gesperrter_Mandant_ergibt_dasselbe_404()
    {
        await using (var scope = api.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PlattformDbContext>();
            var mandant = Mandant.Anlegen("gesperrt", "Gesperrte Organisation", DateTimeOffset.UtcNow).Wert;
            mandant.Sperren();
            db.Mandanten.Add(mandant);
            await db.SaveChangesAsync(Ct);
        }

        var antwort = await _client.GetAsync(new Uri("/api/t/gesperrt/info", UriKind.Relative), Ct);

        await PruefeNichtGefunden(antwort);
    }

    private static async Task PruefeNichtGefunden(HttpResponseMessage antwort)
    {
        Assert.Equal(HttpStatusCode.NotFound, antwort.StatusCode);
        var problem = await antwort.Content.ReadFromJsonAsync<ProblemDetails>(Ct);
        Assert.Equal("mandant.nicht_gefunden", problem?.Extensions["code"]?.ToString());
    }
}
