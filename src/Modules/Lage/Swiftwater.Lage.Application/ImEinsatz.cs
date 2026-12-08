using Swiftwater.Einsaetze.Contracts;
using Swiftwater.Geodaten.Contracts;
using Swiftwater.Lage.Contracts;
using Swiftwater.Lage.Domain;
using Swiftwater.SharedKernel;

namespace Swiftwater.Lage.Application;

public sealed record LagebildAbfrage(Guid Akteur, Guid EinsatzId);

public sealed record PlsSetzenBefehl(Guid Akteur, Guid EinsatzId, PlsAnfrage Daten);

public sealed record PlsEntfernenBefehl(Guid Akteur, Guid EinsatzId);

public sealed record RettlingPlsSetzenBefehl(Guid Akteur, Guid EinsatzId, Guid RettlingId, PlsAnfrage Daten);

public sealed record RettlingPlsEntfernenBefehl(Guid Akteur, Guid EinsatzId, Guid RettlingId);

public sealed record FliessgeschwindigkeitBefehl(Guid Akteur, Guid EinsatzId, FliessgeschwindigkeitAnfrage Daten);

public sealed record FlusssperrenBefehl(Guid Akteur, Guid EinsatzId, FlusssperrenAnfrage Daten);

public sealed record MarkierungSetzenBefehl(Guid Akteur, Guid EinsatzId, MarkierungAnfrage Daten);

public sealed record MarkierungEntfernenBefehl(Guid Akteur, Guid EinsatzId, Guid MarkierungId);

public sealed record AbsucheAbfrage(Guid Akteur, Guid EinsatzId, DateTimeOffset? Seit);

public sealed record AbschnitteBefehl(Guid Akteur, Guid EinsatzId, AbschnitteAnfrage Daten);

/// <summary>
/// Lage im Einsatz: PLS (SG-01 bis SG-03), Fliessgeschwindigkeit (SG-04), Flusssperren (SG-18), Markierungen
/// (MB-01, MB-12, MB-13) und abgesuchte Strecken (SG-20, SG-22). Rechte nach den Regeln des Einsatz-Kerns.
/// </summary>
public sealed class LageImEinsatz(ILageSpeicher speicher, IEinsatzZugriff einsaetze, IEigeneKarte eigeneKarte, IGeodaten geodaten, TimeProvider zeit) :
    IHandler<LagebildAbfrage, LagebildDto>,
    IHandler<PlsSetzenBefehl, Erledigt>,
    IHandler<PlsEntfernenBefehl, Erledigt>,
    IHandler<RettlingPlsSetzenBefehl, Erledigt>,
    IHandler<RettlingPlsEntfernenBefehl, Erledigt>,
    IHandler<FliessgeschwindigkeitBefehl, Erledigt>,
    IHandler<FlusssperrenBefehl, Erledigt>,
    IHandler<MarkierungSetzenBefehl, MarkierungDto>,
    IHandler<MarkierungEntfernenBefehl, Erledigt>,
    IHandler<AbsucheAbfrage, AbsucheDto>,
    IHandler<AbschnitteBefehl, Erledigt>,
    IStandortEmpfaenger
{
    public const string Suchgebiet = "area";
    public const string Markierungen = "poi";
    public const string Rettlinge = "res";
    public const string Abgesucht = "swept";

    private static readonly Fehler Gleichzeitig = Fehler.Konflikt("lage.gleichzeitig", "Gleichzeitig geändert, bitte nochmals versuchen.");

    public async Task<Result<LagebildDto>> Handle(LagebildAbfrage anfrage, CancellationToken ct)
    {
        var geladen = await einsaetze.LadenAsync(anfrage.Akteur, anfrage.EinsatzId, ct);
        if (!geladen.IstErfolg)
        {
            return geladen.Fehler!;
        }

        var z = geladen.Wert;
        var lage = await speicher.LageAsync(z.Id, ct);
        var einstellungen = await speicher.EinstellungenAsync(ct);
        var pls = lage is { PlsBreite: { } b, PlsLaenge: { } l } ? new PlsDto(b, l, lage.PlsZeit ?? z.Alarmzeit, lage.PlsZeit is null) : null;
        var rettlinge = z.Rettlinge.Select(r => r.Id).ToHashSet();
        IReadOnlyList<RettlingPlsDto> rettlingPls = !z.FunktionAn(Rettlinge) || lage is null ? [] :
            [.. lage.Rettlinge.Where(r => rettlinge.Contains(r.RettlingId)).Select(r => new RettlingPlsDto(r.RettlingId, r.Breite, r.Laenge, r.Zeit))];
        var sperren = z.FunktionAn(Suchgebiet) ? new FlusssperrenDto(lage?.SperrenAn ?? true, lage?.SperrenAus ?? []) : null;
        IReadOnlyList<MarkierungDto> markierungen = z.FunktionAn(Markierungen) ? [.. (await speicher.MarkierungenAsync(z.Id, ct)).Select(m => m.AlsDto())] : [];
        AbsuchestandDto? absuche = null;
        if (z.FunktionAn(Abgesucht) && z.FunktionAn(Suchgebiet))
        {
            var (anzahl, letzte) = await speicher.AbsuchestandAsync(z.Id, ct);
            absuche = new AbsuchestandDto($"{anzahl}:{letzte?.ToUnixTimeMilliseconds() ?? 0}", einstellungen.AbsucheSichtweite, einstellungen.AbsucheVerblassen);
        }

        return new LagebildDto(z.Id, pls, rettlingPls, lage?.Fliessgeschwindigkeit, lage?.FliessQuelle, sperren, markierungen, absuche,
            Einstellungen.FuerApp(einstellungen, z.EinsatztypId, eigeneKarte.Url, geodaten.Arten.Select(a => a.Schluessel)));
    }

    public Task<Result<Erledigt>> Handle(PlsSetzenBefehl anfrage, CancellationToken ct) =>
        AendernAsync(anfrage.Akteur, anfrage.EinsatzId, Leitung, null, async (z, lage) =>
        {
            var neu = lage.PlsBreite is null;
            var d = anfrage.Daten;
            var r = lage.PlsSetzen(d.Breite, d.Laenge, d.Zeit, z.Alarmzeit, zeit.GetUtcNow());
            if (!r.IstErfolg)
            {
                return r;
            }

            await einsaetze.LoggenAsync(z.Id, anfrage.Akteur, neu ? "pls" : "pls_geaendert", new Dictionary<string, string>
            {
                ["breite"] = Abbildung.Zahl(lage.PlsBreite!.Value),
                ["laenge"] = Abbildung.Zahl(lage.PlsLaenge!.Value),
                ["zeit"] = Abbildung.Zeit(lage.PlsZeit ?? z.Alarmzeit),
            }, ct);
            return r;
        }, ct);

    public Task<Result<Erledigt>> Handle(PlsEntfernenBefehl anfrage, CancellationToken ct) =>
        AendernAsync(anfrage.Akteur, anfrage.EinsatzId, Leitung, null, async (z, lage) =>
        {
            if (lage.PlsBreite is not null)
            {
                lage.PlsEntfernen();
                await einsaetze.LoggenAsync(z.Id, anfrage.Akteur, "pls_entfernt", null, ct);
            }

            return Result.Erfolg();
        }, ct);

    public Task<Result<Erledigt>> Handle(RettlingPlsSetzenBefehl anfrage, CancellationToken ct) =>
        AendernAsync(anfrage.Akteur, anfrage.EinsatzId, Teilnahme, Rettlinge, async (z, lage) =>
        {
            if (z.Rettlinge.FirstOrDefault(r => r.Id == anfrage.RettlingId) is not { } rettling)
            {
                return Abbildung.NichtGefunden;
            }

            var d = anfrage.Daten;
            var r = lage.RettlingPlsSetzen(rettling.Id, d.Breite, d.Laenge, d.Zeit, z.Alarmzeit, zeit.GetUtcNow());
            if (r.IstErfolg)
            {
                await einsaetze.LoggenAsync(z.Id, anfrage.Akteur, "rettling_pls", new Dictionary<string, string>
                {
                    ["nummer"] = rettling.Nummer.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    ["breite"] = Abbildung.Zahl(Geometrie.Runden(d.Breite)),
                    ["laenge"] = Abbildung.Zahl(Geometrie.Runden(d.Laenge)),
                }, ct);
            }

            return r;
        }, ct);

    public Task<Result<Erledigt>> Handle(RettlingPlsEntfernenBefehl anfrage, CancellationToken ct) =>
        AendernAsync(anfrage.Akteur, anfrage.EinsatzId, Teilnahme, Rettlinge, async (z, lage) =>
        {
            if (lage.RettlingPlsEntfernen(anfrage.RettlingId) && z.Rettlinge.FirstOrDefault(r => r.Id == anfrage.RettlingId) is { } rettling)
            {
                await einsaetze.LoggenAsync(z.Id, anfrage.Akteur, "rettling_pls_entfernt", new Dictionary<string, string>
                {
                    ["nummer"] = rettling.Nummer.ToString(System.Globalization.CultureInfo.InvariantCulture),
                }, ct);
            }

            return Result.Erfolg();
        }, ct);

    public Task<Result<Erledigt>> Handle(FliessgeschwindigkeitBefehl anfrage, CancellationToken ct) =>
        AendernAsync(anfrage.Akteur, anfrage.EinsatzId, Teilnahme, null, async (z, lage) =>
        {
            var r = lage.FliessgeschwindigkeitSetzen(anfrage.Daten.MeterProSekunde, anfrage.Daten.Quelle);
            if (r.IstErfolg)
            {
                var daten = new Dictionary<string, string> { ["ms"] = Abbildung.Zahl(lage.Fliessgeschwindigkeit!.Value, "0.##") };
                if (lage.FliessQuelle is { } q)
                {
                    daten["quelle"] = q;
                }

                await einsaetze.LoggenAsync(z.Id, anfrage.Akteur, lage.FliessQuelle is null ? "fliess" : "fliess_quelle", daten, ct);
            }

            return r;
        }, ct);

    public Task<Result<Erledigt>> Handle(FlusssperrenBefehl anfrage, CancellationToken ct) =>
        AendernAsync(anfrage.Akteur, anfrage.EinsatzId, Leitung, Suchgebiet, async (z, lage) =>
        {
            var d = anfrage.Daten;
            if (d.An is { } an && lage.SperrenSchalten(an))
            {
                await einsaetze.LoggenAsync(z.Id, anfrage.Akteur, an ? "sperren_an" : "sperren_aus", null, ct);
            }

            if (d.StandortId is { } id)
            {
                if (await speicher.StandortAsync(id, ct) is not { } standort)
                {
                    return Abbildung.NichtGefunden;
                }

                var aus = d.Aus ?? true;
                if (lage.SperreAusnehmen(id, aus))
                {
                    await einsaetze.LoggenAsync(z.Id, anfrage.Akteur, aus ? "sperre_aus" : "sperre_an", new Dictionary<string, string> { ["name"] = standort.Name }, ct);
                }
            }

            return Result.Erfolg();
        }, ct);

    public async Task<Result<MarkierungDto>> Handle(MarkierungSetzenBefehl anfrage, CancellationToken ct)
    {
        var geladen = await PruefenAsync(anfrage.Akteur, anfrage.EinsatzId, Leitung, Markierungen, ct);
        if (!geladen.IstErfolg)
        {
            return geladen.Fehler!;
        }

        var z = geladen.Wert;
        var d = anfrage.Daten;
        var einstellungen = await speicher.EinstellungenAsync(ct);
        Einsatzsymbol? symbol = null;
        if (d.Form == Lageform.Punkt)
        {
            var aktiv = einstellungen.AktiveSymbole;
            if (d.Symbol is { Length: > 0 } s)
            {
                symbol = aktiv.FirstOrDefault(a => a.Schluessel == s);
                if (symbol is null)
                {
                    return Fehler.Validierung("lage.symbol_nicht_waehlbar", "Dieses Symbol steht nicht zur Wahl.");
                }
            }
            else if (!einstellungen.OhneSymbol && aktiv.Count > 0)
            {
                return Fehler.Validierung("lage.symbol_fehlt", "Bitte ein Symbol wählen.");
            }
        }

        var gesetzt = Markierung.Setzen(z.Id, d.Form.AlsForm(), d.Name, d.Farbe, symbol, d.Punkte.AlsKoordinaten(), anfrage.Akteur, zeit.GetUtcNow());
        if (!gesetzt.IstErfolg)
        {
            return gesetzt.Fehler!;
        }

        var m = gesetzt.Wert;
        speicher.Hinzufuegen(m);
        await speicher.SpeichernAsync(ct);
        var daten = new Dictionary<string, string> { ["name"] = m.Name, ["punkte"] = m.Punkte.Count.ToString(System.Globalization.CultureInfo.InvariantCulture) };
        switch (m.Form)
        {
            case Form.Linie:
                daten["km"] = Abbildung.Zahl(Geometrie.Laenge(m.Punkte) / 1000, "0.##");
                break;
            case Form.Bereich:
                daten["ha"] = Abbildung.Zahl(Geometrie.FlaecheHektaren(m.Punkte), "0.#");
                break;
            default:
                daten["breite"] = Abbildung.Zahl(m.Punkte[0].Breite);
                daten["laenge"] = Abbildung.Zahl(m.Punkte[0].Laenge);
                break;
        }

        await einsaetze.LoggenAsync(z.Id, anfrage.Akteur, m.Form switch { Form.Linie => "linie", Form.Bereich => "bereich", _ => "markierung" }, daten, ct);
        await einsaetze.GeaendertAsync(z.Id, ct);
        return m.AlsDto();
    }

    public async Task<Result<Erledigt>> Handle(MarkierungEntfernenBefehl anfrage, CancellationToken ct)
    {
        var geladen = await PruefenAsync(anfrage.Akteur, anfrage.EinsatzId, Leitung, Markierungen, ct);
        if (!geladen.IstErfolg)
        {
            return geladen.Fehler!;
        }

        if (await speicher.MarkierungAsync(anfrage.EinsatzId, anfrage.MarkierungId, ct) is not { Entfernt: null } m)
        {
            return Abbildung.NichtGefunden;
        }

        m.Entfernen(zeit.GetUtcNow());
        await speicher.SpeichernAsync(ct);
        var art = m.Form switch { Form.Linie => "linie_entfernt", Form.Bereich => "bereich_entfernt", _ => "markierung_entfernt" };
        await einsaetze.LoggenAsync(anfrage.EinsatzId, anfrage.Akteur, art, new Dictionary<string, string> { ["name"] = m.Name }, ct);
        await einsaetze.GeaendertAsync(anfrage.EinsatzId, ct);
        return Erledigt.Wert;
    }

    public async Task<Result<AbsucheDto>> Handle(AbsucheAbfrage anfrage, CancellationToken ct)
    {
        var geladen = await einsaetze.LadenAsync(anfrage.Akteur, anfrage.EinsatzId, ct);
        if (!geladen.IstErfolg)
        {
            return geladen.Fehler!;
        }

        var z = geladen.Wert;
        if (!z.FunktionAn(Abgesucht) || !z.FunktionAn(Suchgebiet))
        {
            return Abbildung.FunktionAus;
        }

        var jetzt = zeit.GetUtcNow();
        var zeilen = await speicher.AbsucheAsync(z.Id, anfrage.Seit ?? DateTimeOffset.MinValue, ct);
        return new AbsucheDto(
            [.. zeilen.Where(a => a.Art == Absucheart.Standort).Select(a => new AbsuchepunktDto(a.Breite ?? 0, a.Laenge ?? 0, a.Zeit, a.KontoId))],
            [.. zeilen.Where(a => a.Art == Absucheart.Abschnitt).Select(a => new AbschnittDto(a.Schluessel, a.Zeit, a.Abgesucht, a.KontoId))],
            jetzt);
    }

    public async Task<Result<Erledigt>> Handle(AbschnitteBefehl anfrage, CancellationToken ct)
    {
        var geladen = await PruefenAsync(anfrage.Akteur, anfrage.EinsatzId, Leitung, Abgesucht, ct);
        if (!geladen.IstErfolg)
        {
            return geladen.Fehler!;
        }

        var z = geladen.Wert;
        if (!z.FunktionAn(Suchgebiet))
        {
            return Abbildung.FunktionAus;
        }

        var d = anfrage.Daten;
        var schluessel = (d.Abschnitte ?? []).Where(Absuche.AbschnittGueltig).Distinct().ToList();
        if (schluessel.Count == 0)
        {
            return Fehler.Validierung("lage.keine_abschnitte", "Keine Abschnitte gewählt.");
        }

        if (schluessel.Count > Absuche.MaxAbschnitte)
        {
            return Fehler.Validierung("lage.zu_viele_abschnitte", "Zu viele Abschnitte auf einmal.");
        }

        var jetzt = zeit.GetUtcNow();
        var vorhanden = (await speicher.AbsucheAsync(z.Id, Absucheart.Abschnitt, schluessel, ct)).ToDictionary(a => a.Schluessel);
        foreach (var s in schluessel)
        {
            if (vorhanden.TryGetValue(s, out var a))
            {
                a.Aktualisieren(d.Abgesucht, anfrage.Akteur, jetzt);
            }
            else
            {
                speicher.Hinzufuegen(Absuche.Abschnitt(z.Id, s, d.Abgesucht, anfrage.Akteur, jetzt));
            }
        }

        if (!await speicher.SpeichernAsync(ct))
        {
            return Gleichzeitig;
        }

        var laenge = Math.Clamp(d.LaengeMeter ?? 0, 0, 1_000_000);
        var daten = laenge > 0 ? new Dictionary<string, string> { ["m"] = Abbildung.Zahl(Math.Round(laenge / 10) * 10, "0") } : null;
        await einsaetze.LoggenAsync(z.Id, anfrage.Akteur, d.Abgesucht ? "abgesucht" : "abgesucht_zurueck", daten, ct);
        await einsaetze.GeaendertAsync(z.Id, ct);
        return Erledigt.Wert;
    }

    /// <summary>Standortmeldung als besuchte Rasterzelle nachführen (SG-20), auch ohne laufende Aufzeichnung.</summary>
    public async Task StandortAsync(StandortMeldung meldung, CancellationToken ct)
    {
        if (!meldung.Funktionen.Contains(Abgesucht) || !meldung.Funktionen.Contains(Suchgebiet)
            || !Absuche.Zaehlt(meldung.Breite, meldung.Laenge, meldung.Genauigkeit, meldung.Manuell))
        {
            return;
        }

        var (schluessel, _, _) = Absuche.Zelle(meldung.Breite, meldung.Laenge);
        if ((await speicher.AbsucheAsync(meldung.EinsatzId, Absucheart.Standort, [schluessel], ct)) is [var zelle, ..])
        {
            zelle.Aktualisieren(true, meldung.KontoId, meldung.Zeit);
        }
        else
        {
            speicher.Hinzufuegen(Absuche.Standort(meldung.EinsatzId, meldung.Breite, meldung.Laenge, meldung.KontoId, meldung.Zeit));
        }

        // Gleichzeitige erste Meldung in derselben Zelle: die andere hat sie schon angelegt.
        await speicher.SpeichernAsync(ct);
    }

    private static bool Leitung(EinsatzZugriffDto z) => z.Leitung;

    private static bool Teilnahme(EinsatzZugriffDto z) => z.Teilnehmend || z.Leitung;

    private async Task<Result<EinsatzZugriffDto>> PruefenAsync(Guid akteur, Guid einsatzId, Func<EinsatzZugriffDto, bool> recht, string? funktion, CancellationToken ct)
    {
        var geladen = await einsaetze.LadenAsync(akteur, einsatzId, ct);
        if (!geladen.IstErfolg)
        {
            return geladen;
        }

        if (funktion is not null && !geladen.Wert.FunktionAn(funktion))
        {
            return Abbildung.FunktionAus;
        }

        if (!recht(geladen.Wert))
        {
            return recht == Leitung ? Abbildung.KeineLeitung : Abbildung.KeineTeilnahme;
        }

        return geladen;
    }

    /// <summary>Lädt bzw. legt die Lage des Einsatzes an, wendet die Änderung an, speichert und meldet sie den offenen Apps.</summary>
    private async Task<Result<Erledigt>> AendernAsync(
        Guid akteur, Guid einsatzId, Func<EinsatzZugriffDto, bool> recht, string? funktion, Func<EinsatzZugriffDto, Einsatzlage, Task<Result>> aenderung, CancellationToken ct)
    {
        var geladen = await PruefenAsync(akteur, einsatzId, recht, funktion, ct);
        if (!geladen.IstErfolg)
        {
            return geladen.Fehler!;
        }

        var z = geladen.Wert;
        var lage = await speicher.LageAsync(z.Id, ct);
        if (lage is null)
        {
            lage = Einsatzlage.Neu(z.Id);
            speicher.Hinzufuegen(lage);
        }

        var ergebnis = await aenderung(z, lage);
        if (!ergebnis.IstErfolg)
        {
            return ergebnis.Fehler!;
        }

        if (!await speicher.SpeichernAsync(ct))
        {
            return Gleichzeitig;
        }

        await einsaetze.GeaendertAsync(z.Id, ct);
        return Erledigt.Wert;
    }
}
