using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;
using Swiftwater.Einsaetze.Contracts;
using Swiftwater.Einsaetze.Domain;
using Swiftwater.SharedKernel;

namespace Swiftwater.Einsaetze.Application;

/// <summary>Nachricht senden (NA-01, NA-02, NA-05); benachrichtigt die Empfänger gemäss Stufe der Nachrichten (EI-26).</summary>
public sealed record NachrichtSendenBefehl(Guid Akteur, Guid EinsatzId, NachrichtAnfrage Daten);

public sealed class NachrichtSendenHandler(EinsatzDienst dienst) : IHandler<NachrichtSendenBefehl, NachrichtDto>
{
    public async Task<Result<NachrichtDto>> Handle(NachrichtSendenBefehl anfrage, CancellationToken ct)
    {
        var geladen = await dienst.LadenAsync(anfrage.Akteur, anfrage.EinsatzId, ct);
        if (!geladen.IstErfolg)
        {
            return geladen.Fehler;
        }

        var k = geladen.Wert;
        if (EinsatzDienst.FunktionPruefen(k, EinsatzDienst.FunktionNachrichten) is { IstErfolg: false } aus)
        {
            return aus.Fehler;
        }

        if (!k.DarfNachrichtenSenden)
        {
            return Fehler.Verboten("nachricht.senden_verboten", "Du darfst in diesem Einsatz keine Nachrichten senden.");
        }

        var teilnehmende = k.Aktive.Select(t => t.KontoId).ToHashSet();
        var empfaenger = anfrage.Daten.Empfaenger ?? [];
        if (empfaenger.Any(e => !teilnehmende.Contains(e)))
        {
            return Fehler.Validierung("nachricht.empfaenger_ungueltig", "Nachrichten gehen nur an Personen, die teilnehmen.");
        }

        var nachricht = Nachricht.Senden(k.Einsatz.Id, anfrage.Akteur, anfrage.Daten.Text, empfaenger, anfrage.Daten.Breite, anfrage.Daten.Laenge, dienst.Jetzt);
        if (!nachricht.IstErfolg)
        {
            return nachricht.Fehler;
        }

        dienst.Speicher.Hinzufuegen(nachricht.Wert);
        await dienst.Speicher.SpeichernAsync(ct);

        var name = await dienst.NameAsync(anfrage.Akteur, ct);
        var ziel = (empfaenger.Count == 0 ? teilnehmende : empfaenger.ToHashSet()).Where(x => x != anfrage.Akteur).ToList();
        await dienst.MeldenAsync(ziel, new MeldungDto("nachricht", string.Empty, k.Einsatz.Id, k.Typ?.WirksameStufeNachrichten ?? "Normal", name, nachricht.Wert.Text, k.Einsatz.Typfarbe, null), ct);
        await dienst.Meldungen.GeaendertAsync(k.Einsatz.Id, ct);
        return nachricht.Wert.AlsDto(name, anfrage.Akteur);
    }
}

/// <summary>Nachrichten gelesen bis (NA-04).</summary>
public sealed record GelesenBefehl(Guid Akteur, Guid EinsatzId, DateTimeOffset Bis);

public sealed class GelesenHandler(EinsatzDienst dienst) : IHandler<GelesenBefehl, Erledigt>
{
    public async Task<Result<Erledigt>> Handle(GelesenBefehl anfrage, CancellationToken ct)
    {
        var geladen = await dienst.LadenAsync(anfrage.Akteur, anfrage.EinsatzId, ct);
        if (!geladen.IstErfolg)
        {
            return geladen.Fehler;
        }

        var stand = await dienst.Speicher.LesestandAsync(anfrage.EinsatzId, anfrage.Akteur, ct);
        if (stand is null)
        {
            stand = Lesestand.Anlegen(anfrage.EinsatzId, anfrage.Akteur);
            dienst.Speicher.Hinzufuegen(stand);
        }

        stand.Setzen(anfrage.Bis > dienst.Jetzt ? dienst.Jetzt : anfrage.Bis);
        await dienst.Speicher.SpeichernAsync(ct);
        return Erledigt.Wert;
    }
}

/// <summary>Rettling erfassen oder ändern (RE-01, RE-02): alle Teilnehmenden.</summary>
public sealed record RettlingSpeichernBefehl(Guid Akteur, Guid EinsatzId, Guid? Id, RettlingAnfrage Daten);

/// <summary>Fundort setzen oder löschen.</summary>
public sealed record FundortBefehl(Guid Akteur, Guid EinsatzId, Guid Id, OrtAnfrage Daten);

/// <summary>«Gerettet» melden oder zurücknehmen.</summary>
public sealed record GerettetBefehl(Guid Akteur, Guid EinsatzId, Guid Id, bool Gerettet);

/// <summary>Rettling entfernen: nur die Einsatzleitung.</summary>
public sealed record RettlingEntfernenBefehl(Guid Akteur, Guid EinsatzId, Guid Id);

public sealed class RettlingHandler(EinsatzDienst dienst, Verbunddienst? verbund = null) :
    IHandler<RettlingSpeichernBefehl, RettlingDto>,
    IHandler<FundortBefehl, RettlingDto>,
    IHandler<GerettetBefehl, RettlingDto>,
    IHandler<RettlingEntfernenBefehl, Erledigt>
{
    public Task<Result<RettlingDto>> Handle(RettlingSpeichernBefehl anfrage, CancellationToken ct) =>
        AusfuehrenAsync(anfrage.Akteur, anfrage.EinsatzId, anfrage.Id, false, (k, r, liste) =>
        {
            if (r is null)
            {
                var neu = Rettling.Erfassen(k.Einsatz.Id, liste.Count == 0 ? 1 : liste.Max(x => x.Nummer) + 1, anfrage.Daten.Name, anfrage.Daten.Beschreibung);
                if (!neu.IstErfolg)
                {
                    return neu.Fehler;
                }

                dienst.Speicher.Hinzufuegen(neu.Wert);
                dienst.Loggen(k.Einsatz.Id, anfrage.Akteur, "rettling_neu", Bezeichnung(neu.Wert));
                return neu.Wert;
            }

            var ergebnis = r.Aendern(anfrage.Daten.Name, anfrage.Daten.Beschreibung);
            return ergebnis.IstErfolg ? r : ergebnis.Fehler;
        }, ct);

    public Task<Result<RettlingDto>> Handle(FundortBefehl anfrage, CancellationToken ct) =>
        AusfuehrenAsync(anfrage.Akteur, anfrage.EinsatzId, anfrage.Id, false, (k, r, _) =>
        {
            var ergebnis = r!.FundortSetzen(anfrage.Daten.Breite, anfrage.Daten.Laenge);
            if (!ergebnis.IstErfolg)
            {
                return ergebnis.Fehler;
            }

            dienst.Loggen(k.Einsatz.Id, anfrage.Akteur, anfrage.Daten.Breite is null ? "rettling_fundort_weg" : "rettling_fundort", Bezeichnung(r));
            if (r is { Breite: { } breite, Laenge: { } laenge })
            {
                // AR-03: markierte Rettling-Standorte, solange die Aufzeichnung läuft
                Aufzeichnen.Punkt(dienst, k.Einsatz, Spurart.Rettling, r.Id.ToString(), null, breite, laenge, dienst.Jetzt);
            }

            return r;
        }, ct);

    public Task<Result<RettlingDto>> Handle(GerettetBefehl anfrage, CancellationToken ct) =>
        AusfuehrenAsync(anfrage.Akteur, anfrage.EinsatzId, anfrage.Id, false, (k, r, _) =>
        {
            if ((r!.Gerettet is not null) != anfrage.Gerettet)
            {
                r.GerettetSetzen(anfrage.Gerettet, dienst.Jetzt);
                dienst.Loggen(k.Einsatz.Id, anfrage.Akteur, anfrage.Gerettet ? "rettling_gerettet" : "rettling_vermisst", Bezeichnung(r));
            }

            return r;
        }, ct);

    public async Task<Result<Erledigt>> Handle(RettlingEntfernenBefehl anfrage, CancellationToken ct)
    {
        var ergebnis = await AusfuehrenAsync(anfrage.Akteur, anfrage.EinsatzId, anfrage.Id, true, (k, r, _) =>
        {
            r!.Entfernen();
            dienst.Loggen(k.Einsatz.Id, anfrage.Akteur, "rettling_entfernt", Bezeichnung(r));
            return r;
        }, ct);
        return ergebnis.IstErfolg ? Erledigt.Wert : ergebnis.Fehler;
    }

    private static Dictionary<string, string> Bezeichnung(Rettling r) =>
        new() { ["name"] = r.Name ?? string.Empty, ["nummer"] = r.Nummer.ToString(System.Globalization.CultureInfo.InvariantCulture) };

    private async Task<Result<RettlingDto>> AusfuehrenAsync(Guid akteur, Guid einsatzId, Guid? id, bool nurLeitung, Func<EinsatzKontext, Rettling?, IReadOnlyList<Rettling>, Result<Rettling>> aktion, CancellationToken ct)
    {
        var geladen = await dienst.LadenAsync(akteur, einsatzId, ct);
        if (!geladen.IstErfolg)
        {
            return geladen.Fehler;
        }

        var k = geladen.Wert;
        if (EinsatzDienst.FunktionPruefen(k, EinsatzDienst.FunktionRettlinge) is { IstErfolg: false } aus)
        {
            return aus.Fehler;
        }

        if (!k.Einsatz.Laeuft)
        {
            return Einsatz.BeendetFehler();
        }

        if (nurLeitung ? !k.Leitung : !k.Teilnehmend)
        {
            return nurLeitung ? EinsatzDienst.KeineLeitung : EinsatzDienst.KeineTeilnahme;
        }

        var liste = await dienst.Speicher.RettlingeAsync(einsatzId, ct);
        Rettling? rettling = null;
        if (id is { } rid && (rettling = liste.FirstOrDefault(r => r.Id == rid && !r.Entfernt)) is null)
        {
            return Fehler.NichtGefunden("rettling.nicht_gefunden", "Diesen Rettling gibt es nicht.");
        }

        var ergebnis = aktion(k, rettling, liste);
        if (!ergebnis.IstErfolg)
        {
            return ergebnis.Fehler;
        }

        await dienst.Speicher.SpeichernAsync(ct);
        await dienst.Meldungen.GeaendertAsync(einsatzId, ct);
        if (verbund is not null)
        {
            // PO-08: im gemeinsamen Einsatz sind Rettlinge geteilt
            await verbund.RettlingTeilenAsync(akteur, einsatzId, ergebnis.Wert.Id, ct);
        }

        return Abbildung.AlsDto(ergebnis.Wert);
    }
}

/// <summary>Externe erfassen oder ändern (EX-01, EX-02): die Einsatzleitung.</summary>
public sealed record ExterneSpeichernBefehl(Guid Akteur, Guid EinsatzId, Guid? Id, ExterneAnfrage Daten);

/// <summary>Externe entfernen: die Einsatzleitung.</summary>
public sealed record ExterneEntfernenBefehl(Guid Akteur, Guid EinsatzId, Guid Id);

public sealed class ExterneHandler(EinsatzDienst dienst) : IHandler<ExterneSpeichernBefehl, ExterneDto>, IHandler<ExterneEntfernenBefehl, Erledigt>
{
    public async Task<Result<ExterneDto>> Handle(ExterneSpeichernBefehl anfrage, CancellationToken ct)
    {
        var geladen = await LadenAsync(anfrage.Akteur, anfrage.EinsatzId, ct);
        if (!geladen.IstErfolg)
        {
            return geladen.Fehler;
        }

        var k = geladen.Wert;
        var d = anfrage.Daten;
        if (d.VorlageId is { } vid)
        {
            if (await dienst.Einsatzkonfiguration.VorlageAsync(vid, ct) is not { Aktiv: true } v)
            {
                return Fehler.NichtGefunden("vorlage.nicht_gefunden", "Diese Vorlage gibt es nicht.");
            }

            d = new ExterneAnfrage(
                string.IsNullOrWhiteSpace(d.Name) ? v.Name : d.Name,
                d.Beschreibung ?? v.Beschreibung,
                d.SpezialrolleId ?? v.SpezialrolleId,
                d.Kuerzel ?? v.Kuerzel,
                d.Farbe ?? v.Farbe,
                d.Breite ?? v.Breite,
                d.Breite is null ? v.Laenge : d.Laenge,
                vid);
        }

        if (d.SpezialrolleId is { } rid && k.Konfig.Spezialrollen.FirstOrDefault(r => r.Id == rid) is not { Aktiv: true })
        {
            return Fehler.Validierung("einsatz.rolle_ungueltig", "Diese Spezialrolle gibt es hier nicht.");
        }

        var angaben = new ExterneAngaben(d.Name, d.Beschreibung, d.SpezialrolleId, d.Kuerzel, d.Farbe, d.Breite, d.Laenge);
        Externe externe;
        if (anfrage.Id is { } id)
        {
            if ((await dienst.Speicher.ExterneAsync(k.Einsatz.Id, ct)).FirstOrDefault(x => x.Id == id && !x.Entfernt) is not { } vorhanden)
            {
                return Fehler.NichtGefunden("externe.nicht_gefunden", "Diese externe Einsatzkraft gibt es nicht.");
            }

            var ergebnis = vorhanden.Aendern(angaben);
            if (!ergebnis.IstErfolg)
            {
                return ergebnis.Fehler;
            }

            externe = vorhanden;
        }
        else
        {
            var neu = Externe.Erfassen(k.Einsatz.Id, angaben);
            if (!neu.IstErfolg)
            {
                return neu.Fehler;
            }

            externe = neu.Wert;
            dienst.Speicher.Hinzufuegen(externe);
            dienst.Loggen(k.Einsatz.Id, anfrage.Akteur, "extern_neu", new Dictionary<string, string> { ["name"] = externe.Name });
        }

        await dienst.Speicher.SpeichernAsync(ct);
        await dienst.Meldungen.GeaendertAsync(k.Einsatz.Id, ct);
        return Abbildung.AlsDto(externe);
    }

    public async Task<Result<Erledigt>> Handle(ExterneEntfernenBefehl anfrage, CancellationToken ct)
    {
        var geladen = await LadenAsync(anfrage.Akteur, anfrage.EinsatzId, ct);
        if (!geladen.IstErfolg)
        {
            return geladen.Fehler;
        }

        if ((await dienst.Speicher.ExterneAsync(anfrage.EinsatzId, ct)).FirstOrDefault(x => x.Id == anfrage.Id && !x.Entfernt) is not { } externe)
        {
            return Fehler.NichtGefunden("externe.nicht_gefunden", "Diese externe Einsatzkraft gibt es nicht.");
        }

        externe.Entfernen();
        dienst.Loggen(anfrage.EinsatzId, anfrage.Akteur, "extern_entfernt", new Dictionary<string, string> { ["name"] = externe.Name });
        await dienst.Speicher.SpeichernAsync(ct);
        await dienst.Meldungen.GeaendertAsync(anfrage.EinsatzId, ct);
        return Erledigt.Wert;
    }

    private async Task<Result<EinsatzKontext>> LadenAsync(Guid akteur, Guid einsatzId, CancellationToken ct)
    {
        var geladen = await dienst.LadenAsync(akteur, einsatzId, ct);
        if (!geladen.IstErfolg)
        {
            return geladen.Fehler;
        }

        var k = geladen.Wert;
        if (EinsatzDienst.FunktionPruefen(k, EinsatzDienst.FunktionExterne) is { IstErfolg: false } aus)
        {
            return aus.Fehler;
        }

        return k.Leitung ? k : EinsatzDienst.KeineLeitung;
    }
}

/// <summary>Persönlicher Testalarm (EI-42): nur an die Person selbst, ohne Einsatz, sofort oder nach einer Wartezeit.</summary>
public sealed record TestalarmBefehl(Guid Akteur, string Stufe, int VerzoegerungSekunden = 0);

/// <summary>Geplanten Testalarm der Person abbrechen (EI-42).</summary>
public sealed record TestalarmAbbrechenBefehl(Guid Akteur);

public sealed class TestalarmHandler(IMeldungen meldungen, Testalarmplaner planer, IMandantKontext mandant) :
    IHandler<TestalarmBefehl, Erledigt>,
    IHandler<TestalarmAbbrechenBefehl, Erledigt>
{
    internal static readonly string[] Stufen = ["Kritisch", "Hoch", "Normal", "Leise"];

    public async Task<Result<Erledigt>> Handle(TestalarmBefehl anfrage, CancellationToken ct)
    {
        if (!Stufen.Contains(anfrage.Stufe, StringComparer.Ordinal))
        {
            return Fehler.Validierung("testalarm.stufe_ungueltig", "Unbekannte Stufe.");
        }

        if (anfrage.VerzoegerungSekunden is < 0 or > 60)
        {
            return Fehler.Validierung("testalarm.verzoegerung_ungueltig", "Wartezeit 0 bis 60 Sekunden.");
        }

        if (anfrage.VerzoegerungSekunden > 0)
        {
            planer.Planen(mandant.MandantId, mandant.Verbindungsname, anfrage.Akteur, anfrage.Stufe, TimeSpan.FromSeconds(anfrage.VerzoegerungSekunden));
            return Erledigt.Wert;
        }

        await SendenAsync(meldungen, anfrage.Akteur, anfrage.Stufe, ct);
        return Erledigt.Wert;
    }

    public Task<Result<Erledigt>> Handle(TestalarmAbbrechenBefehl anfrage, CancellationToken ct)
    {
        planer.Abbrechen(mandant.MandantId, anfrage.Akteur);
        return Task.FromResult<Result<Erledigt>>(Erledigt.Wert);
    }

    internal static Task SendenAsync(IMeldungen meldungen, Guid konto, string stufe, CancellationToken ct) =>
        meldungen.SendenAsync([konto], new MeldungDto("test", string.Empty, null, stufe, "Testalarm", stufe, null, null), push: true, ct);
}

/// <summary>
/// Geplante Testalarme (EI-42) im Speicher des Servers: je Person höchstens einer, abbrechbar; nach einem Neustart des
/// Servers entfallen sie (die Person startet den Test neu).
/// </summary>
public sealed class Testalarmplaner(IServiceScopeFactory scopes, TimeProvider zeit)
{
    private readonly ConcurrentDictionary<(MandantId, Guid), CancellationTokenSource> _geplant = new();

    public void Planen(MandantId mandant, string verbindung, Guid konto, string stufe, TimeSpan warten)
    {
        var quelle = new CancellationTokenSource();
        if (_geplant.TryRemove((mandant, konto), out var alt))
        {
            alt.Cancel();
            alt.Dispose();
        }

        _geplant[(mandant, konto)] = quelle;
        _ = AusfuehrenAsync(mandant, verbindung, konto, stufe, warten, quelle);
    }

    public bool Abbrechen(MandantId mandant, Guid konto)
    {
        if (!_geplant.TryRemove((mandant, konto), out var quelle))
        {
            return false;
        }

        quelle.Cancel();
        quelle.Dispose();
        return true;
    }

    public bool IstGeplant(MandantId mandant, Guid konto) => _geplant.ContainsKey((mandant, konto));

    private async Task AusfuehrenAsync(MandantId mandant, string verbindung, Guid konto, string stufe, TimeSpan warten, CancellationTokenSource quelle)
    {
        try
        {
            await Task.Delay(warten, zeit, quelle.Token);
            if (!_geplant.TryRemove(new KeyValuePair<(MandantId, Guid), CancellationTokenSource>((mandant, konto), quelle)))
            {
                return;
            }

            using var scope = scopes.CreateScope();
            scope.ServiceProvider.GetRequiredService<IMandantKontextSetzen>().Setzen(mandant, verbindung);
            await TestalarmHandler.SendenAsync(scope.ServiceProvider.GetRequiredService<IMeldungen>(), konto, stufe, CancellationToken.None);
            quelle.Dispose();
        }
        catch (OperationCanceledException)
        {
            // abgebrochen
        }
#pragma warning disable CA1031 // Ein fehlgeschlagener Testalarm darf den Server nicht stören.
        catch (Exception)
#pragma warning restore CA1031
        {
            // Versand fehlgeschlagen: wie beim sofortigen Testalarm ohne weitere Folgen
        }
    }
}

public sealed class EinsatzVerzeichnis(IEinsatzSpeicher speicher, IMeldungen meldungen, TimeProvider zeit, IEnumerable<ITeilnahmeBeendet> beendet) : IEinsatzVerzeichnis
{
    public Task<bool> KommtVorAsync(Guid kontoId, CancellationToken ct) => speicher.KommtVorAsync(kontoId, ct);

    public async Task<IReadOnlyList<EinsatzEintragDto>> LetzteAsync(int anzahl, CancellationToken ct) =>
        [.. (await speicher.EinsaetzeAsync(zeit.GetUtcNow().AddYears(-1), ct))
            .OrderByDescending(e => e.Alarmzeit)
            .Take(anzahl)
            .Select(e => new EinsatzEintragDto(e.Id, e.Typname, e.Meldung, e.Alarmzeit, e.Laeuft))];

    public async Task AustragenAsync(Guid kontoId, CancellationToken ct)
    {
        var aktive = await speicher.AktiveTeilnahmenAsync(kontoId, ct);
        foreach (var t in aktive)
        {
            t.Austreten(zeit.GetUtcNow(), entfernt: true);
            speicher.Hinzufuegen(Logeintrag.Schreiben(t.EinsatzId, zeit.GetUtcNow(), t.KontoId, "deaktiviert", null));
        }

        if (aktive.Count > 0)
        {
            await speicher.SpeichernAsync(ct);
            foreach (var t in aktive)
            {
                await TeilnahmeEnde.MeldenAsync(beendet, t.EinsatzId, kontoId, ct);
                await meldungen.GeaendertAsync(t.EinsatzId, ct);
            }
        }
    }
}
