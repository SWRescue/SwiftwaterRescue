using Swiftwater.Dokumente.Contracts;
using Swiftwater.Dokumente.Domain;
using Swiftwater.SharedKernel;

namespace Swiftwater.Dokumente.Application;

public sealed record OrdnerVerwaltungAbfrage(Guid Akteur);

public sealed record OrdnerAnlegenBefehl(Guid Akteur, OrdnerAnfrage Daten);

public sealed record OrdnerAendernBefehl(Guid Akteur, Guid Id, OrdnerAnfrage Daten);

public sealed record OrdnerVerschiebenBefehl(Guid Akteur, Guid Id, VerschiebenAnfrage Daten);

public sealed record OrdnerLoeschenBefehl(Guid Akteur, Guid Id);

public sealed record AblageVerwaltungAbfrage;

public sealed record AblageeinstellungenBefehl(AblageeinstellungenDto Daten);

/// <summary>Verwaltung der Ablage (Recht «Dokumentenablage verwalten», prüft der Endpunkt): Ordner und Einstellungen (DO-03, DO-10, DO-14).</summary>
public sealed class AblageVerwaltung(IDokumenteSpeicher speicher, Leserdienst leser, IApplikationslog log) :
    IHandler<OrdnerVerwaltungAbfrage, IReadOnlyList<OrdnerDto>>,
    IHandler<OrdnerAnlegenBefehl, OrdnerDto>,
    IHandler<OrdnerAendernBefehl, Erledigt>,
    IHandler<OrdnerVerschiebenBefehl, Erledigt>,
    IHandler<OrdnerLoeschenBefehl, Erledigt>,
    IHandler<AblageVerwaltungAbfrage, AblageVerwaltungDto>,
    IHandler<AblageeinstellungenBefehl, Erledigt>
{
    /// <summary>Alle Ordner mit der Zahl der Personen, die sie sehen (DO-14).</summary>
    public async Task<Result<IReadOnlyList<OrdnerDto>>> Handle(OrdnerVerwaltungAbfrage anfrage, CancellationToken ct)
    {
        var s = await Sicht.LadenAsync(speicher, leser, anfrage.Akteur, ct);
        var alle = await leser.AlleAsync(ct);
        return s.Baum.Alle
            .OrderBy(o => o.Reihenfolge).ThenBy(o => o.Name, StringComparer.CurrentCultureIgnoreCase)
            .Select(o => s.Dto(o, alle.Count(p => s.Baum.Pfad(o.Id).All(x => x.Lesen.Trifft(p.Leser)))))
            .ToList();
    }

    public async Task<Result<OrdnerDto>> Handle(OrdnerAnlegenBefehl anfrage, CancellationToken ct)
    {
        var a = anfrage.Daten;
        var ordner = await speicher.OrdnerAsync(ct);
        if (a.ElternId is { } e && ordner.All(o => o.Id != e))
        {
            return Redaktion.OrdnerFehlt;
        }

        var reihenfolge = ordner.Where(o => o.ElternId == a.ElternId).Select(o => o.Reihenfolge + 1).DefaultIfEmpty(0).Max();
        var o = Ordner.Neu(a.ElternId, a.Name, Abbildung.Zugriff(a.Lesen, Zugriff.Jede), Abbildung.Zugriff(a.Redaktion, Zugriff.Niemand), Abbildung.Zugriff(a.Vorschlagen, Zugriff.Jede), a.Teilbar, reihenfolge);
        if (!o.IstErfolg)
        {
            return o.Fehler;
        }

        speicher.Hinzufuegen(o.Wert);
        await speicher.SpeichernAsync(ct);
        var s = await Sicht.LadenAsync(speicher, leser, anfrage.Akteur, ct);
        return s.Dto(o.Wert, null);
    }

    public async Task<Result<Erledigt>> Handle(OrdnerAendernBefehl anfrage, CancellationToken ct)
    {
        var a = anfrage.Daten;
        if ((await speicher.OrdnerAsync(ct)).FirstOrDefault(o => o.Id == anfrage.Id) is not { } o)
        {
            return Redaktion.OrdnerFehlt;
        }

        var r = o.Aendern(a.Name, Abbildung.Zugriff(a.Lesen, o.Lesen), Abbildung.Zugriff(a.Redaktion, o.Redaktion), Abbildung.Zugriff(a.Vorschlagen, o.Vorschlagen), a.Teilbar);
        if (!r.IstErfolg)
        {
            return r.Fehler;
        }

        await speicher.SpeichernAsync(ct);
        await log.SchreibenAsync(Logstufe.Info, "dokumente", "Zugriffe eines Ordners geändert", anfrage.Akteur, ct);
        return Erledigt.Wert;
    }

    public async Task<Result<Erledigt>> Handle(OrdnerVerschiebenBefehl anfrage, CancellationToken ct)
    {
        var baum = new Ablagebaum(await speicher.OrdnerAsync(ct));
        if (baum.Ordner(anfrage.Id) is not { } o)
        {
            return Redaktion.OrdnerFehlt;
        }

        if (!baum.DarfVerschieben(o.Id, anfrage.Daten.Ziel))
        {
            return Fehler.Validierung("dokumente.ordner_kreis", "Ein Ordner kann nicht in sich selbst verschoben werden.");
        }

        o.Verschieben(anfrage.Daten.Ziel, anfrage.Daten.Reihenfolge);
        await speicher.SpeichernAsync(ct);
        return Erledigt.Wert;
    }

    public async Task<Result<Erledigt>> Handle(OrdnerLoeschenBefehl anfrage, CancellationToken ct)
    {
        var ordner = await speicher.OrdnerAsync(ct);
        if (ordner.FirstOrDefault(o => o.Id == anfrage.Id) is not { } o)
        {
            return Redaktion.OrdnerFehlt;
        }

        if (ordner.Any(x => x.ElternId == o.Id) || (await speicher.DokumenteAsync(ct)).Any(d => d.OrdnerId == o.Id))
        {
            return Fehler.Konflikt("dokumente.ordner_nicht_leer", "Nur leere Ordner lassen sich löschen.");
        }

        foreach (var v in await speicher.VorschlaegeAsync(null, false, ct))
        {
            if (v.OrdnerId == o.Id)
            {
                speicher.Entfernen(v);
            }
        }

        speicher.Entfernen(o);
        await speicher.SpeichernAsync(ct);
        return Erledigt.Wert;
    }

    public async Task<Result<AblageVerwaltungDto>> Handle(AblageVerwaltungAbfrage anfrage, CancellationToken ct)
    {
        var w = (await speicher.AblageeinstellungenAsync(ct)).Werte;
        return new AblageVerwaltungDto(
            new AblageeinstellungenDto(w.Dateitypen, w.Endungen, w.DateiMb, w.SpeicherMb, w.Versionen, w.OfflineMb, w.NurTeilbare, w.ExternHerunterladen, w.ExternProStunde, w.Abschnitte, w.PersonenOrdnen),
            [.. Dateipruefung.Katalog.Select(t => new DateitypDto(t.Code, t.Endungen, t.Anzeigen))],
            Ablagewerte.AlleAbschnitte,
            await speicher.BelegtAsync(ct),
            (await speicher.VorschlaegeAsync(null, true, ct)).Count);
    }

    public async Task<Result<Erledigt>> Handle(AblageeinstellungenBefehl anfrage, CancellationToken ct)
    {
        var d = anfrage.Daten;
        var e = await speicher.AblageeinstellungenAsync(ct);
        var r = e.Aendern(new Ablagewerte(
            d.Dateitypen ?? [], d.Endungen ?? [], d.DateiMb, d.SpeicherMb, d.Versionen, d.OfflineMb, d.NurTeilbare, d.ExternHerunterladen, d.ExternProStunde, d.Abschnitte ?? [], d.PersonenOrdnen));
        if (!r.IstErfolg)
        {
            return r.Fehler;
        }

        await speicher.SpeichernAsync(ct);
        return Erledigt.Wert;
    }
}
