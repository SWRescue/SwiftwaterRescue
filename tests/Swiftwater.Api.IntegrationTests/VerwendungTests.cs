using System.Collections.Concurrent;
using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Swiftwater.Identitaet.Contracts;
using Swiftwater.SharedKernel;

namespace Swiftwater.Api.IntegrationTests;

/// <summary>Die API mit einem zusätzlichen Modul, das bestimmte Personen als «in Einsatzdaten vorhanden» meldet.</summary>
public sealed class VerwendungApi(SqlServerContainer sql) : SwiftwaterApi(sql)
{
    public ErsatzVerwendung Verwendung { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureTestServices(s => s.AddSingleton<IPersonVerwendet>(Verwendung));
    }
}

public sealed class ErsatzVerwendung : IPersonVerwendet
{
    public ConcurrentDictionary<Guid, bool> Konten { get; } = new();

    public Task<bool> KommtVorAsync(Guid kontoId, CancellationToken ct) => Task.FromResult(Konten.ContainsKey(kontoId));
}

/// <summary>BE-07: Personen, die in Einsatz- oder Übungsdaten vorkommen, löscht nur, wer «Endgültig löschen» darf.</summary>
public sealed class VerwendungTests(VerwendungApi api) : IClassFixture<VerwendungApi>
{
    private const string Org = "/api/t/" + SwiftwaterApi.TestMandant;
    private readonly HttpClient _client = api.CreateClient();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Nie_angemeldete_Person_mit_Einsatzdaten_wird_nur_mit_Spezialrecht_geloescht()
    {
        var admin = api.Mit(await _client.AnmeldenAsync(SwiftwaterApi.Admin, SwiftwaterApi.AdminPasswort));
        var rolle = await (await admin.SendenAsync($"{Org}/rollen", new RolleSpeichernAnfrage("Benutzer", [Rechte.BenutzerVerwalten], false))).LesenAsync<RolleDto>();
        await admin.SendenAsync($"{Org}/mitglieder", new MitgliedAufnehmenAnfrage("verwaltung", "Verwaltung", null, "Vorlaeufig-2026!", [rolle.Id]));
        var vorlaeufig = api.Mit(await _client.AnmeldenAsync("verwaltung", "Vorlaeufig-2026!"));
        (await vorlaeufig.SendenAsync("/api/konto/passwort", new PasswortAendernAnfrage("Vorlaeufig-2026!", "Eigenes-verwaltung-2026!"))).EnsureSuccessStatusCode();
        var verwaltung = api.Mit(await _client.AnmeldenAsync("verwaltung", "Eigenes-verwaltung-2026!"));

        var frei = await (await admin.SendenAsync($"{Org}/mitglieder", new MitgliedAufnehmenAnfrage("frei", "Frei", null, "Vorlaeufig-2026!", []))).LesenAsync<MitgliedDto>();
        var verwendet = await (await admin.SendenAsync($"{Org}/mitglieder", new MitgliedAufnehmenAnfrage("verwendet", "Verwendet", null, "Vorlaeufig-2026!", []))).LesenAsync<MitgliedDto>();
        api.Verwendung.Konten[verwendet.KontoId] = true;

        Assert.Equal(HttpStatusCode.OK, (await verwaltung.DeleteAsync(Konten.U($"{Org}/mitglieder/{frei.KontoId}"), Ct)).StatusCode);
        var abgelehnt = await verwaltung.DeleteAsync(Konten.U($"{Org}/mitglieder/{verwendet.KontoId}"), Ct);
        Assert.Equal(HttpStatusCode.Forbidden, abgelehnt.StatusCode);
        Assert.Contains("mitglied.nur_deaktivieren", await abgelehnt.Content.ReadAsStringAsync(Ct));
        Assert.True((await (await admin.DeleteAsync(Konten.U($"{Org}/mitglieder/{verwendet.KontoId}"), Ct)).LesenAsync<MitgliedEntferntDto>()).KontoGeloescht);
    }
}
