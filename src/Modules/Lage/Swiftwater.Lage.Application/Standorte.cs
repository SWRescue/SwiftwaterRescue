using Swiftwater.Geodaten.Contracts;
using Swiftwater.Lage.Contracts;
using Swiftwater.Lage.Domain;
using Swiftwater.SharedKernel;

namespace Swiftwater.Lage.Application;

/// <summary>Feste Standorte; <paramref name="Verwaltung"/> = alle mit Quelle, sonst nur aktive für die Karte.</summary>
public sealed record FesteStandorteAbfrage(bool Verwaltung);

public sealed record StandortAnlegenBefehl(FesterStandortAnfrage Daten);

public sealed record StandortAendernBefehl(Guid Id, FesterStandortAnfrage Daten);

public sealed record StandortLoeschenBefehl(Guid Id);

public sealed record StandortVerschiebenBefehl(Guid Id, int Richtung);

public sealed record StandortUebernehmenBefehl(UebernehmenAnfrage Daten);

public sealed record StandortQuelleBefehl(Guid Id, string Aktion);

public sealed record StandorteAbgleichenBefehl;

public sealed record KategorieAnlegenBefehl(StandortkategorieAnfrage Daten);

public sealed record KategorieAendernBefehl(Guid Id, StandortkategorieAnfrage Daten);

public sealed record KategorieLoeschenBefehl(Guid Id);

public sealed record KategorieVerschiebenBefehl(Guid Id, int Richtung);

public sealed record EigenschaftAnlegenBefehl(StandorteigenschaftAnfrage Daten);

public sealed record EigenschaftAendernBefehl(Guid Id, StandorteigenschaftAnfrage Daten);

public sealed record EigenschaftLoeschenBefehl(Guid Id);

public sealed record EigenschaftVerschiebenBefehl(Guid Id, int Richtung);

/// <summary>
/// Feste Standorte mit Kategorien und Eigenschaften (MB-05 bis MB-11), Übernahme aus den Geodaten (MB-16) und Abgleich
/// mit der Quelle (MB-17). Die Rechte prüfen die Endpunkte.
/// </summary>
public sealed class Standorte(ILageSpeicher speicher, IGeodaten geodaten, TimeProvider zeit) :
    IHandler<FesteStandorteAbfrage, FesteStandorteDto>,
    IHandler<StandortAnlegenBefehl, FesterStandortDto>,
    IHandler<StandortAendernBefehl, FesterStandortDto>,
    IHandler<StandortLoeschenBefehl, Erledigt>,
    IHandler<StandortVerschiebenBefehl, Erledigt>,
    IHandler<StandortUebernehmenBefehl, FesterStandortDto>,
    IHandler<StandortQuelleBefehl, FesterStandortDto>,
    IHandler<StandorteAbgleichenBefehl, AbgleichDto>,
    IHandler<KategorieAnlegenBefehl, StandortkategorieDto>,
    IHandler<KategorieAendernBefehl, StandortkategorieDto>,
    IHandler<KategorieLoeschenBefehl, Erledigt>,
    IHandler<KategorieVerschiebenBefehl, Erledigt>,
    IHandler<EigenschaftAnlegenBefehl, StandorteigenschaftDto>,
    IHandler<EigenschaftAendernBefehl, StandorteigenschaftDto>,
    IHandler<EigenschaftLoeschenBefehl, Erledigt>,
    IHandler<EigenschaftVerschiebenBefehl, Erledigt>
{
    /// <summary>Standorte je Abgleich (die Quelle wird je Kachel abgefragt).</summary>
    public const int AbgleichJeLauf = 20;

    private static readonly Fehler InGebrauch = Fehler.Konflikt("lage.in_gebrauch", "Wird noch von festen Standorten verwendet.");

    public async Task<Result<FesteStandorteDto>> Handle(FesteStandorteAbfrage anfrage, CancellationToken ct)
    {
        var kategorien = await speicher.KategorienAsync(ct);
        var eigenschaften = await speicher.EigenschaftenAsync(ct);
        var standorte = await speicher.StandorteAsync(ct);
        var v = anfrage.Verwaltung;
        if (v && await SchwallVorgabeAsync(eigenschaften, ct))
        {
            eigenschaften = await speicher.EigenschaftenAsync(ct);
        }
        return new FesteStandorteDto(
            [.. kategorien.OrderBy(k => k.Sortierung).Select(k => k.AlsDto())],
            [.. eigenschaften.Where(e => v || e.Aktiv).OrderBy(e => e.Sortierung).Select(e => e.AlsDto())],
            [.. Sortiert(standorte.Where(s => v || s.Aktiv)).Select(s => s.AlsDto(v))]);
    }

    /// <summary>Vorgabe-Eigenschaft «Schwallbetrieb (Kraftwerk)» einmalig anlegen (PA-20), ausser es gibt schon eine mit dieser Wirkung.</summary>
    private async Task<bool> SchwallVorgabeAsync(IReadOnlyList<Standorteigenschaft> eigenschaften, CancellationToken ct)
    {
        var e = await speicher.EinstellungenAsync(ct);
        if (e.SchwallVorgabe)
        {
            return false;
        }

        e.SchwallVorgabeAngelegt();
        var neu = !eigenschaften.Any(x => x.Wirkung == Wirkung.Schwall);
        if (neu)
        {
            var eigenschaft = Standorteigenschaft.Anlegen("Schwallbetrieb (Kraftwerk)", "🌊", "#0284c7", Wirkung.Schwall, true, eigenschaften.Count == 0 ? 0 : eigenschaften.Max(k => k.Sortierung) + 1).Wert;
            speicher.Hinzufuegen(eigenschaft);
        }

        await speicher.SpeichernAsync(ct);
        return neu;
    }

    public async Task<Result<FesterStandortDto>> Handle(StandortAnlegenBefehl anfrage, CancellationToken ct)
    {
        var angaben = await BereinigenAsync(anfrage.Daten.AlsAngaben(), ct);
        var r = FesterStandort.Anlegen(angaben, null, zeit.GetUtcNow());
        if (!r.IstErfolg)
        {
            return r.Fehler!;
        }

        speicher.Hinzufuegen(r.Wert);
        await speicher.SpeichernAsync(ct);
        return r.Wert.AlsDto(true);
    }

    public async Task<Result<FesterStandortDto>> Handle(StandortAendernBefehl anfrage, CancellationToken ct)
    {
        if (await speicher.StandortAsync(anfrage.Id, ct) is not { } s)
        {
            return Abbildung.NichtGefunden;
        }

        var r = s.Aendern(await BereinigenAsync(anfrage.Daten.AlsAngaben(), ct));
        if (!r.IstErfolg)
        {
            return r.Fehler!;
        }

        await speicher.SpeichernAsync(ct);
        return s.AlsDto(true);
    }

    public async Task<Result<Erledigt>> Handle(StandortLoeschenBefehl anfrage, CancellationToken ct)
    {
        if (await speicher.StandortAsync(anfrage.Id, ct) is not { } s)
        {
            return Abbildung.NichtGefunden;
        }

        speicher.Entfernen(s);
        await speicher.SpeichernAsync(ct);
        return Erledigt.Wert;
    }

    public async Task<Result<Erledigt>> Handle(StandortVerschiebenBefehl anfrage, CancellationToken ct)
    {
        var alle = await speicher.StandorteAsync(ct);
        if (alle.FirstOrDefault(s => s.Id == anfrage.Id) is not { } s)
        {
            return Abbildung.NichtGefunden;
        }

        var liste = Sortiert(alle.Where(a => a.KategorieId == s.KategorieId)).ToList();
        Verschieben(liste, s, anfrage.Richtung, (x, i) => x.Sortierung = i);
        await speicher.SpeichernAsync(ct);
        return Erledigt.Wert;
    }

    public async Task<Result<FesterStandortDto>> Handle(StandortUebernehmenBefehl anfrage, CancellationToken ct)
    {
        var objekte = (anfrage.Daten.Objekte ?? []).Select(o => o.AlsDomain()).ToList();
        if (objekte.Count is 0 or > Quellstand.MaxZusammengefasst)
        {
            return Fehler.Validierung("lage.quelle_anzahl", $"1 bis {Quellstand.MaxZusammengefasst} Objekte wählen.");
        }

        var einstellungen = await speicher.EinstellungenAsync(ct);
        var erstes = objekte[0];
        var vorgabe = einstellungen.Objektarten.FirstOrDefault(v => v.Art == erstes.Art);
        var art = geodaten.Arten.FirstOrDefault(a => a.Schluessel == erstes.Art);
        var (form, punkte) = FormAus(objekte, vorgabe?.NurPunkt == true);
        var d = anfrage.Daten.Standort;
        var angaben = new StandortAngaben(
            string.IsNullOrWhiteSpace(d?.Name) ? (erstes.Name.Length > 0 ? erstes.Name : art?.Bezeichnung) : d.Name,
            d?.Beschreibung,
            d?.Kuerzel ?? vorgabe?.Kuerzel ?? art?.Kuerzel,
            d?.Farbe ?? vorgabe?.Farbe,
            d is { Punkte.Count: > 0 } ? d.Form.AlsForm() : form,
            d is { Punkte.Count: > 0 } ? d.Punkte.AlsKoordinaten() : punkte,
            d?.Aktiv ?? true,
            d?.KategorieId ?? vorgabe?.KategorieId,
            d?.Eigenschaften ?? vorgabe?.Eigenschaften,
            d?.Navigation?.Select(n => new Navigationspunkt(n.Breite, n.Laenge, n.Notiz)).ToList());
        var r = FesterStandort.Anlegen(await BereinigenAsync(angaben, ct), objekte, zeit.GetUtcNow());
        if (!r.IstErfolg)
        {
            return r.Fehler!;
        }

        speicher.Hinzufuegen(r.Wert);
        await speicher.SpeichernAsync(ct);
        return r.Wert.AlsDto(true);
    }

    public async Task<Result<FesterStandortDto>> Handle(StandortQuelleBefehl anfrage, CancellationToken ct)
    {
        if (await speicher.StandortAsync(anfrage.Id, ct) is not { } s)
        {
            return Abbildung.NichtGefunden;
        }

        switch (anfrage.Aktion)
        {
            case "bestaetigen":
                s.AbweichungBestaetigen();
                break;
            case "loesen":
                s.QuelleLoesen();
                break;
            case "uebernehmen":
                if (s.QuelleNeu.Count == 0)
                {
                    return Fehler.Konflikt("lage.kein_neuer_stand", "Es liegt kein neuer Stand der Quelle vor.");
                }

                var einstellungen = await speicher.EinstellungenAsync(ct);
                var nurPunkt = s.Form == Form.Punkt || einstellungen.Objektarten.FirstOrDefault(v => v.Art == s.QuelleNeu[0].Art)?.NurPunkt == true;
                var (form, punkte) = FormAus(s.QuelleNeu, nurPunkt);
                var name = s.Quelle.Count == 1 && s.QuelleNeu[0].Name.Length > 0 && s.Name == s.Quelle[0].Name ? s.QuelleNeu[0].Name : s.Name;
                var r = s.Aendern(new StandortAngaben(name, s.Beschreibung, s.Kuerzel, s.Farbe, form, punkte, s.Aktiv, s.KategorieId, s.Eigenschaften, null));
                if (!r.IstErfolg)
                {
                    return r.Fehler!;
                }

                s.AbweichungBestaetigen();
                break;
            default:
                return Fehler.Validierung("lage.aktion_unbekannt", "Unbekannte Aktion.");
        }

        await speicher.SpeichernAsync(ct);
        return s.AlsDto(true);
    }

    /// <summary>Gleicht die am längsten nicht geprüften, mit den Geodaten verknüpften Standorte ab (höchstens 20, älter als ein Tag).</summary>
    public async Task<Result<AbgleichDto>> Handle(StandorteAbgleichenBefehl anfrage, CancellationToken ct)
    {
        var jetzt = zeit.GetUtcNow();
        var standorte = await speicher.ZumAbgleichAsync(AbgleichJeLauf, jetzt.AddDays(-1), ct);
        var kacheln = new Dictionary<(int, int), ObjektkachelDto?>();
        int geaendert = 0, entfernt = 0, fehlgeschlagen = 0;
        foreach (var s in standorte)
        {
            var neu = new List<Quellstand?>();
            var ok = true;
            foreach (var q in s.Quelle)
            {
                var k = geodaten.KachelVon(q.Breite, q.Laenge);
                if (!kacheln.TryGetValue(k, out var kachel))
                {
                    var r = await geodaten.KachelAsync(k.X, k.Y, ct);
                    kachel = r.IstErfolg && !r.Wert.Veraltet ? r.Wert : null;
                    kacheln[k] = kachel;
                }

                if (kachel is null)
                {
                    ok = false;
                    break;
                }

                neu.Add(kachel.Objekte.FirstOrDefault(o => o.Ref == q.Ref) is { } o
                    ? new QuellstandDto(o.Ref, o.Art, o.Name, o.Gewaesser, o.Merkmale, o.Breite, o.Laenge, o.Punkte, o.Linie).AlsDomain()
                    : null);
            }

            if (!ok)
            {
                fehlgeschlagen++;
                continue;
            }

            s.Abgleichen(neu, jetzt);
            switch (s.QuelleStatus)
            {
                case Quellenstatus.Entfernt:
                    entfernt++;
                    break;
                case Quellenstatus.Geaendert:
                    geaendert++;
                    break;
            }
        }

        await speicher.SpeichernAsync(ct);
        return new AbgleichDto(standorte.Count - fehlgeschlagen, geaendert, entfernt, fehlgeschlagen);
    }

    public async Task<Result<StandortkategorieDto>> Handle(KategorieAnlegenBefehl anfrage, CancellationToken ct)
    {
        var alle = await speicher.KategorienAsync(ct);
        var r = Standortkategorie.Anlegen(anfrage.Daten.Name, anfrage.Daten.Eingeblendet, alle.Count == 0 ? 0 : alle.Max(k => k.Sortierung) + 1, anfrage.Daten.Priorisiert);
        if (!r.IstErfolg)
        {
            return r.Fehler!;
        }

        speicher.Hinzufuegen(r.Wert);
        await speicher.SpeichernAsync(ct);
        return r.Wert.AlsDto();
    }

    public async Task<Result<StandortkategorieDto>> Handle(KategorieAendernBefehl anfrage, CancellationToken ct)
    {
        if ((await speicher.KategorienAsync(ct)).FirstOrDefault(k => k.Id == anfrage.Id) is not { } k)
        {
            return Abbildung.NichtGefunden;
        }

        var r = k.Aendern(anfrage.Daten.Name, anfrage.Daten.Eingeblendet, anfrage.Daten.Priorisiert);
        if (!r.IstErfolg)
        {
            return r.Fehler!;
        }

        await speicher.SpeichernAsync(ct);
        return k.AlsDto();
    }

    public async Task<Result<Erledigt>> Handle(KategorieLoeschenBefehl anfrage, CancellationToken ct)
    {
        if ((await speicher.KategorienAsync(ct)).FirstOrDefault(k => k.Id == anfrage.Id) is not { } k)
        {
            return Abbildung.NichtGefunden;
        }

        if ((await speicher.StandorteAsync(ct)).Any(s => s.KategorieId == k.Id))
        {
            return InGebrauch;
        }

        speicher.Entfernen(k);
        await speicher.SpeichernAsync(ct);
        return Erledigt.Wert;
    }

    public async Task<Result<Erledigt>> Handle(KategorieVerschiebenBefehl anfrage, CancellationToken ct)
    {
        var liste = (await speicher.KategorienAsync(ct)).OrderBy(k => k.Sortierung).ToList();
        if (liste.FirstOrDefault(k => k.Id == anfrage.Id) is not { } k)
        {
            return Abbildung.NichtGefunden;
        }

        Verschieben(liste, k, anfrage.Richtung, (x, i) => x.Sortierung = i);
        await speicher.SpeichernAsync(ct);
        return Erledigt.Wert;
    }

    public async Task<Result<StandorteigenschaftDto>> Handle(EigenschaftAnlegenBefehl anfrage, CancellationToken ct)
    {
        var alle = await speicher.EigenschaftenAsync(ct);
        var d = anfrage.Daten;
        var r = Standorteigenschaft.Anlegen(d.Name, d.Symbol, d.Farbe, d.Wirkung.AlsWirkung(), d.Aktiv, alle.Count == 0 ? 0 : alle.Max(k => k.Sortierung) + 1);
        if (!r.IstErfolg)
        {
            return r.Fehler!;
        }

        speicher.Hinzufuegen(r.Wert);
        await speicher.SpeichernAsync(ct);
        return r.Wert.AlsDto();
    }

    public async Task<Result<StandorteigenschaftDto>> Handle(EigenschaftAendernBefehl anfrage, CancellationToken ct)
    {
        if ((await speicher.EigenschaftenAsync(ct)).FirstOrDefault(e => e.Id == anfrage.Id) is not { } e)
        {
            return Abbildung.NichtGefunden;
        }

        var d = anfrage.Daten;
        var r = e.Aendern(d.Name, d.Symbol, d.Farbe, d.Wirkung.AlsWirkung(), d.Aktiv);
        if (!r.IstErfolg)
        {
            return r.Fehler!;
        }

        await speicher.SpeichernAsync(ct);
        return e.AlsDto();
    }

    public async Task<Result<Erledigt>> Handle(EigenschaftLoeschenBefehl anfrage, CancellationToken ct)
    {
        if ((await speicher.EigenschaftenAsync(ct)).FirstOrDefault(e => e.Id == anfrage.Id) is not { } e)
        {
            return Abbildung.NichtGefunden;
        }

        if ((await speicher.StandorteAsync(ct)).Any(s => s.Eigenschaften.Contains(e.Id)))
        {
            return InGebrauch;
        }

        speicher.Entfernen(e);
        await speicher.SpeichernAsync(ct);
        return Erledigt.Wert;
    }

    public async Task<Result<Erledigt>> Handle(EigenschaftVerschiebenBefehl anfrage, CancellationToken ct)
    {
        var liste = (await speicher.EigenschaftenAsync(ct)).OrderBy(e => e.Sortierung).ToList();
        if (liste.FirstOrDefault(e => e.Id == anfrage.Id) is not { } e)
        {
            return Abbildung.NichtGefunden;
        }

        Verschieben(liste, e, anfrage.Richtung, (x, i) => x.Sortierung = i);
        await speicher.SpeichernAsync(ct);
        return Erledigt.Wert;
    }

    /// <summary>Form beim Übernehmen: ein Objekt mit Umriss als Linie bzw. Bereich, sonst ein Punkt in der Mitte der Objekte.</summary>
    internal static (Form Form, IReadOnlyList<Koordinate> Punkte) FormAus(IReadOnlyList<Quellstand> objekte, bool nurPunkt)
    {
        if (!nurPunkt && objekte is [{ Punkte.Count: >= 2 } o])
        {
            var punkte = o.Punkte.Take(Geometrie.MaxPunkte).ToList();
            if (o.Linie)
            {
                return (Form.Linie, punkte);
            }

            if (punkte.Count >= 4 && punkte[0] == punkte[^1])
            {
                punkte.RemoveAt(punkte.Count - 1);
            }

            if (punkte.Count >= 3)
            {
                return (Form.Bereich, punkte);
            }
        }

        return (Form.Punkt, [new Koordinate(objekte.Average(q => q.Breite), objekte.Average(q => q.Laenge))]);
    }

    /// <summary>Reihenfolge der Standorte: gesetzte Sortierung zuerst, sonst nach Name.</summary>
    private static IEnumerable<FesterStandort> Sortiert(IEnumerable<FesterStandort> standorte) =>
        standorte.OrderBy(s => s.Sortierung ?? int.MaxValue).ThenBy(s => s.Name, StringComparer.CurrentCultureIgnoreCase);

    private static void Verschieben<T>(List<T> liste, T eintrag, int richtung, Action<T, int> setzen)
    {
        var i = liste.IndexOf(eintrag);
        var j = i + Math.Sign(richtung);
        if (j >= 0 && j < liste.Count)
        {
            (liste[i], liste[j]) = (liste[j], liste[i]);
        }

        for (var n = 0; n < liste.Count; n++)
        {
            setzen(liste[n], n);
        }
    }

    /// <summary>Unbekannte Kategorie bzw. Eigenschaften entfernen.</summary>
    private async Task<StandortAngaben> BereinigenAsync(StandortAngaben a, CancellationToken ct)
    {
        var kategorien = (await speicher.KategorienAsync(ct)).Select(k => k.Id).ToHashSet();
        var eigenschaften = (await speicher.EigenschaftenAsync(ct)).Select(e => e.Id).ToHashSet();
        return a with
        {
            KategorieId = a.KategorieId is { } k && kategorien.Contains(k) ? k : null,
            Eigenschaften = [.. (a.Eigenschaften ?? []).Where(eigenschaften.Contains)],
        };
    }
}

/// <summary>Konto gelöscht bzw. Person entfernt: Personenbezug in Markierungen und abgesuchten Strecken entfernen.</summary>
public sealed class LagePersonEntfernt(ILageSpeicher speicher) : IPersonEntfernt
{
    public Task EntferntAsync(Guid kontoId, bool kontoGeloescht, CancellationToken ct) => speicher.AnonymisierenAsync(kontoId, ct);
}
