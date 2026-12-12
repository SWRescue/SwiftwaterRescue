using Swiftwater.Einsaetze.Contracts;
using Swiftwater.Einsaetze.Domain;
using Swiftwater.Lage.Contracts;
using Swiftwater.SharedKernel;

namespace Swiftwater.Einsaetze.Application;

/// <summary>Gemeinsame Schritte der Aufzeichnung (AR-01 bis AR-03).</summary>
internal static class Aufzeichnen
{
    /// <summary>Lücke, über die im Replay nicht interpoliert wird (Sekunden).</summary>
    public const int LueckeS = 120;

    /// <summary>Beim Start mit «Aufzeichnen»: ersten Zeitraum öffnen und loggen (AR-01).</summary>
    public static void BeimStart(EinsatzDienst dienst, Einsatz einsatz, Guid? akteur)
    {
        if (einsatz.ZeichnetAuf)
        {
            dienst.Speicher.Hinzufuegen(Aufzeichnungsabschnitt.Beginnen(einsatz.Id, einsatz.Gestartet));
            dienst.Loggen(einsatz.Id, akteur, "aufzeichnung", new Dictionary<string, string> { ["aktion"] = Aufzeichnungsaktion.Start });
        }
    }

    /// <summary>Offenen Zeitraum schliessen (Pause, Stopp, Einsatzende).</summary>
    public static async Task SchliessenAsync(EinsatzDienst dienst, Guid einsatzId, CancellationToken ct)
    {
        foreach (var a in (await dienst.Speicher.AbschnitteAsync(einsatzId, ct)).Where(a => a.Bis is null))
        {
            a.Schliessen(dienst.Jetzt);
        }
    }

    /// <summary>Punkt speichern, wenn der Einsatz gerade aufgezeichnet wird (AR-03); speichert nicht selbst.</summary>
    public static void Punkt(EinsatzDienst dienst, Einsatz? einsatz, string art, string bezug, string? name, double breite, double laenge, DateTimeOffset zeit)
    {
        if (einsatz is { ZeichnetAuf: true, Laeuft: true } && Spurpunkt.Erfassen(einsatz.Id, art, bezug, name, breite, laenge, zeit) is { } p)
        {
            dienst.Speicher.Hinzufuegen(p);
        }
    }
}

/// <summary>Aufzeichnung starten, pausieren, fortsetzen oder beenden; nur Einsatzleitung (AR-02).</summary>
public sealed record AufzeichnungSteuernBefehl(Guid Akteur, Guid EinsatzId, string Aktion);

public sealed class AufzeichnungSteuernHandler(EinsatzDienst dienst) : IHandler<AufzeichnungSteuernBefehl, Erledigt>
{
    public async Task<Result<Erledigt>> Handle(AufzeichnungSteuernBefehl anfrage, CancellationToken ct)
    {
        var geladen = await dienst.LadenAsync(anfrage.Akteur, anfrage.EinsatzId, ct);
        if (!geladen.IstErfolg)
        {
            return geladen.Fehler;
        }

        var k = geladen.Wert;
        if (!k.Leitung)
        {
            return EinsatzDienst.KeineLeitung;
        }

        var aktion = anfrage.Aktion?.Trim().ToLowerInvariant() ?? string.Empty;
        var ergebnis = k.Einsatz.AufzeichnungSteuern(aktion);
        if (!ergebnis.IstErfolg)
        {
            return ergebnis.Fehler;
        }

        if (k.Einsatz.ZeichnetAuf)
        {
            dienst.Speicher.Hinzufuegen(Aufzeichnungsabschnitt.Beginnen(k.Einsatz.Id, dienst.Jetzt));
        }
        else
        {
            await Aufzeichnen.SchliessenAsync(dienst, k.Einsatz.Id, ct);
        }

        dienst.Loggen(k.Einsatz.Id, anfrage.Akteur, "aufzeichnung", new Dictionary<string, string> { ["aktion"] = aktion });
        await dienst.Speicher.SpeichernAsync(ct);
        await dienst.Meldungen.GeaendertAsync(k.Einsatz.Id, ct);
        return Erledigt.Wert;
    }
}

/// <summary>Einsätze mit Aufzeichnung für die Verwaltung (AR-04); Recht «Alle Einsätze auswerten».</summary>
public sealed record AufzeichnungenAbfrage;

public sealed class AufzeichnungenAbfrageHandler(EinsatzDienst dienst) : IHandler<AufzeichnungenAbfrage, IReadOnlyList<AufgezeichneterEinsatzDto>>
{
    public async Task<Result<IReadOnlyList<AufgezeichneterEinsatzDto>>> Handle(AufzeichnungenAbfrage anfrage, CancellationToken ct) =>
        (await dienst.Speicher.AufgezeichneteAsync(ct))
            .Select(e => new AufgezeichneterEinsatzDto(e.Id, e.Typname, e.Typfarbe, e.Meldung, e.Alarmzeit, e.Beendet, e.Aufzeichnung))
            .ToList();
}

/// <summary>Replay eines aufgezeichneten Einsatzes (AR-04); Recht «Alle Einsätze auswerten», ohne Teilnahme.</summary>
public sealed record ReplayAbfrage(Guid EinsatzId);

public sealed class ReplayAbfrageHandler(EinsatzDienst dienst, ILageverlauf lage) : IHandler<ReplayAbfrage, ReplayDto>
{
    public async Task<Result<ReplayDto>> Handle(ReplayAbfrage anfrage, CancellationToken ct)
    {
        if (await dienst.Speicher.EinsatzAsync(anfrage.EinsatzId, ct) is not { } e)
        {
            return EinsatzDienst.NichtGefunden;
        }

        if (!e.Aufgezeichnet)
        {
            return Fehler.NichtGefunden("einsatz.keine_aufzeichnung", "Zu diesem Einsatz gibt es keine Aufzeichnung.");
        }

        var replay = await Replaybau.ErstellenAsync(dienst, lage, e, ct);
        return e.IstAnonymisiert(Anonymisierungsstufen.Anzeige) ? (await Pseudonyme.FuerAsync(dienst, Guid.Empty, e.Id, ct)).Replay(replay) : replay;
    }
}

/// <summary>Aufzeichnung eines Einsatzes löschen (AR-05); Recht «Endgültig löschen». Log und übrige Daten bleiben.</summary>
public sealed record AufzeichnungLoeschenBefehl(Guid Akteur, Guid EinsatzId);

public sealed class AufzeichnungLoeschenHandler(EinsatzDienst dienst, IEnumerable<IEinsatzAnonymisierung> module) : IHandler<AufzeichnungLoeschenBefehl, Erledigt>
{
    public async Task<Result<Erledigt>> Handle(AufzeichnungLoeschenBefehl anfrage, CancellationToken ct)
    {
        if (await dienst.Speicher.EinsatzAsync(anfrage.EinsatzId, ct) is not { } e)
        {
            return EinsatzDienst.NichtGefunden;
        }

        if (!e.Aufgezeichnet && e.Aufzeichnung == Aufzeichnungszustand.Aus)
        {
            return Fehler.NichtGefunden("einsatz.keine_aufzeichnung", "Zu diesem Einsatz gibt es keine Aufzeichnung.");
        }

        await dienst.Speicher.AufzeichnungLoeschenAsync(e.Id, ct);
        e.AufzeichnungLoeschen();

        // SG-25: Die Module löschen, was zur Aufzeichnung gehört (z. B. das Standortraster); Konten bleiben
        var auftrag = new Anonymisierungsauftrag(e.Id, Anonymisierungsstufen.Aufzeichnung, k => k, _ => string.Empty, t => t);
        foreach (var modul in module)
        {
            await modul.AnonymisierenAsync(auftrag, ct);
        }

        dienst.Loggen(e.Id, anfrage.Akteur, "aufzeichnung", new Dictionary<string, string> { ["aktion"] = "geloescht" });
        await dienst.Speicher.SpeichernAsync(ct);
        await dienst.Meldungen.GeaendertAsync(e.Id, ct);
        return Erledigt.Wert;
    }
}

/// <summary>Helikopter- und Fahrzeugpositionen aus dem Modul Mittel in die Aufzeichnung (AR-03, FZ-10).</summary>
public sealed class Aufzeichnungsspur(EinsatzDienst dienst) : IAufzeichnungsspur
{
    /// <summary>Mindestabstand zweier Punkte desselben Luftfahrzeugs.</summary>
    public static readonly TimeSpan Abstand = TimeSpan.FromSeconds(10);

    public async Task LuftfahrzeugeAsync(Guid einsatzId, IReadOnlyList<LuftfahrzeugPosition> positionen, CancellationToken ct)
    {
        if (positionen.Count == 0 || await dienst.Speicher.EinsatzAsync(einsatzId, ct) is not { ZeichnetAuf: true, Laeuft: true } e)
        {
            return;
        }

        var neu = false;
        foreach (var p in positionen.DistinctBy(p => p.Hex))
        {
            var zeit = p.Zeit > dienst.Jetzt ? dienst.Jetzt : p.Zeit;
            if (await dienst.Speicher.LetzterSpurpunktAsync(e.Id, p.Hex, ct) is { } letzte && zeit - letzte < Abstand)
            {
                continue;
            }

            Aufzeichnen.Punkt(dienst, e, Spurart.Helikopter, p.Hex, p.Name, p.Breite, p.Laenge, zeit);
            neu = true;
        }

        if (neu)
        {
            await dienst.Speicher.SpeichernAsync(ct);
        }
    }

    public async Task FahrzeugeAsync(Guid einsatzId, IReadOnlyList<FahrzeugPosition> positionen, CancellationToken ct)
    {
        if (positionen.Count == 0 || await dienst.Speicher.EinsatzAsync(einsatzId, ct) is not { ZeichnetAuf: true, Laeuft: true } e)
        {
            return;
        }

        var neu = false;
        foreach (var p in positionen.DistinctBy(p => p.FahrzeugId))
        {
            var bezug = p.FahrzeugId.ToString("D");
            var zeit = p.Zeit > dienst.Jetzt ? dienst.Jetzt : p.Zeit;
            if (await dienst.Speicher.LetzterSpurpunktAsync(e.Id, bezug, ct) is { } letzte && zeit - letzte < Abstand)
            {
                continue;
            }

            Aufzeichnen.Punkt(dienst, e, Spurart.Fahrzeug, bezug, p.Name, p.Breite, p.Laenge, zeit);
            neu = true;
        }

        if (neu)
        {
            await dienst.Speicher.SpeichernAsync(ct);
        }
    }
}

/// <summary>Baut das Replay eines Einsatzes für die Verwaltung (AR-04) und «Meine Einsätze» (LO-04).</summary>
internal static class Replaybau
{
    public static async Task<ReplayDto> ErstellenAsync(EinsatzDienst dienst, ILageverlauf lage, Einsatz e, CancellationToken ct)
    {
        var teilnahmen = await dienst.Speicher.TeilnahmenAsync([e.Id], ct);
        var namen = await dienst.NamenAsync(e.Id, teilnahmen, ct);
        string Name(Guid id) => namen.GetValueOrDefault(id, "?");
        var abschnitte = await dienst.Speicher.AbschnitteAsync(e.Id, ct);
        var punkte = await dienst.Speicher.SpurpunkteAsync(e.Id, ct);
        var rettlinge = await dienst.Speicher.RettlingeAsync(e.Id, ct);
        var konfig = await dienst.KonfigurationAsync(ct);

        var beginn = new[] { e.Gestartet }.Concat(abschnitte.Select(a => a.Von)).Concat(punkte.Select(p => p.Zeit)).Min();
        var ende = new[] { e.Beendet ?? dienst.Jetzt }.Concat(abschnitte.Select(a => a.Bis ?? dienst.Jetzt)).Concat(punkte.Select(p => p.Zeit)).Max();

        string SpurName(Spurpunkt p) => p.Art switch
        {
            Spurart.Person when Guid.TryParse(p.Bezug, out var id) => Name(id),
            Spurart.Rettling when Guid.TryParse(p.Bezug, out var id) => rettlinge.FirstOrDefault(r => r.Id == id) is { } r ? r.Name ?? $"#{r.Nummer}" : "?",
            _ => p.Name ?? p.Bezug,
        };

        var spuren = punkte.GroupBy(p => (p.Art, p.Bezug))
            .Select(g => new SpurDto(
                g.Key.Art,
                g.Key.Bezug,
                SpurName(g.Last()),
                g.Key.Art == Spurart.Person && Guid.TryParse(g.Key.Bezug, out var konto) ? teilnahmen.FirstOrDefault(t => t.KontoId == konto)?.SpezialrolleId : null,
                [.. g.Select(p => new[] { Math.Round((p.Zeit - beginn).TotalSeconds, 1), p.Breite, p.Laenge })]))
            .OrderBy(s => s.Art).ThenBy(s => s.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        var rollen = konfig.Spezialrollen.Where(r => r.Kategorie == e.Kategorie)
            .Select(r => new RolleImEinsatzDto(r.Id, r.Name, r.Farbe, r.Leitung, r.Aktiv, r.Posten)).ToList();
        var nachrichten = (await dienst.Speicher.NachrichtenAsync(e.Id, ct))
            .Where(n => n.Breite is not null && n.Laenge is not null).OrderBy(n => n.Zeit)
            .Select(n => n.AlsDto(Name(n.KontoId), Guid.Empty)).ToList();
        var verlauf = await lage.VerlaufAsync(e.Id, ct);
        var log = (await dienst.Speicher.LogAsync(e.Id, ct)).OrderBy(l => l.Id)
            .Select(l => new EinsatzlogDto(l.Id, l.Zeit, l.KontoId, l.KontoId is { } id ? Name(id) : EinsatzDienst.Von(l.Daten), l.Art, EinsatzDienst.Daten(l.Daten)))
            .ToList();

        return new ReplayDto(
            e.AlsDto(Name(e.GestartetVon)),
            beginn,
            ende,
            [.. abschnitte.Select(a => new AufzeichnungsabschnittDto(a.Von, a.Bis))],
            spuren,
            rollen,
            [.. rettlinge.Where(r => !r.Entfernt).OrderBy(r => r.Nummer).Select(Abbildung.AlsDto)],
            nachrichten,
            [.. verlauf.Markierungen.Select(m => new ReplaymarkierungDto(m.Id, m.Form.ToString(), m.Name, m.Farbe, m.Symbol, m.Punkte, m.Erstellt, m.Entfernt))],
            [.. verlauf.Pls.Select(p => new ReplayPlsDto(p.RettlingId, p.Breite, p.Laenge, p.Zeit))],
            log);
    }
}
