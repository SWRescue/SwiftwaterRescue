using System.Net;
using System.Text;
using Swiftwater.Einsaetze.Contracts;
using Swiftwater.Einsatzkonfiguration.Contracts;
using Swiftwater.Identitaet.Contracts;
using Swiftwater.Organisation.Contracts;

namespace Swiftwater.Api.IntegrationTests;

/// <summary>Etappe 9g: Einsatzfeedback und AAR-Arbeitsplatz (LO-17 bis LO-20) über die API mit SQL Server.</summary>
public sealed class FeedbackTests(SwiftwaterApi api) : IClassFixture<SwiftwaterApi>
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

    private static async Task<Guid> EinsatzAsync(HttpClient admin, Guid typ, Guid gruppe, IEnumerable<HttpClient> teilnehmende, string meldung)
    {
        var konfiguration = await (await admin.HolenAsync($"{Org}/einsatzkonfiguration")).LesenAsync<EinsatzkonfigurationDto>();
        var option = konfiguration.Einrueckoptionen.Single(o => o.Code == "coordinator");
        var einsatz = await (await admin.SendenAsync($"{Org}/einsaetze", new EinsatzStartenAnfrage(typ, meldung, null, [gruppe], null, false, null, true))).LesenAsync<EinsatzKurzDto>();
        foreach (var t in teilnehmende)
        {
            (await t.SendenAsync($"{Org}/einsaetze/{einsatz.Id}/annehmen", new AnnehmenAnfrage(option.Id, true))).EnsureSuccessStatusCode();
        }

        (await admin.SendenAsync($"{Org}/einsaetze/{einsatz.Id}/beenden", new { })).EnsureSuccessStatusCode();
        return einsatz.Id;
    }

    [Fact]
    public async Task Anfordern_beantworten_erinnern_abschliessen()
    {
        var admin = api.Mit(await _client.AnmeldenAsync(SwiftwaterApi.Admin, SwiftwaterApi.AdminPasswort));
        var adminId = (await (await admin.HolenAsync("/api/konto/ich")).LesenAsync<IchDto>()).Id;
        var (rita, ritaId) = await MitgliedAsync(admin, "Rita Feedback");
        var (otto, ottoId) = await MitgliedAsync(admin, "Otto Feedback");
        var gruppe = await (await admin.SendenAsync($"{Org}/gruppen", new GruppeSpeichernAnfrage("Feedback", null, false, true, [adminId, ritaId, ottoId]))).LesenAsync<GruppeDto>();
        var typ = (await (await admin.HolenAsync($"{Org}/einsatzkonfiguration")).LesenAsync<EinsatzkonfigurationDto>()).Einsatztypen.Single(t => t.Name == "Einsatz").Id;

        // LO-18: Standardfragen; automatische Anforderung für den Typ, Abschnitt im Dokument, PDF auch in Arbeit
        var einrichtung = await (await admin.HolenAsync($"{Org}/verwaltung/review-einrichtung")).LesenAsync<RevieweinrichtungDto>();
        Assert.NotNull(einrichtung.Feedback);
        Assert.Equal(["q1", "q2", "q3", "q4"], einrichtung.Feedback.Felder.Select(f => f.Id));
        Assert.Contains("fb", einrichtung.Abschnitte);
        var fragen = einrichtung.Feedback.Felder.Append(new ReviewfeldDto(null, "check", "Material vollständig", null, null)).ToList();
        einrichtung = await (await admin.ErsetzenAsync($"{Org}/verwaltung/review-einrichtung", einrichtung with
        {
            Downloads = [.. einrichtung.Downloads, "pdf:wip"],
            Feedback = einrichtung.Feedback with { Typen = [typ], Felder = fragen, Tage = 5 },
        })).LesenAsync<RevieweinrichtungDto>();
        Assert.Equal("q5", einrichtung.Feedback!.Felder[4].Id);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.ErsetzenAsync($"{Org}/verwaltung/review-einrichtung", einrichtung with { Feedback = einrichtung.Feedback with { Tage = 0 } })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.ErsetzenAsync($"{Org}/verwaltung/review-einrichtung", einrichtung with
        {
            Feedback = einrichtung.Feedback with { Felder = [new ReviewfeldDto(null, "img", "Bilder", null, null)] },
        })).StatusCode);

        // LO-17: Das Ende fordert automatisch an; gefragt sind alle Teilnehmenden
        var einsatz = await EinsatzAsync(admin, typ, gruppe.Id, [admin, rita, otto], "Person im Fluss");
        var feedback = await (await admin.HolenAsync($"{Org}/verwaltung/reviews/{einsatz}/feedback")).LesenAsync<FeedbackDto>();
        Assert.NotNull(feedback.Anfrage);
        Assert.True(feedback.Anfrage.Offen);
        Assert.Null(feedback.Anfrage.Von);
        Assert.Equal(3, feedback.Anfrage.Gefragt);
        Assert.Equal(0, feedback.Anfrage.Beantwortet);
        Assert.True(feedback.DarfAnfordern);

        // Antworten unter «Meine Einsätze», auch ohne Einsicht; geprüft je Art und änderbar
        (await admin.ErsetzenAsync($"{Org}/verwaltung/einsicht", new EinsichtDto("aus", []))).EnsureSuccessStatusCode();
        var meine = await (await rita.HolenAsync($"{Org}/meine/einsaetze/feedback")).LesenAsync<MeineFeedbacksDto>();
        var offen = Assert.Single(meine.Anfragen);
        Assert.Equal(einsatz, offen.EinsatzId);
        Assert.Null(offen.Beantwortet);
        var leer = await rita.ErsetzenAsync($"{Org}/meine/einsaetze/{einsatz}/feedback", new MeinFeedbackSpeichernDto(new Dictionary<string, string?> { ["q5"] = "0" }));
        Assert.Equal("feedback.leer", await leer.CodeAsync());
        Assert.Equal("feedback.wert_ungueltig", await (await rita.ErsetzenAsync($"{Org}/meine/einsaetze/{einsatz}/feedback", new MeinFeedbackSpeichernDto(new Dictionary<string, string?> { ["q4"] = "super" }))).CodeAsync());
        (await rita.ErsetzenAsync($"{Org}/meine/einsaetze/{einsatz}/feedback", new MeinFeedbackSpeichernDto(new Dictionary<string, string?> { ["q1"] = "Schnell vor Ort", ["q4"] = "gut" }))).EnsureSuccessStatusCode();
        var mein = await (await rita.ErsetzenAsync($"{Org}/meine/einsaetze/{einsatz}/feedback", new MeinFeedbackSpeichernDto(new Dictionary<string, string?> { ["q1"] = "Schnell vor Ort", ["q4"] = "sehr gut", ["q5"] = "1" }))).LesenAsync<MeinFeedbackDto>();
        Assert.NotNull(mein.Beantwortet);
        Assert.Equal("sehr gut", mein.Werte["q4"]);

        feedback = await (await admin.HolenAsync($"{Org}/verwaltung/reviews/{einsatz}/feedback")).LesenAsync<FeedbackDto>();
        var antwort = Assert.Single(feedback.Antworten);
        Assert.Equal("Rita Feedback", antwort.Name);
        Assert.Equal(1, feedback.Anfrage!.Beantwortet);
        Assert.Contains("Otto Feedback", feedback.Anfrage.Ausstehend);
        var anonym = await (await admin.HolenAsync($"{Org}/verwaltung/reviews/{einsatz}/feedback?anonym=true")).LesenAsync<FeedbackDto>();
        Assert.DoesNotContain("Rita", anonym.Antworten[0].Name, StringComparison.Ordinal);
        Assert.Empty(anonym.Anfrage!.Ausstehend);

        // Im Review und im Dokument
        var review = await (await admin.HolenAsync($"{Org}/verwaltung/reviews/{einsatz}")).LesenAsync<ReviewDto>();
        Assert.Single(review.Feedback);
        var pdf = await admin.HolenAsync($"{Org}/verwaltung/reviews/{einsatz}/dokument?format=pdf");
        pdf.EnsureSuccessStatusCode();
        Assert.Equal("%PDF", Encoding.ASCII.GetString(await pdf.Content.ReadAsByteArrayAsync(Ct), 0, 4));

        // Erinnern: alle ohne Antwort ausser der anfordernden Person
        var erinnert = await (await admin.SendenAsync($"{Org}/verwaltung/reviews/{einsatz}/feedback", new FeedbackAnfordernDto(3, "Bitte bis Freitag"))).LesenAsync<FeedbackAngefordertDto>();
        Assert.Equal(1, erinnert.Benachrichtigt);
        Assert.NotNull(erinnert.Feedback.Anfrage!.Erinnert);
        Assert.Equal("Bitte bis Freitag", erinnert.Feedback.Anfrage.Mitteilung);
        Assert.Equal("feedback.frist_ungueltig", await (await admin.SendenAsync($"{Org}/verwaltung/reviews/{einsatz}/feedback", new FeedbackAnfordernDto(91, null))).CodeAsync());

        // Abschliessen: keine Antworten mehr; erneut anfordern öffnet wieder
        feedback = await (await admin.SendenAsync($"{Org}/verwaltung/reviews/{einsatz}/feedback/schliessen", new { })).LesenAsync<FeedbackDto>();
        Assert.False(feedback.Anfrage!.Offen);
        Assert.Empty((await (await otto.HolenAsync($"{Org}/meine/einsaetze/feedback")).LesenAsync<MeineFeedbacksDto>()).Anfragen);
        Assert.Equal("feedback.nicht_offen", await (await otto.ErsetzenAsync($"{Org}/meine/einsaetze/{einsatz}/feedback", new MeinFeedbackSpeichernDto(new Dictionary<string, string?> { ["q1"] = "x" }))).CodeAsync());
        (await admin.SendenAsync($"{Org}/verwaltung/reviews/{einsatz}/feedback", new FeedbackAnfordernDto(null, null))).EnsureSuccessStatusCode();
        Assert.Single((await (await otto.HolenAsync($"{Org}/meine/einsaetze/feedback")).LesenAsync<MeineFeedbacksDto>()).Anfragen);

        // LO-19: Einsatzlog im Arbeitsplatz
        var log = await (await admin.HolenAsync($"{Org}/verwaltung/reviews/{einsatz}/log")).LesenAsync<IReadOnlyList<EinsatzlogDto>>();
        Assert.Contains(log, l => l.Art == "ende");

        // Nach der Freigabe keine Antworten und kein Anfordern mehr
        (await admin.SendenAsync($"{Org}/verwaltung/reviews/{einsatz}/status", new ReviewStatusDto(1))).EnsureSuccessStatusCode();
        Assert.Empty((await (await otto.HolenAsync($"{Org}/meine/einsaetze/feedback")).LesenAsync<MeineFeedbacksDto>()).Anfragen);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.SendenAsync($"{Org}/verwaltung/reviews/{einsatz}/feedback", new FeedbackAnfordernDto(null, null))).StatusCode);
        Assert.False((await (await admin.HolenAsync($"{Org}/verwaltung/reviews/{einsatz}/feedback")).LesenAsync<FeedbackDto>()).DarfAnfordern);

        // LO-20: Nach der Anonymisierung keine offenen Anfragen mehr
        var zweiter = await EinsatzAsync(admin, typ, gruppe.Id, [admin, otto], "Zweiter Einsatz");
        Assert.Single((await (await otto.HolenAsync($"{Org}/meine/einsaetze/feedback")).LesenAsync<MeineFeedbacksDto>()).Anfragen);
        (await admin.SendenAsync($"{Org}/verwaltung/anonymisierung/anwenden", new AnonymisierenDto([zweiter], ["freitexte"]))).EnsureSuccessStatusCode();
        Assert.Empty((await (await otto.HolenAsync($"{Org}/meine/einsaetze/feedback")).LesenAsync<MeineFeedbacksDto>()).Anfragen);

        (await admin.ErsetzenAsync($"{Org}/verwaltung/einsicht", new EinsichtDto("anonym", ["log", "replay", "aar", "aar_word", "aar_pdf"]))).EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task Rechte()
    {
        var admin = api.Mit(await _client.AnmeldenAsync(SwiftwaterApi.Admin, SwiftwaterApi.AdminPasswort));
        var (person, _) = await MitgliedAsync(admin, "ohnefeedback1");
        Assert.Equal(HttpStatusCode.Forbidden, (await person.HolenAsync($"{Org}/verwaltung/reviews/{Guid.NewGuid()}/feedback")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await person.SendenAsync($"{Org}/verwaltung/reviews/{Guid.NewGuid()}/feedback", new FeedbackAnfordernDto(null, null))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await person.HolenAsync($"{Org}/verwaltung/reviews/{Guid.NewGuid()}/log")).StatusCode);
        Assert.Empty((await (await person.HolenAsync($"{Org}/meine/einsaetze/feedback")).LesenAsync<MeineFeedbacksDto>()).Anfragen);
    }
}
