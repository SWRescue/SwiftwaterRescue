using System.Net;
using System.Text;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Swiftwater.Foederation.Contracts;
using Swiftwater.Foederation.Domain;
using Swiftwater.Organisation.Contracts;

namespace Swiftwater.Api.IntegrationTests;

/// <summary>
/// Zwei Mandanten auf derselben Plattform; «extern» läuft über HTTP gegen denselben Testserver,
/// sodass beide Wege (intern und extern) ohne Netz geprüft werden.
/// </summary>
public sealed class FoederationApi(SqlServerContainer sql) : SwiftwaterApi(sql)
{
    public const string Zweiter = "zwei";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseSetting("Plattform:StartMandanten:1:Kennung", Zweiter);
        builder.UseSetting("Plattform:StartMandanten:1:Name", "Partnerorganisation Zwei");
        builder.UseSetting("Identitaet:StartKonten:0:Systemadministrator:1", Zweiter);
        builder.UseSetting("Foederation:EigeneAdresse", "http://localhost");
        builder.UseSetting("Foederation:InterneAdressenErlaubt", "true");
        builder.ConfigureTestServices(s => s.AddHttpClient("foederation").ConfigurePrimaryHttpMessageHandler(() => Server.CreateHandler()));
    }
}

/// <summary>Etappe 10d: Partnerorganisationen (PO-01 bis PO-03, PO-12, PO-13).</summary>
public sealed class FoederationTests(FoederationApi api) : IClassFixture<FoederationApi>
{
    private const string A = "/api/t/" + SwiftwaterApi.TestMandant + "/verwaltung/partner";
    private const string B = "/api/t/" + FoederationApi.Zweiter + "/verwaltung/partner";
    private readonly HttpClient _client = api.CreateClient();

    private static PartnerSpeichernDto Daten(PartnerartDto art, string kennung, string? schluessel = null, string? adresse = null) =>
        new("Partner " + kennung, art, adresse, kennung, true, schluessel, true, null, null);

    [Fact]
    public async Task Interne_Partner_testen_in_beide_Richtungen()
    {
        var admin = api.Mit(await _client.AnmeldenAsync(SwiftwaterApi.Admin, SwiftwaterApi.AdminPasswort));

        // Ohne Vereinbarung auf der Gegenseite: abgelehnt.
        var a = await (await admin.SendenAsync(A, Daten(PartnerartDto.Intern, FoederationApi.Zweiter))).LesenAsync<PartnerGespeichertDto>();
        Assert.Null(a.Schluessel);
        var test = await (await admin.SendenAsync($"{A}/{a.Id}/test", new { })).LesenAsync<PartnertestDto>();
        Assert.False(test.Hin);
        Assert.Equal("foederation.keine_vereinbarung", test.Fehler);

        // Mit Vereinbarung auf beiden Seiten: hin und zurück.
        var b = await admin.SendenAsync(B, Daten(PartnerartDto.Intern, SwiftwaterApi.TestMandant));
        Assert.Equal(HttpStatusCode.OK, b.StatusCode);
        test = await (await admin.SendenAsync($"{A}/{a.Id}/test", new { })).LesenAsync<PartnertestDto>();
        Assert.True(test.Hin, test.Fehler);
        Assert.True(test.Zurueck, test.Fehler);
        Assert.Equal("Partnerorganisation Zwei", test.Info!.Name);
        Assert.NotEmpty(test.Info.Typen);

        var verwaltung = await (await admin.HolenAsync(A)).LesenAsync<FoederationVerwaltungDto>();
        Assert.Equal(SwiftwaterApi.TestMandant, verwaltung.EigeneKennung);
        var partner = Assert.Single(verwaltung.Partner, p => p.Id == a.Id);
        Assert.Null(partner.Fehler);
        Assert.NotNull(partner.Info);

        // ER-10: Der Partner hat keinen unserer Einsatztypen zugeordnet → gelb; stiller Test sofort und ausschalten.
        Assert.Equal("gelb", partner.Ampel);
        Assert.True(verwaltung.TaeglichTesten);
        var still = await (await admin.SendenAsync($"{A}/test", new { })).LesenAsync<FoederationVerwaltungDto>();
        Assert.NotNull(still.LetzterTest);
        Assert.Equal("gelb", Assert.Single(still.Partner, p => p.Id == a.Id).Ampel);
        var aus = await (await admin.ErsetzenAsync($"{A}/test", new PartnertestEinstellungDto(false))).LesenAsync<FoederationVerwaltungDto>();
        Assert.False(aus.TaeglichTesten);

        // Doppelte Vereinbarung und Vereinbarung mit sich selbst sind nicht möglich.
        Assert.Equal("foederation.doppelt", await (await admin.SendenAsync(A, Daten(PartnerartDto.Intern, FoederationApi.Zweiter))).CodeAsync());
        Assert.Equal("foederation.selbst", await (await admin.SendenAsync(A, Daten(PartnerartDto.Intern, SwiftwaterApi.TestMandant))).CodeAsync());

        // PO-12: Der Partner erscheint unter Rechtliches.
        var seite = await (await _client.HolenAsync($"/api/t/{SwiftwaterApi.TestMandant}/rechtliches")).LesenAsync<RechtlicheSeiteDto>();
        Assert.Contains(seite.Quellen, q => q.Bereich == "foederation" && q.Name.Contains("Partner zwei", StringComparison.Ordinal));

        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync(Konten.U($"{A}/{a.Id}"), TestContext.Current.CancellationToken)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.HolenAsync(A)).StatusCode);
    }

    [Fact]
    public async Task Externe_Partner_mit_Schluessel_und_Schutz_gegen_Wiederholung()
    {
        var admin = api.Mit(await _client.AnmeldenAsync(SwiftwaterApi.Admin, SwiftwaterApi.AdminPasswort));

        // Schlüssel erzeugen: steht nur in dieser einen Antwort.
        var a = await (await admin.SendenAsync(A, Daten(PartnerartDto.Extern, FoederationApi.Zweiter, "neu", "http://localhost/"))).LesenAsync<PartnerGespeichertDto>();
        var schluessel = a.Schluessel!;
        Assert.True(Signatur.SchluesselGueltig(schluessel));
        var text = await (await admin.HolenAsync(A)).Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.DoesNotContain(schluessel, text, StringComparison.Ordinal);

        // Ohne Gegenstück meldet der Partner «abgelehnt».
        var test = await (await admin.SendenAsync($"{A}/{a.Id}/test", new { })).LesenAsync<PartnertestDto>();
        Assert.Equal("foederation.abgelehnt", test.Fehler);

        Assert.Equal("foederation.schluessel", await (await admin.SendenAsync(B, Daten(PartnerartDto.Extern, SwiftwaterApi.TestMandant, "falsch", "http://localhost"))).CodeAsync());
        var b = await (await admin.SendenAsync(B, Daten(PartnerartDto.Extern, SwiftwaterApi.TestMandant, schluessel, "http://localhost"))).LesenAsync<PartnerGespeichertDto>();
        Assert.Null(b.Schluessel);

        test = await (await admin.SendenAsync($"{A}/{a.Id}/test", new { })).LesenAsync<PartnertestDto>();
        Assert.True(test.Hin, test.Fehler);
        Assert.True(test.Zurueck, test.Fehler);
        Assert.Equal("Partnerorganisation Zwei", test.Info!.Name);

        // Direkt signiert: einmal angenommen, ein zweites Mal abgelehnt; falsche Signatur abgelehnt.
        var zeit = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var einmal = Signatur.NeuerEinmalwert();
        const string Inhalt = "{\"rueck\":false}";
        HttpRequestMessage Anfrage(string sig) => new(HttpMethod.Post, Konten.U($"/fed/v1/{FoederationApi.Zweiter}/hello"))
        {
            Content = new StringContent(Inhalt, Encoding.UTF8, "application/json"),
            Headers =
            {
                { Signatur.KopfKid, Signatur.Kid(schluessel) },
                { Signatur.KopfZeit, zeit.ToString(System.Globalization.CultureInfo.InvariantCulture) },
                { Signatur.KopfEinmalwert, einmal },
                { Signatur.KopfSignatur, sig },
            },
        };
        var richtig = Signatur.Berechnen(schluessel, zeit, einmal, "hello", Inhalt);
        Assert.Equal(HttpStatusCode.OK, (await _client.SendAsync(Anfrage(richtig), TestContext.Current.CancellationToken)).StatusCode);
        Assert.Equal("foederation.wiederholt", await (await _client.SendAsync(Anfrage(richtig), TestContext.Current.CancellationToken)).CodeAsync());
        einmal = Signatur.NeuerEinmalwert();
        var falsch = await _client.SendAsync(Anfrage(new string('0', 64)), TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Unauthorized, falsch.StatusCode);
        Assert.Equal("foederation.abgelehnt", await falsch.CodeAsync());

        // Schlüssel entfernen: nicht mehr bereit.
        var ohne = Daten(PartnerartDto.Extern, FoederationApi.Zweiter, "-", "http://localhost");
        Assert.Equal(HttpStatusCode.OK, (await admin.ErsetzenAsync($"{A}/{a.Id}", ohne)).StatusCode);
        Assert.Equal("foederation.nicht_bereit", await (await admin.SendenAsync($"{A}/{a.Id}/test", new { })).CodeAsync());
    }
}
