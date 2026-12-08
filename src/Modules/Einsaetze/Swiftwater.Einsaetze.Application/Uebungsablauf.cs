using Swiftwater.Einsaetze.Contracts;
using Swiftwater.Einsaetze.Domain;
using Swiftwater.SharedKernel;

namespace Swiftwater.Einsaetze.Application;

/// <summary>
/// Übungselemente ausführen (UE-02, UE-03): Rettlinge und externe Einsatzkräfte wie von Hand erfasst, mit Log und
/// Benachrichtigung der offenen Apps. Die Rechte (Übungsleitung) prüft das Modul Planungen.
/// </summary>
public sealed class Uebungsablauf(EinsatzDienst dienst) : IUebungsablauf
{
    public async Task<Result<UebungsrettlingDto>> RettlingAsync(Guid einsatzId, Guid? akteur, string? name, string? beschreibung, CancellationToken ct)
    {
        var e = await LaufendAsync(einsatzId, EinsatzDienst.FunktionRettlinge, ct);
        if (!e.IstErfolg)
        {
            return e.Fehler!;
        }

        var liste = await dienst.Speicher.RettlingeAsync(einsatzId, ct);
        var neu = Rettling.Erfassen(einsatzId, liste.Count == 0 ? 1 : liste.Max(x => x.Nummer) + 1, name, beschreibung);
        if (!neu.IstErfolg)
        {
            return neu.Fehler;
        }

        dienst.Speicher.Hinzufuegen(neu.Wert);
        dienst.Loggen(einsatzId, akteur, "rettling_neu", new Dictionary<string, string>
        {
            ["name"] = neu.Wert.Name ?? string.Empty,
            ["nummer"] = neu.Wert.Nummer.ToString(System.Globalization.CultureInfo.InvariantCulture),
        });
        await dienst.Speicher.SpeichernAsync(ct);
        await dienst.Meldungen.GeaendertAsync(einsatzId, ct);
        return new UebungsrettlingDto(neu.Wert.Id, neu.Wert.Nummer);
    }

    public async Task<UebungsrettlingDto?> RettlingSuchenAsync(Guid einsatzId, Guid rettlingId, CancellationToken ct) =>
        (await dienst.Speicher.RettlingeAsync(einsatzId, ct)).FirstOrDefault(r => r.Id == rettlingId && !r.Entfernt) is { } r
            ? new UebungsrettlingDto(r.Id, r.Nummer)
            : null;

    public async Task<Result<Guid>> ExterneAsync(Guid einsatzId, Guid? akteur, ExterneAnfrage daten, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(daten);
        var e = await LaufendAsync(einsatzId, EinsatzDienst.FunktionExterne, ct);
        if (!e.IstErfolg)
        {
            return e.Fehler!;
        }

        var d = daten;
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

        if (d.SpezialrolleId is { } rid && (await dienst.KonfigurationAsync(ct)).Spezialrollen.FirstOrDefault(r => r.Id == rid) is not { Aktiv: true })
        {
            return Fehler.Validierung("einsatz.rolle_ungueltig", "Diese Spezialrolle gibt es hier nicht.");
        }

        var neu = Externe.Erfassen(einsatzId, new ExterneAngaben(d.Name, d.Beschreibung, d.SpezialrolleId, d.Kuerzel, d.Farbe, d.Breite, d.Laenge));
        if (!neu.IstErfolg)
        {
            return neu.Fehler;
        }

        dienst.Speicher.Hinzufuegen(neu.Wert);
        dienst.Loggen(einsatzId, akteur, "extern_neu", new Dictionary<string, string> { ["name"] = neu.Wert.Name });
        await dienst.Speicher.SpeichernAsync(ct);
        await dienst.Meldungen.GeaendertAsync(einsatzId, ct);
        return neu.Wert.Id;
    }

    public async Task<Result> ExterneEntfernenAsync(Guid einsatzId, Guid? akteur, Guid externeId, CancellationToken ct)
    {
        var e = await LaufendAsync(einsatzId, null, ct);
        if (!e.IstErfolg)
        {
            return e;
        }

        if ((await dienst.Speicher.ExterneAsync(einsatzId, ct)).FirstOrDefault(x => x.Id == externeId && !x.Entfernt) is { } externe)
        {
            externe.Entfernen();
            dienst.Loggen(einsatzId, akteur, "extern_entfernt", new Dictionary<string, string> { ["name"] = externe.Name });
            await dienst.Speicher.SpeichernAsync(ct);
            await dienst.Meldungen.GeaendertAsync(einsatzId, ct);
        }

        return Result.Erfolg();
    }

    public async Task NachrichtAsync(Guid einsatzId, Guid absender, string text, CancellationToken ct)
    {
        var geladen = await dienst.LadenAsync(absender, einsatzId, ct);
        if (!geladen.IstErfolg || !geladen.Wert.FunktionAn(EinsatzDienst.FunktionNachrichten) || !geladen.Wert.Einsatz.Laeuft)
        {
            return;
        }

        var k = geladen.Wert;
        var nachricht = Nachricht.Senden(einsatzId, absender, text, [], null, null, dienst.Jetzt);
        if (!nachricht.IstErfolg)
        {
            return;
        }

        dienst.Speicher.Hinzufuegen(nachricht.Wert);
        await dienst.Speicher.SpeichernAsync(ct);
        var name = await dienst.NameAsync(absender, ct);
        var ziel = k.Aktive.Select(t => t.KontoId).Where(x => x != absender).Distinct().ToList();
        await dienst.MeldenAsync(ziel, new MeldungDto("nachricht", string.Empty, einsatzId, k.Typ?.WirksameStufeNachrichten ?? "Normal", name, nachricht.Wert.Text, k.Einsatz.Typfarbe, null), ct);
        await dienst.Meldungen.GeaendertAsync(einsatzId, ct);
    }

    public async Task NachrichtAnAsync(Guid einsatzId, Guid absender, string text, IReadOnlyList<Guid> empfaenger, double? breite, double? laenge, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(empfaenger);
        var geladen = await dienst.LadenAsync(absender, einsatzId, ct);
        if (!geladen.IstErfolg || !geladen.Wert.FunktionAn(EinsatzDienst.FunktionNachrichten) || !geladen.Wert.Einsatz.Laeuft)
        {
            return;
        }

        var k = geladen.Wert;
        var aktive = k.Aktive.Select(t => t.KontoId).ToHashSet();
        var ziel = empfaenger.Where(aktive.Contains).Distinct().ToList();
        if (ziel.Count == 0)
        {
            return;
        }

        var nachricht = Nachricht.Senden(einsatzId, absender, text, ziel, breite, laenge, dienst.Jetzt);
        if (!nachricht.IstErfolg)
        {
            return;
        }

        dienst.Speicher.Hinzufuegen(nachricht.Wert);
        await dienst.Speicher.SpeichernAsync(ct);
        var name = await dienst.NameAsync(absender, ct);
        await dienst.MeldenAsync([.. ziel.Where(x => x != absender)], new MeldungDto("nachricht", string.Empty, einsatzId, k.Typ?.WirksameStufeNachrichten ?? "Normal", name, nachricht.Wert.Text, k.Einsatz.Typfarbe, null), ct);
        await dienst.Meldungen.GeaendertAsync(einsatzId, ct);
    }

    public async Task<Result> RolleSetzenAsync(Guid einsatzId, Guid? akteur, Guid kontoId, Guid spezialrolleId, CancellationToken ct)
    {
        var e = await LaufendAsync(einsatzId, null, ct);
        if (!e.IstErfolg)
        {
            return e;
        }

        var einsatz = await dienst.Speicher.EinsatzAsync(einsatzId, ct);
        var rolle = (await dienst.KonfigurationAsync(ct)).Spezialrollen.FirstOrDefault(r => r.Id == spezialrolleId);
        if (rolle is not { Aktiv: true } || rolle.Kategorie != einsatz!.Kategorie)
        {
            return Fehler.Validierung("einsatz.rolle_ungueltig", "Diese Spezialrolle gibt es hier nicht.");
        }

        var teilnahme = (await dienst.Speicher.TeilnahmenAsync([einsatzId], ct)).FirstOrDefault(t => t.KontoId == kontoId && t.Aktiv);
        if (teilnahme is null || teilnahme.SpezialrolleId == spezialrolleId)
        {
            return Result.Erfolg();
        }

        teilnahme.RolleSetzen(spezialrolleId);
        dienst.Loggen(einsatzId, akteur, "rolle", new Dictionary<string, string>
        {
            ["person"] = await dienst.NameAsync(kontoId, ct),
            ["rolle"] = rolle.Name,
        });
        await dienst.Speicher.SpeichernAsync(ct);
        await dienst.Meldungen.GeaendertAsync(einsatzId, ct);
        return Result.Erfolg();
    }

    public async Task<Result> NachbietenAsync(Guid akteur, Guid einsatzId, IReadOnlyList<Guid> gruppen, CancellationToken ct)
    {
        var r = await new NachbietenHandler(dienst).Handle(new NachbietenBefehl(akteur, einsatzId, new NachbietenAnfrage(gruppen, [], false)), ct);
        return r.IstErfolg ? Result.Erfolg() : r.Fehler!;
    }

    public async Task<IReadOnlyList<ExterneStandDto>> ExterneListeAsync(Guid einsatzId, CancellationToken ct) =>
        [.. (await dienst.Speicher.ExterneAsync(einsatzId, ct))
            .Where(x => !x.Entfernt)
            .Select(x => new ExterneStandDto(x.Id, new ExterneAnfrage(x.Name, x.Beschreibung, x.SpezialrolleId, x.Kuerzel, x.Farbe, x.Breite, x.Laenge, null)))];

    private async Task<Result> LaufendAsync(Guid einsatzId, string? funktion, CancellationToken ct)
    {
        if (await dienst.Speicher.EinsatzAsync(einsatzId, ct) is not { } e)
        {
            return EinsatzDienst.NichtGefunden;
        }

        if (!e.Laeuft)
        {
            return Einsatz.BeendetFehler();
        }

        if (funktion is not null)
        {
            var typ = await dienst.Einsatzkonfiguration.EinsatztypAsync(e.EinsatztypId, ct);
            var konfig = await dienst.KonfigurationAsync(ct);
            if (!konfig.Funktionen.Contains(funktion) || typ?.FunktionenAus.Contains(funktion) == true)
            {
                return Fehler.Verboten("funktion.aus", "Diese Funktion ist beim Einsatztyp ausgeschaltet.");
            }
        }

        return Result.Erfolg();
    }
}
