using System.Net;
using System.Net.Http.Json;
using Swiftwater.Einsaetze.Contracts;
using Swiftwater.Einsatzkonfiguration.Contracts;
using Swiftwater.Identitaet.Contracts;
using Swiftwater.Organisation.Contracts;

namespace Swiftwater.Api.IntegrationTests;

/// <summary>Etappe 9e: Anonymisierung beendeter Einsätze (LO-07 bis LO-10, LO-16, LO-23) über die API mit SQL Server.</summary>
public sealed class AnonymisierungTests(SwiftwaterApi api) : IClassFixture<SwiftwaterApi>
{
    private const string Org = "/api/t/" + SwiftwaterApi.TestMandant;
    private readonly HttpClient _client = api.CreateClient();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<(HttpClient Client, Guid KontoId)> MitgliedAsync(HttpClient admin, string name)
    {
        var mitglied = await (await admin.SendenAsync($"{Org}/mitglieder", new MitgliedAufnehmenAnfrage(name, name, null, "Vorlaeufig-2026!", null))).LesenAsync<MitgliedDto>();
        var vorlaeufig = api.Mit(await _client.AnmeldenAsync(name, "Vorlaeufig-2026!"));
        (await vorlaeufig.SendenAsync("/api/konto/passwort", new PasswortAendernAnfrage("Vorlaeufig-2026!", "Eigenes-" + name + "-2026!"))).EnsureSuccessStatusCode();
        return (api.Mit(await _client.AnmeldenAsync(name, "Eigenes-" + name + "-2026!")), mitglied.KontoId);
    }

    [Fact]
    public async Task Stufen_anwenden_aufheben_und_Meine_Einsaetze()
    {
        var admin = api.Mit(await _client.AnmeldenAsync(SwiftwaterApi.Admin, SwiftwaterApi.AdminPasswort));
        var adminId = (await (await admin.HolenAsync("/api/konto/ich")).LesenAsync<IchDto>()).Id;
        var (person, personId) = await MitgliedAsync(admin, "Bettina Anonym");
        var konfiguration = await (await admin.HolenAsync($"{Org}/einsatzkonfiguration")).LesenAsync<EinsatzkonfigurationDto>();
        var typ = konfiguration.Einsatztypen.Single(t => t.Name == "Einsatz");
        var option = konfiguration.Einrueckoptionen.Single(o => o.Code == "coordinator");
        var gruppe = await (await admin.SendenAsync($"{Org}/gruppen", new GruppeSpeichernAnfrage("Anonym", null, false, true, [adminId, personId]))).LesenAsync<GruppeDto>();

        var einsatz = await (await admin.SendenAsync($"{Org}/einsaetze", new EinsatzStartenAnfrage(typ.Id, "Bettina Anonym meldet Person", null, [gruppe.Id], null, false, null, true))).LesenAsync<EinsatzKurzDto>();
        (await admin.SendenAsync($"{Org}/einsaetze/{einsatz.Id}/annehmen", new AnnehmenAnfrage(option.Id, true))).EnsureSuccessStatusCode();
        (await person.SendenAsync($"{Org}/einsaetze/{einsatz.Id}/annehmen", new AnnehmenAnfrage(option.Id, true))).EnsureSuccessStatusCode();
        (await person.SendenAsync($"{Org}/standort", new StandortAnfrage(46.95, 7.44, 10, true))).EnsureSuccessStatusCode();
        (await admin.SendenAsync($"{Org}/einsaetze/{einsatz.Id}/rettlinge", new RettlingAnfrage("Hans Muster", "rote Jacke"))).EnsureSuccessStatusCode();

        // Laufende Einsätze lassen sich nicht anonymisieren
        var laufend = await (await admin.SendenAsync($"{Org}/verwaltung/anonymisierung/anwenden", new AnonymisierenDto([einsatz.Id], ["anzeige"]))).LesenAsync<AnonymisierungsergebnisDto>();
        Assert.Equal("anonymisierung.einsatz_laeuft", Assert.Single(laufend.Fehler).Code);
        (await admin.SendenAsync($"{Org}/einsaetze/{einsatz.Id}/beenden", new { })).EnsureSuccessStatusCode();

        // LO-07, LO-10: Stufen mit Vorgaben, Sicherung je Typ standardmässig an
        var einstellung = await (await admin.HolenAsync($"{Org}/verwaltung/anonymisierung")).LesenAsync<AnonymisierungDto>();
        Assert.Equal(8, einstellung.Stufen.Count);
        Assert.Equal(90, einstellung.Stufen[0].VorgabeEinsatz);
        Assert.False(einstellung.Stufen[0].Endgueltig);
        Assert.True(einstellung.Typen.Single(t => t.Id == typ.Id).Sicherung);

        var liste = await (await admin.HolenAsync($"{Org}/verwaltung/anonymisierung/einsaetze?typ={typ.Id}")).LesenAsync<List<AnonymisierbarerEinsatzDto>>();
        var eintrag = Assert.Single(liste, e => e.Id == einsatz.Id);
        Assert.Empty(eintrag.Erledigt);
        Assert.Contains("replay", eintrag.Offen);

        // LO-08: Anzeige anonymisieren und wieder aufheben
        var anzeige = await (await admin.SendenAsync($"{Org}/verwaltung/anonymisierung/anwenden", new AnonymisierenDto([einsatz.Id], ["anzeige"]))).LesenAsync<AnonymisierungsergebnisDto>();
        Assert.Equal(1, anzeige.Angewendet);
        var log = await (await admin.HolenAsync($"{Org}/einsaetze/{einsatz.Id}/log")).LesenAsync<List<EinsatzlogDto>>();
        Assert.DoesNotContain(log, l => l.Person == "Bettina Anonym");
        Assert.Contains(log, l => l.Art == "annahme" && l.Person == "Einsatzkraft 2" && l.KontoId == Guid.Empty);
        Assert.DoesNotContain(log, l => l.Daten.Values.Any(v => v.Contains("Bettina", StringComparison.Ordinal)));

        var aufgehoben = await (await admin.SendenAsync($"{Org}/verwaltung/anonymisierung/aufheben", new AnzeigeAufhebenDto([einsatz.Id]))).LesenAsync<AnonymisierungsergebnisDto>();
        Assert.Equal(1, aufgehoben.Angewendet);
        log = await (await admin.HolenAsync($"{Org}/einsaetze/{einsatz.Id}/log")).LesenAsync<List<EinsatzlogDto>>();
        Assert.Contains(log, l => l.Person == "Bettina Anonym");

        // LO-16: Vollständige Einsicht, aber nach einer endgültigen Stufe anonym
        (await admin.PutAsJsonAsync($"{Org}/verwaltung/einsicht", new EinsichtDto("vollstaendig", ["log", "replay"]), Ct)).EnsureSuccessStatusCode();
        var meinLog = await (await person.HolenAsync($"{Org}/meine/einsaetze/{einsatz.Id}/log")).LesenAsync<List<EinsatzlogDto>>();
        Assert.Contains(meinLog, l => l.KontoId == adminId);

        // Freitexte setzen das Protokoll voraus (LO-07); vorher wird gesichert (LO-23)
        var freitexte = await (await admin.SendenAsync($"{Org}/verwaltung/anonymisierung/anwenden", new AnonymisierenDto([einsatz.Id], ["freitexte"]))).LesenAsync<AnonymisierungsergebnisDto>();
        Assert.Empty(freitexte.Fehler);
        Assert.Equal(2, freitexte.Angewendet);

        log = await (await admin.HolenAsync($"{Org}/einsaetze/{einsatz.Id}/log")).LesenAsync<List<EinsatzlogDto>>();
        Assert.DoesNotContain(log, l => l.KontoId == personId);
        Assert.Contains(log, l => l.Art == "anonymisiert" && l.Daten["stufe"] == "protokoll" && l.Daten["wie"] == "manuell");
        Assert.Contains(log, l => l.Art == "annahme" && l.Person == "Einsatzkraft 2");

        var replay = await (await admin.HolenAsync($"{Org}/verwaltung/aufzeichnungen/{einsatz.Id}")).LesenAsync<ReplayDto>();
        Assert.DoesNotContain("Bettina", replay.Einsatz.Meldung, StringComparison.Ordinal);
        var rettling = Assert.Single(replay.Rettlinge);
        Assert.Equal("Rettling 1", rettling.Name);
        Assert.Null(rettling.Beschreibung);

        meinLog = await (await person.HolenAsync($"{Org}/meine/einsaetze/{einsatz.Id}/log")).LesenAsync<List<EinsatzlogDto>>();
        Assert.DoesNotContain(meinLog, l => l.KontoId == adminId);

        // Wiederholen ändert nichts
        var nochmals = await (await admin.SendenAsync($"{Org}/verwaltung/anonymisierung/anwenden", new AnonymisierenDto([einsatz.Id], ["protokoll", "freitexte"]))).LesenAsync<AnonymisierungsergebnisDto>();
        Assert.Equal(0, nochmals.Angewendet);

        // Teilnahmen lösen: Der Einsatz verschwindet aus «Meine Einsätze» und aus der Statistik der Person
        var teilnahmen = await (await admin.SendenAsync($"{Org}/verwaltung/anonymisierung/anwenden", new AnonymisierenDto([einsatz.Id], ["teilnahmen"]))).LesenAsync<AnonymisierungsergebnisDto>();
        Assert.Equal(2, teilnahmen.Angewendet);
        var meine = await (await person.HolenAsync($"{Org}/meine/einsaetze")).LesenAsync<MeineEinsaetzeDto>();
        Assert.DoesNotContain(meine.Einsaetze, e => e.Id == einsatz.Id);
        var personen = await (await admin.HolenAsync($"{Org}/verwaltung/statistik/personen?einsatz={einsatz.Id}")).LesenAsync<PersonenstatistikDto>();
        Assert.Empty(personen.Personen);

        eintrag = Assert.Single(await (await admin.HolenAsync($"{Org}/verwaltung/anonymisierung/einsaetze?typ={typ.Id}")).LesenAsync<List<AnonymisierbarerEinsatzDto>>(), e => e.Id == einsatz.Id);
        Assert.Equal(["replay", "protokoll", "freitexte", "teilnahmen"], eintrag.Erledigt);

        (await admin.PutAsJsonAsync($"{Org}/verwaltung/einsicht", new EinsichtDto("anonym", ["log", "replay", "aar", "aar_word", "aar_pdf"]), Ct)).EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task Einstellung_speichern_und_Rechte()
    {
        var admin = api.Mit(await _client.AnmeldenAsync(SwiftwaterApi.Admin, SwiftwaterApi.AdminPasswort));
        var einstellung = await (await admin.HolenAsync($"{Org}/verwaltung/anonymisierung")).LesenAsync<AnonymisierungDto>();
        var typ = einstellung.Typen[0].Id;
        var stufen = einstellung.Stufen.Select(s => new AnonymisierungsstufeSpeichernDto(
            s.Stufe,
            s.Stufe != "fotos",
            s.Stufe == "anzeige" ? [new TypfristDto(typ, 7, null)] : [])).ToList();

        var gespeichert = await (await admin.PutAsJsonAsync($"{Org}/verwaltung/anonymisierung", new AnonymisierungSpeichernDto(stufen, [typ]), Ct)).LesenAsync<AnonymisierungDto>();
        Assert.False(gespeichert.Stufen.Single(s => s.Stufe == "fotos").Angeboten);
        var frist = Assert.Single(gespeichert.Stufen[0].Fristen);
        Assert.Equal(7, frist.Einsatz);
        Assert.Null(frist.Uebung);
        Assert.False(gespeichert.Typen.Single(t => t.Id == typ).Sicherung);

        // RC-04: Fristen in der Datenschutzerklärung; ausgeschaltete Stufen fehlen
        var rechtliches = await (await admin.HolenAsync($"{Org}/rechtliches")).LesenAsync<RechtlicheSeiteDto>();
        Assert.Contains(rechtliches.Fristen, f => f.Stufe == "anzeige" && f.TageEinsatz == 7);
        Assert.DoesNotContain(rechtliches.Fristen, f => f.Stufe == "fotos");

        var ungueltig = stufen.Select(s => s with { Fristen = [new TypfristDto(typ, -1, null)] }).ToList();
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync($"{Org}/verwaltung/anonymisierung", new AnonymisierungSpeichernDto(ungueltig, []), Ct)).StatusCode);

        // Zurück auf die Vorgaben
        var vorgaben = einstellung.Stufen.Select(s => new AnonymisierungsstufeSpeichernDto(s.Stufe, true, [])).ToList();
        (await admin.PutAsJsonAsync($"{Org}/verwaltung/anonymisierung", new AnonymisierungSpeichernDto(vorgaben, []), Ct)).EnsureSuccessStatusCode();

        var (person, _) = await MitgliedAsync(admin, "ohneanon1");
        Assert.Equal(HttpStatusCode.Forbidden, (await person.HolenAsync($"{Org}/verwaltung/anonymisierung")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await person.SendenAsync($"{Org}/verwaltung/anonymisierung/anwenden", new AnonymisierenDto([Guid.NewGuid()], ["anzeige"]))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.SendenAsync($"{Org}/verwaltung/anonymisierung/anwenden", new AnonymisierenDto([], ["anzeige"]))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.SendenAsync($"{Org}/verwaltung/anonymisierung/anwenden", new AnonymisierenDto([Guid.NewGuid()], ["x"]))).StatusCode);
    }
}
