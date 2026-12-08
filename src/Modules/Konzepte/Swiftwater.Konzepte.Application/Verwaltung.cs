using Swiftwater.Einsaetze.Contracts;
using Swiftwater.Einsatzkonfiguration.Contracts;
using Swiftwater.Identitaet.Contracts;
using Swiftwater.Konzepte.Contracts;
using Swiftwater.Konzepte.Domain;
using Swiftwater.Lage.Contracts;
using Swiftwater.Organisation.Contracts;
using Swiftwater.SharedKernel;

namespace Swiftwater.Konzepte.Application;

public sealed record KonzepteAbfrage(Guid Akteur);

public sealed record KonzeptNeuBefehl(KonzeptAnfrage Daten);

public sealed record KonzeptAendernBefehl(Guid Id, KonzeptAnfrage Daten);

public sealed record KonzeptKopierenBefehl(Guid Id);

public sealed record KonzeptAktivBefehl(Guid Id, bool Aktiv);

public sealed record KonzeptVerschiebenBefehl(Guid Id, int Richtung);

public sealed record KonzeptLoeschenBefehl(Guid Akteur, Guid Id);

public sealed record KonzepttypBefehl(Guid EinsatztypId, KonzepttypAnfrage Daten);

public sealed record KonzeptquellenAbfrage;

public sealed record AusEinsatzAbfrage(Guid EinsatzId);

/// <summary>Einsatzkonzepte in der Verwaltung (KZ-01 bis KZ-04, KZ-10; Recht «Einsatzkonzepte verwalten»).</summary>
public sealed class KonzepteVerwaltung(
    IKonzepteSpeicher speicher,
    IEinsatzkonfiguration konfiguration,
    IGruppenVerzeichnis gruppen,
    IMitgliederVerzeichnis mitglieder,
    IBerechtigungen berechtigungen,
    IEinsatzVerzeichnis einsaetze,
    IKonzeptlage lage,
    IUebungsablauf ablauf,
    IEinsatzorte orte,
    TimeProvider zeit) :
    IHandler<KonzepteAbfrage, KonzepteVerwaltungDto>,
    IHandler<KonzeptNeuBefehl, KonzeptDto>,
    IHandler<KonzeptAendernBefehl, KonzeptDto>,
    IHandler<KonzeptKopierenBefehl, KonzeptDto>,
    IHandler<KonzeptAktivBefehl, KonzeptDto>,
    IHandler<KonzeptVerschiebenBefehl, Erledigt>,
    IHandler<KonzeptLoeschenBefehl, Erledigt>,
    IHandler<KonzepttypBefehl, KonzepttypDto>,
    IHandler<KonzeptquellenAbfrage, IReadOnlyList<KonzeptquelleDto>>,
    IHandler<AusEinsatzAbfrage, KonzeptAnfrage>
{
    public const int KonzepteMax = 500;

    /// <summary>Rand um die Lage beim Übernehmen aus einem Einsatz, in Grad (etwa 300 m).</summary>
    private const double Rand = 0.003;

    private static readonly Fehler Fehlt = Fehler.NichtGefunden("konzepte.nicht_gefunden", "Dieses Einsatzkonzept gibt es nicht.");

    public async Task<Result<KonzepteVerwaltungDto>> Handle(KonzepteAbfrage anfrage, CancellationToken ct)
    {
        var alle = await speicher.KonzepteAsync(ct);
        var ladungen = (await speicher.AlleLadungenAsync(ct)).Where(l => l.Zustand is Ladezustand.Geladen or Ladezustand.Entfernt).ToLookup(l => l.KonzeptId);
        var k = await konfiguration.KonfigurationAsync(ct);
        var verhalten = (await speicher.TypverhaltenAsync(ct)).ToDictionary(v => v.EinsatztypId);
        var vergleich = StringComparer.CurrentCultureIgnoreCase;
        return new KonzepteVerwaltungDto(
            [.. alle.OrderBy(x => x.Sortierung).Select(x => Dto(x, ladungen[x.Id]))],
            [.. k.Einsatztypen.Where(t => t.Aktiv).OrderBy(t => t.Reihenfolge).Select(t => Typ(t, verhalten.GetValueOrDefault(t.Id)))],
            [.. k.Spezialrollen.Where(r => r.Aktiv).OrderBy(r => r.Name, vergleich).Select(r => new KonzeptwahlDto(r.Id, r.Name, r.Farbe))],
            [.. (await gruppen.GruppenAsync(ct)).Where(g => g.Aktiv).OrderBy(g => g.Name, vergleich).Select(g => new KonzeptwahlDto(g.Id, g.Name, g.Farbe))],
            [.. (await mitglieder.ImMandantAsync(ct)).Where(m => m.Status != MitgliedStatus.Deaktiviert).OrderBy(m => m.Name, vergleich).Select(m => new KonzeptwahlDto(m.KontoId, m.Name, null))],
            [.. (await konfiguration.VorlagenAsync(ct)).Where(v => v.Aktiv).OrderBy(v => v.Name, vergleich).Select(v => new KonzeptwahlDto(v.Id, v.Name, v.Farbe))],
            (await berechtigungen.ImMandantAsync(anfrage.Akteur, ct)).Hat(Rechte.EndgueltigLoeschen));
    }

    public async Task<Result<KonzeptDto>> Handle(KonzeptNeuBefehl anfrage, CancellationToken ct)
    {
        var alle = await speicher.KonzepteAsync(ct);
        if (alle.Count >= KonzepteMax)
        {
            return Fehler.Konflikt("konzepte.zu_viele", $"Höchstens {KonzepteMax} Einsatzkonzepte.");
        }

        var daten = await PruefenAsync(anfrage.Daten, ct);
        if (!daten.IstErfolg)
        {
            return daten.Fehler;
        }

        var k = Konzept.Neu(daten.Wert, alle.Count == 0 ? 1 : alle.Max(x => x.Sortierung) + 1, true, zeit.GetUtcNow());
        if (!k.IstErfolg)
        {
            return k.Fehler;
        }

        speicher.Hinzufuegen(k.Wert);
        await speicher.SpeichernAsync(ct);
        return Dto(k.Wert, []);
    }

    public async Task<Result<KonzeptDto>> Handle(KonzeptAendernBefehl anfrage, CancellationToken ct)
    {
        if ((await speicher.KonzepteAsync(ct)).FirstOrDefault(x => x.Id == anfrage.Id) is not { } k)
        {
            return Fehlt;
        }

        var daten = await PruefenAsync(anfrage.Daten, ct);
        if (!daten.IstErfolg)
        {
            return daten.Fehler;
        }

        var r = k.Aendern(daten.Wert);
        if (!r.IstErfolg)
        {
            return r.Fehler!;
        }

        await speicher.SpeichernAsync(ct);
        return await DtoAsync(k, ct);
    }

    public async Task<Result<KonzeptDto>> Handle(KonzeptKopierenBefehl anfrage, CancellationToken ct)
    {
        var alle = await speicher.KonzepteAsync(ct);
        if (alle.FirstOrDefault(x => x.Id == anfrage.Id) is not { } k)
        {
            return Fehlt;
        }

        if (alle.Count >= KonzepteMax)
        {
            return Fehler.Konflikt("konzepte.zu_viele", $"Höchstens {KonzepteMax} Einsatzkonzepte.");
        }

        var kopie = k.Kopieren($"{k.Name} (Kopie)", alle.Max(x => x.Sortierung) + 1, zeit.GetUtcNow());
        speicher.Hinzufuegen(kopie);
        await speicher.SpeichernAsync(ct);
        return Dto(kopie, []);
    }

    public async Task<Result<KonzeptDto>> Handle(KonzeptAktivBefehl anfrage, CancellationToken ct)
    {
        if ((await speicher.KonzepteAsync(ct)).FirstOrDefault(x => x.Id == anfrage.Id) is not { } k)
        {
            return Fehlt;
        }

        k.AktivSetzen(anfrage.Aktiv);
        await speicher.SpeichernAsync(ct);
        return await DtoAsync(k, ct);
    }

    public async Task<Result<Erledigt>> Handle(KonzeptVerschiebenBefehl anfrage, CancellationToken ct)
    {
        var alle = (await speicher.KonzepteAsync(ct)).OrderBy(x => x.Sortierung).ToList();
        var i = alle.FindIndex(x => x.Id == anfrage.Id);
        if (i < 0)
        {
            return Fehlt;
        }

        var j = i + Math.Sign(anfrage.Richtung);
        if (j >= 0 && j < alle.Count && j != i)
        {
            (alle[i], alle[j]) = (alle[j], alle[i]);
            for (var n = 0; n < alle.Count; n++)
            {
                alle[n].SortierungSetzen(n + 1);
            }

            await speicher.SpeichernAsync(ct);
        }

        return Erledigt.Wert;
    }

    /// <summary>Ein schon geladenes Konzept löscht nur, wer das Recht «endgültig löschen» hat (KZ-10).</summary>
    public async Task<Result<Erledigt>> Handle(KonzeptLoeschenBefehl anfrage, CancellationToken ct)
    {
        if ((await speicher.KonzepteAsync(ct)).FirstOrDefault(x => x.Id == anfrage.Id) is not { } k)
        {
            return Fehlt;
        }

        var ladungen = (await speicher.AlleLadungenAsync(ct)).Where(l => l.KonzeptId == k.Id).ToList();
        if (ladungen.Any(l => l.Zustand is Ladezustand.Geladen or Ladezustand.Entfernt)
            && !(await berechtigungen.ImMandantAsync(anfrage.Akteur, ct)).Hat(Rechte.EndgueltigLoeschen))
        {
            return Fehler.Konflikt("konzepte.geladen", "Dieses Konzept wurde schon geladen und lässt sich nur deaktivieren.");
        }

        foreach (var l in ladungen)
        {
            speicher.Entfernen(l);
        }

        speicher.Entfernen(k);
        await speicher.SpeichernAsync(ct);
        return Erledigt.Wert;
    }

    public async Task<Result<KonzepttypDto>> Handle(KonzepttypBefehl anfrage, CancellationToken ct)
    {
        if (await konfiguration.EinsatztypAsync(anfrage.EinsatztypId, ct) is not { } typ)
        {
            return Fehler.NichtGefunden("einsatztyp.nicht_gefunden", "Diesen Einsatztyp gibt es nicht.");
        }

        if (Konzeptabbildung.VerhaltenLesen(anfrage.Daten.Verhalten) is not { } verhalten)
        {
            return Fehler.Validierung("konzepte.verhalten", "Unbekanntes Verhalten.");
        }

        var v = (await speicher.TypverhaltenAsync(ct)).FirstOrDefault(x => x.EinsatztypId == typ.Id);
        if (v is null)
        {
            v = Typverhalten.Neu(typ.Id, verhalten, anfrage.Daten.Anschluss);
            speicher.Hinzufuegen(v);
        }
        else
        {
            v.Setzen(verhalten, anfrage.Daten.Anschluss);
        }

        await speicher.SpeichernAsync(ct);
        return Typ(typ, v);
    }

    public async Task<Result<IReadOnlyList<KonzeptquelleDto>>> Handle(KonzeptquellenAbfrage anfrage, CancellationToken ct) =>
        Result.Erfolg<IReadOnlyList<KonzeptquelleDto>>(
            [.. (await einsaetze.LetzteAsync(100, ct)).Select(e => new KonzeptquelleDto(e.Id, e.Typname, e.Meldung, e.Alarmzeit, e.Laeuft))]);

    /// <summary>Entwurf aus der Lage eines Einsatzes (KZ-10): Markierungen, Bereiche, Linien und Externe; Geltung um die Lage.</summary>
    public async Task<Result<KonzeptAnfrage>> Handle(AusEinsatzAbfrage anfrage, CancellationToken ct)
    {
        if ((await einsaetze.LetzteAsync(100, ct)).FirstOrDefault(e => e.Id == anfrage.EinsatzId) is not { } einsatz)
        {
            return Fehler.NichtGefunden("einsatz.nicht_gefunden", "Diesen Einsatz gibt es nicht.");
        }

        var elemente = new List<KonzeptelementDto>();
        foreach (var m in (await lage.MarkierungenAsync(einsatz.Id, ct)).Take(Konzept.ElementeMax))
        {
            var art = m.Form switch
            {
                Lageform.Bereich => "bereich",
                Lageform.Linie => "linie",
                _ => "markierung",
            };
            elemente.Add(new KonzeptelementDto(Guid.Empty, art, true, Kuerzen(m.Name, Konzept.ElementnameMax), m.Farbe, m.Form == Lageform.Punkt ? m.Symbol : null, m.Punkte, null, null, false, [], [], null, null, null));
        }

        foreach (var x in (await ablauf.ExterneListeAsync(einsatz.Id, ct)).Take(Konzept.ElementeMax - elemente.Count))
        {
            var d = x.Daten;
            elemente.Add(new KonzeptelementDto(
                Guid.Empty,
                "extern",
                true,
                Kuerzen(d.Name, Konzept.ElementnameMax),
                d.Farbe,
                null,
                d.Breite is { } b && d.Laenge is { } l ? [[b, l]] : [],
                Kuerzen(d.Beschreibung, Konzept.TextMax),
                d.SpezialrolleId,
                false,
                [],
                [],
                null,
                d.Kuerzel,
                d.VorlageId));
        }

        var punkte = elemente.SelectMany(e => e.Punkte).Concat((await orte.PlsAsync(einsatz.Id, ct)).Select(o => new[] { o.Breite, o.Laenge })).ToList();
        IReadOnlyList<double[]> bereich = punkte.Count == 0
            ? []
            :
            [
                [punkte.Min(p => p[0]) - Rand, punkte.Min(p => p[1]) - Rand],
                [punkte.Max(p => p[0]) + Rand, punkte.Min(p => p[1]) - Rand],
                [punkte.Max(p => p[0]) + Rand, punkte.Max(p => p[1]) + Rand],
                [punkte.Min(p => p[0]) - Rand, punkte.Max(p => p[1]) + Rand],
            ];
        var name = Kuerzen($"{einsatz.Typname}: {einsatz.Meldung}", Konzept.NameMax) ?? einsatz.Typname;
        return new KonzeptAnfrage(name, null, "bereich", bereich, [], null, null, 0, null, null, [], elemente);
    }

    internal static KonzepttypDto Typ(EinsatztypDto t, Typverhalten? v) =>
        new(
            t.Id,
            t.Name,
            t.Farbe,
            Konzeptabbildung.Name(v?.Verhalten ?? Typverhalten.Standard(t.Planungen)),
            v?.Anschluss ?? true,
            !t.FunktionenAus.Contains("cc"));

    private static string? Kuerzen(string? s, int max) =>
        string.IsNullOrWhiteSpace(s) ? null : s.Trim() is var t && t.Length > max ? t[..max] : s.Trim();

    private static KonzeptDto Dto(Konzept k, IEnumerable<Konzeptladung> ladungen)
    {
        var liste = ladungen.ToList();
        return new KonzeptDto(k.Id, Konzeptabbildung.Daten(k), k.Aktiv, liste.Count, liste.Count == 0 ? null : liste.Max(l => l.Zeit));
    }

    private async Task<KonzeptDto> DtoAsync(Konzept k, CancellationToken ct) =>
        Dto(k, (await speicher.AlleLadungenAsync(ct)).Where(l => l.KonzeptId == k.Id && l.Zustand is Ladezustand.Geladen or Ladezustand.Entfernt));

    /// <summary>Verweise prüfen: Einsatztypen, Spezialrollen, Vorlagen, Gruppen und Personen müssen es geben.</summary>
    private async Task<Result<KonzeptDaten>> PruefenAsync(KonzeptAnfrage anfrage, CancellationToken ct)
    {
        var d = Konzeptabbildung.Lesen(anfrage);
        if (!d.IstErfolg)
        {
            return d;
        }

        var k = await konfiguration.KonfigurationAsync(ct);
        var typen = k.Einsatztypen.Select(t => t.Id).ToHashSet();
        var rollen = k.Spezialrollen.Select(r => r.Id).ToHashSet();
        var vorlagen = (await konfiguration.VorlagenAsync(ct)).Select(v => v.Id).ToHashSet();
        var gruppenIds = (await gruppen.GruppenAsync(ct)).Select(g => g.Id).ToHashSet();
        var personen = (await mitglieder.ImMandantAsync(ct)).Where(m => m.Status != MitgliedStatus.Deaktiviert).Select(m => m.KontoId).ToHashSet();
        var w = d.Wert;
        if (w.Einsatztypen.Any(t => !typen.Contains(t)))
        {
            return Fehler.Validierung("konzepte.typ", "Einen gewählten Einsatztyp gibt es nicht.");
        }

        return w.Elemente.Any(e => (e.SpezialrolleId is { } r && !rollen.Contains(r))
                || (e.VorlageId is { } v && !vorlagen.Contains(v))
                || e.Gruppen.Any(g => !gruppenIds.Contains(g))
                || e.Personen.Any(p => !personen.Contains(p)))
            ? Fehler.Validierung("konzepte.verweis", "Eine gewählte Spezialrolle, Vorlage, Einsatzgruppe oder Person gibt es nicht.")
            : d;
    }
}
