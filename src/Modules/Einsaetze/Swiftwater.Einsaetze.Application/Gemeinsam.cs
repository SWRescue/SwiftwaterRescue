using System.Text.Json;
using System.Text.Json.Nodes;
using Swiftwater.Einsaetze.Contracts;
using Swiftwater.Einsaetze.Domain;
using Swiftwater.Einsatzkonfiguration.Contracts;
using Swiftwater.Foederation.Contracts;
using Swiftwater.SharedKernel;

namespace Swiftwater.Einsaetze.Application;

/// <summary>Inhalte der Anfragen zwischen den Servern eines gemeinsamen Einsatzes (ADR 0040).</summary>
internal static partial class Verbundformat
{
    public const string Optionen = "einsatz/optionen";
    public const string Start = "einsatz/start";
    public const string Nachricht = "einsatz/nachricht";
    public const string Ende = "einsatz/ende";

    public static JsonNode? Node<T>(T wert) => JsonSerializer.SerializeToNode(wert, JsonSerializerOptions.Web);

    public static Result<T> Lesen<T>(JsonNode? daten)
        where T : class
    {
        try
        {
            if (daten?.Deserialize<T>(JsonSerializerOptions.Web) is { } wert)
            {
                return wert;
            }
        }
        catch (JsonException)
        {
            // unten als ungültig gemeldet
        }

        return Fehler.Validierung("foederation.anfrage_ungueltig", "Die Anfrage des Partners ist ungültig.");
    }

    public sealed record OptionenDaten(string Typ, bool Personen = false);

    public sealed record OptionenAntwort(bool Typ, IReadOnlyList<PartnerGruppeDto> Gruppen, IReadOnlyList<PartnerPersonDto>? Personen = null);

    public sealed record StartDaten(Guid Schluessel, string Typ, string Meldung, DateTimeOffset? Alarmzeit, IReadOnlyList<Guid> Gruppen, IReadOnlyList<string> Beteiligte, IReadOnlyList<Guid>? Leitung = null);

    public sealed record StartAntwort(Guid Einsatz);

    public sealed record NachrichtDaten(Guid Schluessel, Guid Kennung, string Organisation, string Name, string Text, DateTimeOffset Zeit);

    public sealed record EndeDaten(Guid Schluessel, string Organisation);
}

/// <summary>
/// Gemeinsame Einsätze mit Partnerorganisationen (PO-04, PO-05, PO-09). Die auslösende Organisation (Gastgeber)
/// vermittelt im Stern: Start, Nachbieten, Nachrichten und Ende laufen über sie.
/// </summary>
public sealed class Verbunddienst(EinsatzDienst dienst, IPartnerverzeichnis? partner = null)
{
    private static readonly Fehler Ungueltig = Fehler.Validierung("einsatz.partner_ungueltig", "Mindestens eine Partnerorganisation ist nicht bereit.");

    /// <summary>Freigegebene Gruppen der Partner für den Typ; nur wer alle Einsatzgruppen aufbieten darf (PO-04).</summary>
    public async Task<IReadOnlyList<PartnerAufgebotDto>> OptionenAsync(Guid akteur, Guid typId, CancellationToken ct) =>
        partner is null || !(await dienst.AufgebotsrechtAsync(akteur, ct)).Alle ? [] : await OptionenAsync(typId, false, ct);

    /// <summary>Freigegebene Gruppen der Partner, für gemeinsame Übungen mit deren Personen (PO-10); ohne Rechteprüfung.</summary>
    public async Task<IReadOnlyList<PartnerAufgebotDto>> OptionenAsync(Guid typId, bool personen, CancellationToken ct)
    {
        if (partner is null)
        {
            return [];
        }

        var liste = new List<PartnerAufgebotDto>();
        // Nacheinander: der Aufruf teilt sich den Datenbankkontext dieser Anfrage
        foreach (var p in (await partner.PartnerAsync(ct)).Where(p => p.Bereit).OrderBy(p => p.Name, StringComparer.CurrentCulture))
        {
            var antwort = await partner.SendenAsync(p.Id, Verbundformat.Optionen, Verbundformat.Node(new Verbundformat.OptionenDaten(typId.ToString(), personen)), ct);
            if (!antwort.Ok)
            {
                liste.Add(new PartnerAufgebotDto(p.Id, p.Name, [], antwort.Fehlercode));
                continue;
            }

            var o = Verbundformat.Lesen<Verbundformat.OptionenAntwort>(antwort.Daten);
            liste.Add(!o.IstErfolg
                ? new PartnerAufgebotDto(p.Id, p.Name, [], o.Fehler.Code)
                : o.Wert.Typ
                    ? new PartnerAufgebotDto(p.Id, p.Name, o.Wert.Gruppen, null, personen ? o.Wert.Personen ?? [] : null)
                    : new PartnerAufgebotDto(p.Id, p.Name, [], "foederation.typ_fehlt"));
        }

        return liste;
    }

    /// <summary>Prüft die Auswahl vor dem Start bzw. Nachbieten (PO-04).</summary>
    public async Task<Result> PruefenAsync(Guid akteur, IReadOnlyList<PartnerAuswahl>? auswahl, CancellationToken ct)
    {
        if (auswahl is null or { Count: 0 })
        {
            return Result.Erfolg();
        }

        if (!(await dienst.AufgebotsrechtAsync(akteur, ct)).Alle)
        {
            return Fehler.Verboten("einsatz.aufgebot_verboten", "Partnerorganisationen aufbieten darf nur, wer alle Einsatzgruppen aufbieten darf.");
        }

        if (partner is null)
        {
            return Ungueltig;
        }

        var bereit = (await partner.PartnerAsync(ct)).Where(p => p.Bereit).Select(p => p.Id).ToHashSet();
        return auswahl.All(a => bereit.Contains(a.PartnerId) && a.Gruppen.Count > 0) && auswahl.Select(a => a.PartnerId).Distinct().Count() == auswahl.Count
            ? Result.Erfolg()
            : Ungueltig;
    }

    /// <summary>Partner aufbieten (Gastgeber): verknüpften Einsatz anlegen bzw. dort nachbieten (PO-05).</summary>
    public async Task<Result> AufbietenAsync(Einsatz einsatz, Guid akteur, IReadOnlyList<PartnerAuswahl>? auswahl, CancellationToken ct)
    {
        if (auswahl is null or { Count: 0 } || partner is null)
        {
            return Result.Erfolg();
        }

        var verbund = await dienst.Speicher.VerbundAsync(einsatz.Id, ct);
        if (verbund is { Gastgeber: false })
        {
            return Fehler.Konflikt("einsatz.verbund_mitglied", "Partnerorganisationen bietet nur die auslösende Organisation auf.");
        }

        if (verbund is null)
        {
            verbund = Verbund.AlsGastgeber(einsatz.Id);
            dienst.Speicher.Hinzufuegen(verbund);
        }

        var namen = (await partner.PartnerAsync(ct)).ToDictionary(p => p.Id, p => p.Name);
        foreach (var a in auswahl)
        {
            verbund.PartnerSetzen(a.PartnerId, namen.GetValueOrDefault(a.PartnerId, "?"), null, null, []);
        }

        var eigener = await partner.EigenerNameAsync(ct);
        var beteiligte = verbund.Partner.Select(p => p.Name).Prepend(eigener).ToList();
        foreach (var p in verbund.Partner.ToList())
        {
            var gewaehlt = auswahl.FirstOrDefault(a => a.PartnerId == p.PartnerId);
            var gruppen = gewaehlt?.Gruppen ?? [];
            var leitung = p.EinsatzId is null ? gewaehlt?.Leitung ?? [] : [];
            if (gruppen.Count == 0 && leitung.Count == 0 && p.EinsatzId is null)
            {
                continue;
            }

            // Bisherige Partner erhalten nur die neue Liste der Beteiligten
            var daten = new Verbundformat.StartDaten(verbund.Schluessel, einsatz.EinsatztypId.ToString(), einsatz.Meldung, einsatz.Alarmzeit, gruppen,
                [.. beteiligte.Where(n => n != p.Name)], leitung.Count > 0 ? leitung : null);
            var antwort = await partner.SendenAsync(p.PartnerId, Verbundformat.Start, Verbundformat.Node(daten), ct);
            var start = antwort.Ok ? Verbundformat.Lesen<Verbundformat.StartAntwort>(antwort.Daten) : null;
            verbund.PartnerSetzen(p.PartnerId, p.Name, start is { IstErfolg: true } ? start.Wert.Einsatz.ToString() : null,
                antwort.Ok ? start?.IstErfolg == false ? start.Fehler.Code : null : antwort.Fehlercode,
                antwort.Ok ? gruppen.Select(g => g.ToString()) : []);
        }

        dienst.Loggen(einsatz.Id, akteur == Guid.Empty ? null : akteur, "partner", new Dictionary<string, string>
        {
            ["partner"] = string.Join(", ", auswahl.Select(a => namen.GetValueOrDefault(a.PartnerId, "?"))),
        });
        await dienst.Speicher.SpeichernAsync(ct);

        // Bisherige Rettlinge auch bei neu verknüpften Partnern (PO-08); der Empfänger gleicht nur Unterschiede ab
        var rettlinge = (await dienst.Speicher.RettlingeAsync(einsatz.Id, ct)).Where(r => !r.Entfernt).ToList();
        if (rettlinge.Count > 0)
        {
            foreach (var r in rettlinge)
            {
                await WeitergebenAsync(verbund, Verbundformat.Rettling, RettlingDaten(verbund, r, eigener, null), null, ct);
            }

            await dienst.Speicher.SpeichernAsync(ct);
        }

        return Result.Erfolg();
    }

    /// <summary>Nachricht in den gemeinsamen Kanal (PO-09): hier speichern und an die übrigen weitergeben.</summary>
    public async Task<Result<GemeinsamNachrichtDto>> SchreibenAsync(Guid akteur, Guid einsatzId, string? text, CancellationToken ct)
    {
        var geladen = await dienst.LadenAsync(akteur, einsatzId, ct);
        if (!geladen.IstErfolg)
        {
            return geladen.Fehler;
        }

        var k = geladen.Wert;
        if (await dienst.Speicher.VerbundAsync(einsatzId, ct) is not { } verbund || partner is null)
        {
            return Fehler.NichtGefunden("einsatz.verbund_fehlt", "Dieser Einsatz ist kein gemeinsamer Einsatz.");
        }

        if (EinsatzDienst.FunktionPruefen(k, EinsatzDienst.FunktionNachrichten) is { IstErfolg: false } aus)
        {
            return aus.Fehler;
        }

        if (!k.DarfNachrichtenSenden || !k.Einsatz.Laeuft || verbund.Beendet is not null)
        {
            return Fehler.Verboten("nachricht.senden_verboten", "Du darfst in diesem Einsatz keine Nachrichten senden.");
        }

        var name = (await dienst.MitgliederAsync(ct)).FirstOrDefault(m => m.KontoId == akteur)?.Name ?? "?";
        var organisation = await partner.EigenerNameAsync(ct);
        var neu = Verbundnachricht.Neu(einsatzId, Guid.CreateVersion7(), organisation, name, akteur, text, dienst.Jetzt);
        if (!neu.IstErfolg)
        {
            return neu.Fehler;
        }

        var n = neu.Wert;
        Speichern(n);
        await dienst.Speicher.SpeichernAsync(ct);
        var daten = Verbundformat.Node(new Verbundformat.NachrichtDaten(verbund.Schluessel, n.Kennung, n.Organisation, n.Name, n.Text, n.Zeit));
        await WeitergebenAsync(verbund, Verbundformat.Nachricht, daten, null, ct);
        await dienst.Meldungen.GeaendertAsync(einsatzId, ct);
        return new GemeinsamNachrichtDto(n.Id, n.Organisation, n.Name, n.Text, n.Zeit, true);
    }

    /// <summary>Einsatzende melden: der Gastgeber beendet die verknüpften, ein Mitglied meldet sein Ende (PO-09).</summary>
    public async Task BeendetAsync(Guid einsatzId, CancellationToken ct)
    {
        if (partner is null || await dienst.Speicher.VerbundAsync(einsatzId, ct) is not { } verbund || verbund.Beendet is not null)
        {
            return;
        }

        if (verbund.Gastgeber)
        {
            verbund.Beenden(dienst.Jetzt);
            await dienst.Speicher.SpeichernAsync(ct);
        }

        var daten = Verbundformat.Node(new Verbundformat.EndeDaten(verbund.Schluessel, await partner.EigenerNameAsync(ct)));
        await WeitergebenAsync(verbund, Verbundformat.Ende, daten, null, ct);
    }

    /// <summary>Gemeinsamer Teil der Lage oder null.</summary>
    public async Task<GemeinsamDto?> LageAsync(EinsatzKontext k, CancellationToken ct)
    {
        if (await dienst.Speicher.VerbundAsync(k.Einsatz.Id, ct) is not { } verbund)
        {
            return null;
        }

        var kanal = k.FunktionAn(EinsatzDienst.FunktionNachrichten);
        IReadOnlyList<GemeinsamNachrichtDto> nachrichten = kanal && k.DarfNachrichtenLesen
            ? [.. (await dienst.Speicher.VerbundnachrichtenAsync(k.Einsatz.Id, ct)).OrderBy(n => n.Zeit)
                .Select(n => new GemeinsamNachrichtDto(n.Id, n.Organisation, n.Name, n.Text, n.Zeit, n.KontoId is { } id && id == k.Akteur))]
            : [];
        IReadOnlyList<GemeinsamOrganisationDto> organisationen = verbund.Gastgeber
            ? [.. verbund.Partner.Select(p => new GemeinsamOrganisationDto(p.Name, false, p.EinsatzId is null ? p.Fehler ?? "foederation.nicht_erreichbar" : p.Fehler, p.Beendet))]
            : [new GemeinsamOrganisationDto(verbund.GastgeberName, true, null, verbund.Beendet is not null), .. verbund.Beteiligte.Select(n => new GemeinsamOrganisationDto(n, false, null, false))];
        return new GemeinsamDto(verbund.Gastgeber, organisationen, nachrichten,
            kanal && k.DarfNachrichtenSenden && k.Einsatz.Laeuft && verbund.Beendet is null, verbund.Beendet);
    }

    /// <summary>Rettling mit den Partnern teilen (PO-08): ganzer Stand an die übrigen Organisationen.</summary>
    public async Task RettlingTeilenAsync(Guid akteur, Guid einsatzId, Guid rettlingId, CancellationToken ct)
    {
        if (partner is null || await dienst.Speicher.VerbundAsync(einsatzId, ct) is not { Beendet: null } verbund)
        {
            return;
        }

        if ((await dienst.Speicher.RettlingeAsync(einsatzId, ct)).FirstOrDefault(r => r.Id == rettlingId) is not { } r)
        {
            return;
        }

        r.Teilen();
        await dienst.Speicher.SpeichernAsync(ct);
        var person = akteur == Guid.Empty ? null : (await dienst.MitgliederAsync(ct)).FirstOrDefault(m => m.KontoId == akteur)?.Name;
        await WeitergebenAsync(verbund, Verbundformat.Rettling, RettlingDaten(verbund, r, await partner.EigenerNameAsync(ct), person), null, ct);
    }

    private static JsonNode? RettlingDaten(Verbund verbund, Rettling r, string organisation, string? person) =>
        Verbundformat.Node(new Verbundformat.RettlingDaten(verbund.Schluessel, r.Teilen(), r.Name, r.Beschreibung, r.Breite, r.Laenge,
            r.Gerettet is not null, r.Entfernt, organisation, person));

    internal void Speichern(Verbundnachricht n)
    {
        dienst.Speicher.Hinzufuegen(n);
        dienst.Loggen(n.EinsatzId, n.KontoId, "jmsg", new Dictionary<string, string>
        {
            ["organisation"] = n.Organisation,
            ["name"] = n.Name,
            ["text"] = n.Text,
        });
    }

    /// <summary>Beim Gastgeber an alle verknüpften Partner ausser <paramref name="ausser"/>, beim Mitglied an den Gastgeber.</summary>
    internal async Task WeitergebenAsync(Verbund verbund, string route, JsonNode? daten, Guid? ausser, CancellationToken ct)
    {
        if (partner is null)
        {
            return;
        }

        if (!verbund.Gastgeber)
        {
            if (verbund.GastgeberPartnerId is { } g && g != ausser)
            {
                await partner.SendenAsync(g, route, daten?.DeepClone(), ct);
            }

            return;
        }

        var fehler = false;
        foreach (var p in verbund.Partner.Where(p => p.EinsatzId is not null && p.PartnerId != ausser).ToList())
        {
            var antwort = await partner.SendenAsync(p.PartnerId, route, daten?.DeepClone(), ct);
            if (antwort.Ok != (p.Fehler is null))
            {
                verbund.PartnerSetzen(p.PartnerId, p.Name, null, antwort.Ok ? null : antwort.Fehlercode, []);
                fehler = true;
            }
        }

        if (fehler)
        {
            await dienst.Speicher.SpeichernAsync(ct);
        }
    }
}

/// <summary>Was der Partner hier für seinen Einsatztyp aufbieten darf (PO-03).</summary>
public sealed class VerbundOptionenRoute(EinsatzDienst dienst) : IPartnerroute
{
    public string Name => Verbundformat.Optionen;

    public async Task<Result<JsonNode?>> VerarbeitenAsync(Partneranfrage anfrage, CancellationToken ct)
    {
        var daten = Verbundformat.Lesen<Verbundformat.OptionenDaten>(anfrage.Daten);
        if (!daten.IstErfolg)
        {
            return daten.Fehler;
        }

        var typ = anfrage.Freigabe.EigenerTyp(daten.Wert.Typ) is { } id ? await dienst.Einsatzkonfiguration.EinsatztypAsync(id, ct) : null;
        if (typ is not { Aktiv: true })
        {
            return Verbundformat.Node(new Verbundformat.OptionenAntwort(false, []));
        }

        var aktive = (await dienst.MitgliederAsync(ct)).Select(m => m.KontoId).ToHashSet();
        var gruppen = (await dienst.AufbietbareGruppenAsync(typ, ct)).Where(g => anfrage.Freigabe.DarfAufbieten(g.Id))
            .Select(g => new PartnerGruppeDto(g.Id, g.Name, g.Mitglieder.Count(aktive.Contains))).ToList();

        // PO-10: Personen für die Übungsleitung einer gemeinsamen Übung, nur wenn der Typ Planungen erlaubt
        var personen = daten.Wert.Personen && typ.Planungen
            ? (await dienst.MitgliederAsync(ct)).OrderBy(m => m.Name, StringComparer.CurrentCulture).Select(m => new PartnerPersonDto(m.KontoId, m.Name)).ToList()
            : null;
        return Verbundformat.Node(new Verbundformat.OptionenAntwort(true, gruppen, personen));
    }
}

/// <summary>Verknüpften Einsatz anlegen oder dort nachbieten (PO-05); die Aufgebotenen werden nach dem eigenen Typ alarmiert.</summary>
public sealed class VerbundStartRoute(EinsatzDienst dienst) : IPartnerroute
{
    public string Name => Verbundformat.Start;

    public async Task<Result<JsonNode?>> VerarbeitenAsync(Partneranfrage anfrage, CancellationToken ct)
    {
        var gelesen = Verbundformat.Lesen<Verbundformat.StartDaten>(anfrage.Daten);
        if (!gelesen.IstErfolg)
        {
            return gelesen.Fehler;
        }

        var d = gelesen.Wert;
        var typ = anfrage.Freigabe.EigenerTyp(d.Typ ?? string.Empty) is { } id ? await dienst.Einsatzkonfiguration.EinsatztypAsync(id, ct) : null;
        if (typ is not { Aktiv: true })
        {
            return Fehler.Validierung("foederation.typ_fehlt", "Für diesen Einsatztyp ist beim Partner nichts zugeordnet.");
        }

        var gruppen = (d.Gruppen ?? []).Distinct().ToList();
        var aufbietbar = await dienst.AufbietbareGruppenAsync(typ, ct);
        if (gruppen.Any(g => !anfrage.Freigabe.DarfAufbieten(g) || !aufbietbar.Any(a => a.Id == g)))
        {
            return Fehler.Verboten("foederation.gruppe_verboten", "Mindestens eine dieser Einsatzgruppen ist nicht freigegeben.");
        }

        var verbund = await dienst.Speicher.VerbundNachSchluesselAsync(d.Schluessel, ct);
        if (verbund is not null && (verbund.Gastgeber || verbund.GastgeberPartnerId != anfrage.PartnerId))
        {
            return Fehler.Verboten("foederation.verbund_fremd", "Dieser gemeinsame Einsatz gehört einer anderen Organisation.");
        }

        if (verbund is not null)
        {
            return await NachbietenAsync(verbund, typ, gruppen, d.Beteiligte ?? [], ct);
        }

        // PO-10: Übungsleitung einer gemeinsamen Übung (aktive Personen hier, ohne Alarm), nur bei Typen mit Planungen
        var aktive = (await dienst.MitgliederAsync(ct)).Select(m => m.KontoId).ToHashSet();
        var leitung = typ.Planungen ? (d.Leitung ?? []).Where(aktive.Contains).Distinct().Take(20).ToList() : [];
        if (gruppen.Count == 0 && leitung.Count == 0)
        {
            return Fehler.Validierung("einsatz.aufgebot_leer", "Wähle mindestens eine Einsatzgruppe.");
        }

        var neu = Einsatz.Starten(new EinsatzStart(
            typ.Id, typ.Name, typ.Farbe, typ.Kategorie, d.Meldung, d.Alarmzeit is { } a && a > dienst.Jetzt.AddHours(-24) && a <= dienst.Jetzt ? a : null,
            dienst.Jetzt, Guid.Empty, gruppen, [], false, null, leitung, Aufzeichnen: typ.Aufzeichnung));
        if (!neu.IstErfolg)
        {
            return neu.Fehler;
        }

        var einsatz = neu.Wert;
        dienst.Speicher.Hinzufuegen(einsatz);
        var v = Verbund.AlsMitglied(einsatz.Id, d.Schluessel, anfrage.PartnerId, anfrage.PartnerName);
        v.BeteiligteSetzen(d.Beteiligte ?? []);
        dienst.Speicher.Hinzufuegen(v);
        dienst.Loggen(einsatz.Id, null, "start", new Dictionary<string, string>
        {
            ["typ"] = typ.Name,
            ["meldung"] = einsatz.Meldung,
            ["alarmzeit"] = einsatz.Alarmzeit.ToString("O"),
            ["gruppen"] = string.Join(", ", aufbietbar.Where(g => einsatz.Gruppen.Contains(g.Id)).Select(g => g.Name)),
            ["alle"] = "0",
            ["bezug"] = string.Empty,
            ["system"] = anfrage.PartnerName,
        });
        Aufzeichnen.BeimStart(dienst, einsatz, null);
        await dienst.Speicher.SpeichernAsync(ct);
        await EinsatzStartenHandler.AlarmierenAsync(dienst, einsatz, typ, null, Guid.Empty, ct);
        await dienst.Meldungen.GeaendertAsync(einsatz.Id, ct);
        return Verbundformat.Node(new Verbundformat.StartAntwort(einsatz.Id));
    }

    private async Task<Result<JsonNode?>> NachbietenAsync(Verbund verbund, EinsatztypDto typ, List<Guid> gruppen, IReadOnlyList<string> beteiligte, CancellationToken ct)
    {
        if (await dienst.Speicher.EinsatzAsync(verbund.EinsatzId, ct) is not { } einsatz)
        {
            return Fehler.NichtGefunden("einsatz.nicht_gefunden", "Diesen Einsatz gibt es nicht.");
        }

        verbund.BeteiligteSetzen(beteiligte);
        if (gruppen.Count > 0 && einsatz.Laeuft)
        {
            var vorher = (await dienst.AufgeboteneAsync(einsatz, typ, null, ct)).ToHashSet();
            var neu = einsatz.Nachbieten(gruppen, [], false);
            if (neu.IstErfolg && !neu.Wert.Leer)
            {
                var namen = (await dienst.GruppenAsync(ct)).Where(g => neu.Wert.Gruppen.Contains(g.Id)).Select(g => g.Name);
                dienst.Loggen(einsatz.Id, null, "nachgeboten", new Dictionary<string, string>
                {
                    ["gruppen"] = string.Join(", ", namen),
                    ["personen"] = string.Empty,
                    ["alle"] = "0",
                });
                await dienst.Speicher.SpeichernAsync(ct);
                var neue = (await dienst.AufgeboteneAsync(einsatz, typ, neu.Wert, ct)).Where(x => !vorher.Contains(x)).ToList();
                await EinsatzStartenHandler.AlarmierenAsync(dienst, einsatz, typ, new Aufgebot([], neue, false), Guid.Empty, ct);
            }
        }

        await dienst.Speicher.SpeichernAsync(ct);
        await dienst.Meldungen.GeaendertAsync(einsatz.Id, ct);
        return Verbundformat.Node(new Verbundformat.StartAntwort(einsatz.Id));
    }
}

/// <summary>Nachricht im gemeinsamen Kanal von einem Partner (PO-09); der Gastgeber gibt sie an die übrigen weiter.</summary>
public sealed class VerbundNachrichtRoute(EinsatzDienst dienst, Verbunddienst verbunddienst) : IPartnerroute
{
    public string Name => Verbundformat.Nachricht;

    public async Task<Result<JsonNode?>> VerarbeitenAsync(Partneranfrage anfrage, CancellationToken ct)
    {
        var gelesen = Verbundformat.Lesen<Verbundformat.NachrichtDaten>(anfrage.Daten);
        if (!gelesen.IstErfolg)
        {
            return gelesen.Fehler;
        }

        var d = gelesen.Wert;
        if (await VerbundAsync(dienst, anfrage, d.Schluessel, ct) is not { } verbund)
        {
            return Fehler.Verboten("foederation.verbund_fremd", "Dieser gemeinsame Einsatz gehört einer anderen Organisation.");
        }

        if ((await dienst.Speicher.VerbundnachrichtenAsync(verbund.EinsatzId, ct)).Any(n => n.Kennung == d.Kennung))
        {
            return (JsonNode?)null;
        }

        // Zeit des Empfangs: die Uhren der Server können abweichen
        var neu = Verbundnachricht.Neu(verbund.EinsatzId, d.Kennung, d.Organisation, d.Name, null, d.Text, dienst.Jetzt);
        if (!neu.IstErfolg)
        {
            return neu.Fehler;
        }

        verbunddienst.Speichern(neu.Wert);
        await dienst.Speicher.SpeichernAsync(ct);
        if (verbund.Gastgeber)
        {
            await verbunddienst.WeitergebenAsync(verbund, Name, anfrage.Daten, anfrage.PartnerId, ct);
        }

        await dienst.Meldungen.GeaendertAsync(verbund.EinsatzId, ct);
        return (JsonNode?)null;
    }

    /// <summary>Verbund zum Schlüssel, wenn der anfragende Partner daran beteiligt ist.</summary>
    internal static async Task<Verbund?> VerbundAsync(EinsatzDienst dienst, Partneranfrage anfrage, Guid schluessel, CancellationToken ct) =>
        await dienst.Speicher.VerbundNachSchluesselAsync(schluessel, ct) is { } v
        && (v.Gastgeber ? v.Partner.Any(p => p.PartnerId == anfrage.PartnerId && p.EinsatzId is not null) : v.GastgeberPartnerId == anfrage.PartnerId)
            ? v
            : null;
}

/// <summary>
/// Einsatzende eines Partners (PO-09): Beendet der Gastgeber, endet der verknüpfte Einsatz hier; beendet ein Mitglied,
/// hält der Gastgeber es fest.
/// </summary>
public sealed class VerbundEndeRoute(EinsatzDienst dienst, IEnumerable<ITeilnahmeBeendet> beendet) : IPartnerroute
{
    public string Name => Verbundformat.Ende;

    public async Task<Result<JsonNode?>> VerarbeitenAsync(Partneranfrage anfrage, CancellationToken ct)
    {
        var gelesen = Verbundformat.Lesen<Verbundformat.EndeDaten>(anfrage.Daten);
        if (!gelesen.IstErfolg)
        {
            return gelesen.Fehler;
        }

        if (await VerbundNachrichtRoute.VerbundAsync(dienst, anfrage, gelesen.Wert.Schluessel, ct) is not { } verbund)
        {
            return Fehler.Verboten("foederation.verbund_fremd", "Dieser gemeinsame Einsatz gehört einer anderen Organisation.");
        }

        if (verbund.Gastgeber)
        {
            verbund.PartnerBeendet(anfrage.PartnerId);
            await dienst.Speicher.SpeichernAsync(ct);
            await dienst.Meldungen.GeaendertAsync(verbund.EinsatzId, ct);
            return (JsonNode?)null;
        }

        verbund.Beenden(dienst.Jetzt);
        if (await dienst.Speicher.EinsatzAsync(verbund.EinsatzId, ct) is { Laeuft: true } einsatz)
        {
            var typ = await dienst.Einsatzkonfiguration.EinsatztypAsync(einsatz.EinsatztypId, ct);
            var teilnahmen = await dienst.Speicher.TeilnahmenAsync([einsatz.Id], ct);
            var aktive = teilnahmen.Where(t => t.Aktiv).ToList();
            einsatz.Beenden(Guid.Empty, dienst.Jetzt);
            foreach (var t in aktive)
            {
                t.Austreten(dienst.Jetzt, entfernt: false);
            }

            await Aufzeichnen.SchliessenAsync(dienst, einsatz.Id, ct);
            dienst.Loggen(einsatz.Id, null, "partner_ende", new Dictionary<string, string> { ["organisation"] = anfrage.PartnerName });
            await dienst.Speicher.SpeichernAsync(ct);
            await TeilnahmeEnde.MeldenAsync(beendet, einsatz.Id, null, ct);
            var stufe = typ?.WirksameStufeEnde ?? "Normal";
            await dienst.MeldenAsync([.. aktive.Select(t => t.KontoId)], new MeldungDto("ende", string.Empty, einsatz.Id, stufe, einsatz.Typname, einsatz.Meldung, einsatz.Typfarbe, null), ct);
            await Feedbackhilfe.AutomatischAsync(dienst, einsatz, ct);
        }
        else
        {
            await dienst.Speicher.SpeichernAsync(ct);
        }

        await dienst.Meldungen.GeaendertAsync(verbund.EinsatzId, ct);
        return (JsonNode?)null;
    }
}

/// <summary>Was man bei den Partnerorganisationen für einen Einsatztyp aufbieten kann (PO-04).</summary>
public sealed record PartnerAufgebotAbfrage(Guid Akteur, Guid EinsatztypId);

public sealed class PartnerAufgebotAbfrageHandler(Verbunddienst verbund) : IHandler<PartnerAufgebotAbfrage, IReadOnlyList<PartnerAufgebotDto>>
{
    public async Task<Result<IReadOnlyList<PartnerAufgebotDto>>> Handle(PartnerAufgebotAbfrage anfrage, CancellationToken ct) =>
        Result<IReadOnlyList<PartnerAufgebotDto>>.Erfolg(await verbund.OptionenAsync(anfrage.Akteur, anfrage.EinsatztypId, ct));
}

/// <summary>Nachricht in den gemeinsamen Kanal (PO-09).</summary>
public sealed record GemeinsamSchreibenBefehl(Guid Akteur, Guid EinsatzId, GemeinsamNachrichtAnfrage Daten);

public sealed class GemeinsamSchreibenHandler(Verbunddienst verbund) : IHandler<GemeinsamSchreibenBefehl, GemeinsamNachrichtDto>
{
    public Task<Result<GemeinsamNachrichtDto>> Handle(GemeinsamSchreibenBefehl anfrage, CancellationToken ct) =>
        verbund.SchreibenAsync(anfrage.Akteur, anfrage.EinsatzId, anfrage.Daten.Text, ct);
}
