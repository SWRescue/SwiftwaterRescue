using Swiftwater.Dokumente.Contracts;
using Swiftwater.Dokumente.Domain;
using Swiftwater.Einsaetze.Contracts;
using Swiftwater.SharedKernel;

namespace Swiftwater.Dokumente.Application;

public sealed record VorschlagBefehl(Guid Akteur, VorschlagAnfrage Daten);

public sealed record VorschlagDateiBefehl(Guid Akteur, Guid Id, string? Dateiname, byte[] Daten);

public sealed record MeineVorschlaegeAbfrage(Guid Akteur);

public sealed record EingangAbfrage(Guid Akteur);

public sealed record VorschlagBearbeitenBefehl(Guid Akteur, Guid Id, VorschlagBearbeitenAnfrage Daten);

public sealed record VorschlagDateiAbfrage(Guid Akteur, Guid Id);

/// <summary>Vorschläge an die Redaktion und ihr Eingang (DO-07); Meldungen per Push, keine E-Mail.</summary>
public sealed class Vorschlaege(
    IDokumenteSpeicher speicher,
    Leserdienst leser,
    Redaktion redaktion,
    IGeraeteversand versand,
    TimeProvider zeit) :
    IHandler<VorschlagBefehl, VorschlagDto>,
    IHandler<VorschlagDateiBefehl, VorschlagDto>,
    IHandler<MeineVorschlaegeAbfrage, IReadOnlyList<VorschlagDto>>,
    IHandler<EingangAbfrage, IReadOnlyList<VorschlagDto>>,
    IHandler<VorschlagBearbeitenBefehl, VorschlagDto>,
    IHandler<VorschlagDateiAbfrage, Datei>
{
    private static readonly Fehler Fehlt = Fehler.NichtGefunden("dokumente.vorschlag_nicht_gefunden", "Diesen Vorschlag gibt es nicht.");

    public async Task<Result<VorschlagDto>> Handle(VorschlagBefehl anfrage, CancellationToken ct)
    {
        var a = anfrage.Daten;
        var s = await Sicht.LadenAsync(speicher, leser, anfrage.Akteur, ct);
        var ordner = a.OrdnerId;
        if (a.EintragId is { } eid)
        {
            if (s.Alle.FirstOrDefault(d => d.Id == eid) is not { } d || !s.Sieht(d))
            {
                return AblageLesen.Fehlt;
            }

            ordner = d.OrdnerId;
        }

        if (ordner is not { } o || s.Baum.Ordner(o) is null)
        {
            return Redaktion.OrdnerFehlt;
        }

        if (!s.Baum.Vorschlagen(o, s.Leser))
        {
            return Fehler.Verboten("dokumente.vorschlag_verboten", "In diesem Ordner sind keine Vorschläge möglich.");
        }

        if ((await speicher.VorschlaegeAsync(anfrage.Akteur, true, ct)).Count >= Vorschlag.OffenMax)
        {
            return Fehler.Konflikt("dokumente.vorschlaege_voll", $"Höchstens {Vorschlag.OffenMax} offene Vorschläge je Person.");
        }

        var v = Vorschlag.Neu(o, a.EintragId, anfrage.Akteur, a.Art ?? string.Empty, a.Titel, a.Text, zeit.GetUtcNow());
        if (!v.IstErfolg)
        {
            return v.Fehler;
        }

        speicher.Hinzufuegen(v.Wert);
        await speicher.SpeichernAsync(ct);

        // Redaktion des Ordners benachrichtigen (ohne die Person selbst)
        var redaktionen = (await leser.AlleAsync(ct))
            .Where(p => p.Person.KontoId != anfrage.Akteur && s.Baum.Pfad(o).Any(x => x.Redaktion.Trifft(p.Leser)))
            .Select(p => p.Person.KontoId)
            .ToList();
        await versand.HinweisAsync(redaktionen, "dokument", "Vorschlag zur Dokumentenablage", v.Wert.Titel.Length > 0 ? v.Wert.Titel : s.Baum.Ordner(o)!.Name, ct);
        return await DtoAsync(v.Wert, s, anfrage.Akteur, ct);
    }

    public async Task<Result<VorschlagDto>> Handle(VorschlagDateiBefehl anfrage, CancellationToken ct)
    {
        var v = await speicher.VorschlagAsync(anfrage.Id, ct);
        if (v is null || v.KontoId != anfrage.Akteur)
        {
            return Fehlt;
        }

        if (v.Stand != Vorschlag.Offen || v.Dateiname is not null || v.Art == Vorschlag.Hinweis)
        {
            return Fehler.Konflikt("dokumente.vorschlag_datei", "Eine Datei lässt sich nur einmal zu einem offenen Vorschlag anhängen.");
        }

        var name = Dateipruefung.Dateiname(anfrage.Dateiname);
        var typ = await redaktion.PruefenAsync(name, anfrage.Daten, ct);
        if (!typ.IstErfolg)
        {
            return typ.Fehler;
        }

        v.DateiAnhaengen(name, typ.Wert, anfrage.Daten.LongLength);
        speicher.Hinzufuegen(Dateiinhalt.Neu(v.Id, anfrage.Daten));
        await speicher.SpeichernAsync(ct);
        return await DtoAsync(v, await Sicht.LadenAsync(speicher, leser, anfrage.Akteur, ct), anfrage.Akteur, ct);
    }

    public async Task<Result<IReadOnlyList<VorschlagDto>>> Handle(MeineVorschlaegeAbfrage anfrage, CancellationToken ct)
    {
        var s = await Sicht.LadenAsync(speicher, leser, anfrage.Akteur, ct);
        var liste = new List<VorschlagDto>();
        foreach (var v in (await speicher.VorschlaegeAsync(anfrage.Akteur, false, ct)).OrderByDescending(v => v.Erstellt))
        {
            liste.Add(await DtoAsync(v, s, anfrage.Akteur, ct));
        }

        return liste;
    }

    /// <summary>Vorschläge der Ordner, die die Person redigiert; offene zuerst.</summary>
    public async Task<Result<IReadOnlyList<VorschlagDto>>> Handle(EingangAbfrage anfrage, CancellationToken ct)
    {
        var s = await Sicht.LadenAsync(speicher, leser, anfrage.Akteur, ct);
        var liste = new List<VorschlagDto>();
        foreach (var v in (await speicher.VorschlaegeAsync(null, false, ct))
            .Where(v => s.Baum.Redigieren(v.OrdnerId, s.Leser))
            .OrderBy(v => v.Stand == Vorschlag.Offen ? 0 : 1).ThenByDescending(v => v.Erstellt).Take(200))
        {
            liste.Add(await DtoAsync(v, s, anfrage.Akteur, ct));
        }

        return liste;
    }

    public async Task<Result<VorschlagDto>> Handle(VorschlagBearbeitenBefehl anfrage, CancellationToken ct)
    {
        var s = await Sicht.LadenAsync(speicher, leser, anfrage.Akteur, ct);
        var v = await speicher.VorschlagAsync(anfrage.Id, ct);
        if (v is null || !s.Baum.Redigieren(v.OrdnerId, s.Leser))
        {
            return Fehlt;
        }

        var jetzt = zeit.GetUtcNow();
        var r = v.Bearbeiten(anfrage.Daten.Stand ?? string.Empty, anfrage.Daten.Antwort, anfrage.Akteur, jetzt);
        if (!r.IstErfolg)
        {
            return r.Fehler;
        }

        // Übernehmen mit Datei: neuer Eintrag bzw. neue Version
        if (v.Stand == Vorschlag.Uebernommen && v.Dateiname is { } name && v.Inhaltstyp is { } typ && await speicher.InhaltAsync(v.Id, ct) is { } inhalt)
        {
            var uebernahme = await UebernehmenAsync(s, v, name, typ, inhalt.Daten, anfrage.Akteur, jetzt, ct);
            if (!uebernahme.IstErfolg)
            {
                return uebernahme.Fehler;
            }
        }

        await speicher.SpeichernAsync(ct);
        await versand.HinweisAsync([v.KontoId], "dokument", "Vorschlag bearbeitet", v.Titel.Length > 0 ? v.Titel : v.Text[..Math.Min(v.Text.Length, 60)], ct);
        return await DtoAsync(v, s, anfrage.Akteur, ct);
    }

    public async Task<Result<Datei>> Handle(VorschlagDateiAbfrage anfrage, CancellationToken ct)
    {
        var s = await Sicht.LadenAsync(speicher, leser, anfrage.Akteur, ct);
        var v = await speicher.VorschlagAsync(anfrage.Id, ct);
        if (v is null || (v.KontoId != anfrage.Akteur && !s.Baum.Redigieren(v.OrdnerId, s.Leser)) || v.Dateiname is null
            || await speicher.InhaltAsync(v.Id, ct) is not { } inhalt)
        {
            return Fehlt;
        }

        return new Datei(inhalt.Daten, v.Inhaltstyp ?? "application/octet-stream", v.Dateiname, false);
    }

    private async Task<Result> UebernehmenAsync(Sicht s, Vorschlag v, string name, string typ, byte[] daten, Guid akteur, DateTimeOffset jetzt, CancellationToken ct)
    {
        if (v.Art == Vorschlag.Version && v.DokumentId is { } id && s.Alle.FirstOrDefault(d => d.Id == id) is { Art: Dokument.Datei } d)
        {
            d.NeueVersion(true, akteur, jetzt);
            redaktion.Ablegen(d, name, typ, daten, true, akteur, jetzt);
            return Result.Erfolg();
        }

        if (v.Art == Vorschlag.NeuerEintrag)
        {
            var titel = v.Titel.Length > 0 ? v.Titel : Path.GetFileNameWithoutExtension(name);
            var neu = Dokument.Neu(v.OrdnerId, Dokument.Datei, new Eintragswerte(titel, v.Text.Length > Dokument.BeschreibungMax ? v.Text[..Dokument.BeschreibungMax] : v.Text, [], null, true, [], [], null, null, false, Bestaetigung.Ohne), akteur, jetzt);
            if (!neu.IstErfolg)
            {
                return neu.Fehler;
            }

            speicher.Hinzufuegen(neu.Wert);
            redaktion.Ablegen(neu.Wert, name, typ, daten, true, akteur, jetzt);
        }

        return Result.Erfolg();
    }

    private async Task<VorschlagDto> DtoAsync(Vorschlag v, Sicht s, Guid akteur, CancellationToken ct) => new(
        v.Id,
        v.OrdnerId,
        v.DokumentId,
        v.DokumentId is { } id ? s.Alle.FirstOrDefault(d => d.Id == id)?.Titel : null,
        v.Art,
        v.Titel,
        v.Text,
        v.Dateiname,
        v.Groesse,
        v.Stand,
        v.Antwort,
        v.Erstellt,
        await leser.NameAsync(v.KontoId, ct),
        v.KontoId == akteur);
}
