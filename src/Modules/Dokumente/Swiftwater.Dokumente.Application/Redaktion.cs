using Swiftwater.Dokumente.Contracts;
using Swiftwater.Dokumente.Domain;
using Swiftwater.Einsaetze.Contracts;
using Swiftwater.SharedKernel;

namespace Swiftwater.Dokumente.Application;

public sealed record EintragAnlegenBefehl(Guid Akteur, EintragAnfrage Daten);

public sealed record EintragAendernBefehl(Guid Akteur, Guid Id, EintragAnfrage Daten);

public sealed record EintragVerschiebenBefehl(Guid Akteur, Guid Id, Guid Ziel);

public sealed record EintragLoeschenBefehl(Guid Akteur, Guid Id);

public sealed record DateiHochladenBefehl(Guid Akteur, Guid OrdnerId, string? Dateiname, byte[] Daten);

public sealed record VersionHochladenBefehl(Guid Akteur, Guid Id, string? Dateiname, byte[] Daten, bool Wesentlich);

public sealed record VersionWiederherstellenBefehl(Guid Akteur, Guid Id, Guid VersionId);

public sealed record BestaetigungenAbfrage(Guid Akteur, Guid Id);

public sealed record ErinnernBefehl(Guid Akteur, Guid Id);

/// <summary>Redaktion der Einträge: anlegen, hochladen, Versionen, verschieben, löschen, Lesebestätigungen (DO-02 bis DO-07, DO-10, DO-14).</summary>
public sealed class Redaktion(
    IDokumenteSpeicher speicher,
    Leserdienst leser,
    ITextauszug textauszug,
    IGeraeteversand versand,
    IApplikationslog log,
    TimeProvider zeit) :
    IHandler<EintragAnlegenBefehl, EintragDto>,
    IHandler<EintragAendernBefehl, EintragDto>,
    IHandler<EintragVerschiebenBefehl, Erledigt>,
    IHandler<EintragLoeschenBefehl, Erledigt>,
    IHandler<DateiHochladenBefehl, EintragDto>,
    IHandler<VersionHochladenBefehl, EintragDto>,
    IHandler<VersionWiederherstellenBefehl, EintragDto>,
    IHandler<BestaetigungenAbfrage, BestaetigungenDto>,
    IHandler<ErinnernBefehl, BestaetigungenDto>
{
    internal static readonly Fehler KeineRedaktion = Fehler.Verboten("dokumente.keine_redaktion", "Diesen Ordner pflegt eine andere Redaktion.");
    internal static readonly Fehler OrdnerFehlt = Fehler.NichtGefunden("dokumente.ordner_nicht_gefunden", "Diesen Ordner gibt es nicht.");

    public async Task<Result<EintragDto>> Handle(EintragAnlegenBefehl anfrage, CancellationToken ct)
    {
        var a = anfrage.Daten;
        var s = await Sicht.LadenAsync(speicher, leser, anfrage.Akteur, ct);
        if (a.OrdnerId is not { } ordner || s.Baum.Ordner(ordner) is null)
        {
            return OrdnerFehlt;
        }

        if (!s.Baum.Redigieren(ordner, s.Leser))
        {
            return KeineRedaktion;
        }

        if (a.Art is not (Dokument.Seite or Dokument.Link))
        {
            return Fehler.Validierung("dokumente.art", "Hier entstehen Seiten und Links; Dateien beim Hochladen.");
        }

        var d = Dokument.Neu(ordner, a.Art, Abbildung.Werte(a), anfrage.Akteur, zeit.GetUtcNow());
        if (!d.IstErfolg)
        {
            return d.Fehler;
        }

        speicher.Hinzufuegen(d.Wert);
        await speicher.SpeichernAsync(ct);
        return s.Dto(d.Wert, [], []);
    }

    public async Task<Result<EintragDto>> Handle(EintragAendernBefehl anfrage, CancellationToken ct)
    {
        var (s, d, f) = await RedigierbarAsync(anfrage.Akteur, anfrage.Id, ct);
        if (f is not null)
        {
            return f;
        }

        var r = d!.Aendern(Abbildung.Werte(anfrage.Daten), anfrage.Daten.Wesentlich, anfrage.Akteur, zeit.GetUtcNow());
        if (!r.IstErfolg)
        {
            return r.Fehler;
        }

        await speicher.SpeichernAsync(ct);
        return s!.Dto(d, [], await speicher.BestaetigungenAsync(d.Id, anfrage.Akteur, ct));
    }

    public async Task<Result<Erledigt>> Handle(EintragVerschiebenBefehl anfrage, CancellationToken ct)
    {
        var (s, d, f) = await RedigierbarAsync(anfrage.Akteur, anfrage.Id, ct);
        if (f is not null)
        {
            return f;
        }

        if (s!.Baum.Ordner(anfrage.Ziel) is null)
        {
            return OrdnerFehlt;
        }

        if (!s.Baum.Redigieren(anfrage.Ziel, s.Leser))
        {
            return KeineRedaktion;
        }

        d!.Verschieben(anfrage.Ziel);
        await speicher.SpeichernAsync(ct);
        return Erledigt.Wert;
    }

    public async Task<Result<Erledigt>> Handle(EintragLoeschenBefehl anfrage, CancellationToken ct)
    {
        var (_, d, f) = await RedigierbarAsync(anfrage.Akteur, anfrage.Id, ct);
        if (f is not null)
        {
            return f;
        }

        await speicher.DokumentLoeschenAsync(d!.Id, ct);
        await log.SchreibenAsync(Logstufe.Info, "dokumente", "Eintrag gelöscht", anfrage.Akteur, ct);
        return Erledigt.Wert;
    }

    public async Task<Result<EintragDto>> Handle(DateiHochladenBefehl anfrage, CancellationToken ct)
    {
        var s = await Sicht.LadenAsync(speicher, leser, anfrage.Akteur, ct);
        if (s.Baum.Ordner(anfrage.OrdnerId) is null)
        {
            return OrdnerFehlt;
        }

        if (!s.Baum.Redigieren(anfrage.OrdnerId, s.Leser))
        {
            return KeineRedaktion;
        }

        var name = Dateipruefung.Dateiname(anfrage.Dateiname);
        var typ = await PruefenAsync(name, anfrage.Daten, ct);
        if (!typ.IstErfolg)
        {
            return typ.Fehler;
        }

        var jetzt = zeit.GetUtcNow();
        var titel = Path.GetFileNameWithoutExtension(name);
        var werte = new Eintragswerte(titel.Length == 0 ? name : titel[..Math.Min(titel.Length, Dokument.TitelMax)], null, [], null, true, [], [], null, null, false, Bestaetigung.Ohne);
        var d = Dokument.Neu(anfrage.OrdnerId, Dokument.Datei, werte, anfrage.Akteur, jetzt);
        if (!d.IstErfolg)
        {
            return d.Fehler;
        }

        speicher.Hinzufuegen(d.Wert);
        Ablegen(d.Wert, name, typ.Wert, anfrage.Daten, true, anfrage.Akteur, jetzt);
        await speicher.SpeichernAsync(ct);
        s = await Sicht.LadenAsync(speicher, leser, anfrage.Akteur, ct);
        return s.Dto(d.Wert, [], []);
    }

    public async Task<Result<EintragDto>> Handle(VersionHochladenBefehl anfrage, CancellationToken ct)
    {
        var (_, d, f) = await RedigierbarAsync(anfrage.Akteur, anfrage.Id, ct);
        if (f is not null)
        {
            return f;
        }

        if (d!.Art != Dokument.Datei)
        {
            return Fehler.Validierung("dokumente.keine_datei", "Nur Dateien haben Versionen.");
        }

        var name = Dateipruefung.Dateiname(anfrage.Dateiname);
        var typ = await PruefenAsync(name, anfrage.Daten, ct);
        if (!typ.IstErfolg)
        {
            return typ.Fehler;
        }

        var jetzt = zeit.GetUtcNow();
        d.NeueVersion(anfrage.Wesentlich, anfrage.Akteur, jetzt);
        Ablegen(d, name, typ.Wert, anfrage.Daten, anfrage.Wesentlich, anfrage.Akteur, jetzt);
        await speicher.SpeichernAsync(ct);
        await AlteVersionenAsync(d, ct);
        return (await Sicht.LadenAsync(speicher, leser, anfrage.Akteur, ct)).Dto(d, [], []);
    }

    public async Task<Result<EintragDto>> Handle(VersionWiederherstellenBefehl anfrage, CancellationToken ct)
    {
        var (_, d, f) = await RedigierbarAsync(anfrage.Akteur, anfrage.Id, ct);
        if (f is not null)
        {
            return f;
        }

        var v = (await speicher.VersionenAsync(d!.Id, ct)).FirstOrDefault(x => x.Id == anfrage.VersionId);
        if (v is null || await speicher.InhaltAsync(v.Id, ct) is not { } inhalt)
        {
            return Fehler.NichtGefunden("dokumente.version_nicht_gefunden", "Diese Version gibt es nicht mehr.");
        }

        var jetzt = zeit.GetUtcNow();
        d.Wiederhergestellt(anfrage.Akteur, jetzt);
        Ablegen(d, v.Dateiname, v.Inhaltstyp, inhalt.Daten, true, anfrage.Akteur, jetzt);
        await speicher.SpeichernAsync(ct);
        await AlteVersionenAsync(d, ct);
        return (await Sicht.LadenAsync(speicher, leser, anfrage.Akteur, ct)).Dto(d, [], []);
    }

    public async Task<Result<BestaetigungenDto>> Handle(BestaetigungenAbfrage anfrage, CancellationToken ct)
    {
        var (s, d, f) = await RedigierbarAsync(anfrage.Akteur, anfrage.Id, ct);
        if (f is not null)
        {
            return f;
        }

        return await UebersichtAsync(s!, d!, ct);
    }

    public async Task<Result<BestaetigungenDto>> Handle(ErinnernBefehl anfrage, CancellationToken ct)
    {
        var (s, d, f) = await RedigierbarAsync(anfrage.Akteur, anfrage.Id, ct);
        if (f is not null)
        {
            return f;
        }

        var u = await UebersichtAsync(s!, d!, ct);
        var offen = u.Personen.Where(p => p.Pflichtig && !p.Aktuell).Select(p => p.KontoId).ToList();
        var jetzt = zeit.GetUtcNow();
        var bestaetigungen = await speicher.BestaetigungenAsync(d!.Id, null, ct);
        foreach (var k in offen)
        {
            var b = bestaetigungen.FirstOrDefault(x => x.KontoId == k);
            if (b is null)
            {
                b = Lesebestaetigung.Neu(d.Id, k);
                speicher.Hinzufuegen(b);
            }

            b.Erinnern(jetzt);
        }

        await speicher.SpeichernAsync(ct);
        await versand.HinweisAsync(offen, "dokument", "Lesebestätigung", d.Titel, ct);
        return await UebersichtAsync(s!, d, ct);
    }

    private async Task<BestaetigungenDto> UebersichtAsync(Sicht s, Dokument d, CancellationToken ct)
    {
        var bestaetigungen = await speicher.BestaetigungenAsync(d.Id, null, ct);
        var personen = new List<BestaetigungsstandDto>();
        foreach (var (p, l) in await leser.AlleAsync(ct))
        {
            if (!s.Baum.Lesen(d.OrdnerId, l))
            {
                continue;
            }

            var b = bestaetigungen.FirstOrDefault(x => x.KontoId == p.KontoId);
            var version = b?.Version is >= 0 ? b.Version : (int?)null;
            personen.Add(new BestaetigungsstandDto(p.KontoId, p.Name, d.Pflichtig(l), version, version is null ? null : b!.Zeit, d.Bestaetigt(version), b?.Erinnert));
        }

        return new BestaetigungenDto(d.BestaetigungsVersion, d.Frist, [.. personen.OrderBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase)]);
    }

    private async Task<(Sicht? Sicht, Dokument? Dokument, Fehler? Fehler)> RedigierbarAsync(Guid akteur, Guid id, CancellationToken ct)
    {
        var s = await Sicht.LadenAsync(speicher, leser, akteur, ct);
        if (s.Alle.FirstOrDefault(d => d.Id == id) is not { } d || !s.Baum.Lesen(d.OrdnerId, s.Leser))
        {
            return (null, null, AblageLesen.Fehlt);
        }

        return s.Redigiert(d) ? (s, d, null) : (null, null, KeineRedaktion);
    }

    /// <summary>Prüft Typ, Inhalt, Grösse und Speicher (DO-10).</summary>
    internal async Task<Result<string>> PruefenAsync(string name, byte[] daten, CancellationToken ct)
    {
        var e = (await speicher.AblageeinstellungenAsync(ct)).Werte;
        if (daten.Length == 0)
        {
            return Fehler.Validierung("dokumente.leer", "Die Datei ist leer.");
        }

        if (daten.LongLength > e.DateiMb * 1024L * 1024L)
        {
            return Fehler.Validierung("dokumente.zu_gross", $"Die Datei ist grösser als {e.DateiMb} MB.");
        }

        if (await speicher.BelegtAsync(ct) + daten.LongLength > e.SpeicherMb * 1024L * 1024L)
        {
            return Fehler.Konflikt("dokumente.speicher_voll", "Der Speicher der Ablage ist voll.");
        }

        return Dateipruefung.Pruefen(name, daten, e.Dateitypen, e.Endungen);
    }

    /// <summary>Legt die laufende Version mit Inhalt und ausgelesenem Text ab.</summary>
    internal void Ablegen(Dokument d, string name, string typ, byte[] daten, bool wesentlich, Guid von, DateTimeOffset jetzt)
    {
        var v = Dateiversion.Neu(d.Id, d.Version, name, typ, daten.LongLength, wesentlich, von, jetzt);
        speicher.Hinzufuegen(v);
        speicher.Hinzufuegen(Dateiinhalt.Neu(v.Id, daten));
        IReadOnlyList<string> seiten;
        try
        {
            seiten = textauszug.Seiten(daten, typ);
        }
        catch (Exception ex) when (ex is not OperationCanceledException and not OutOfMemoryException)
        {
            // Text nicht lesbar (z. B. beschädigtes PDF): ohne Volltext ablegen
            seiten = [];
        }

        if (seiten.Count > 0)
        {
            speicher.Hinzufuegen(Dateitext.Neu(v.Id, d.Id, seiten));
        }
    }

    /// <summary>Nur die eingestellte Zahl Versionen behalten (DO-02).</summary>
    private async Task AlteVersionenAsync(Dokument d, CancellationToken ct)
    {
        var behalten = (await speicher.AblageeinstellungenAsync(ct)).Werte.Versionen;
        var weg = (await speicher.VersionenAsync(d.Id, ct)).OrderByDescending(v => v.Nummer).Skip(behalten).Select(v => v.Id).ToList();
        if (weg.Count > 0)
        {
            await speicher.VersionenLoeschenAsync(weg, ct);
        }
    }
}
