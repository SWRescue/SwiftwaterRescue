using Swiftwater.Dokumente.Contracts;
using Swiftwater.Dokumente.Domain;
using Swiftwater.Einsaetze.Contracts;
using Swiftwater.SharedKernel;

namespace Swiftwater.Dokumente.Application;

public sealed record AblageAbfrage(Guid Akteur);

public sealed record EintragAbfrage(Guid Akteur, Guid Id);

public sealed record DateiAbfrage(Guid Akteur, Guid Id, Guid? VersionId);

public sealed record SucheAbfrage(Guid Akteur, string? Begriff);

public sealed record BestaetigenBefehl(Guid Akteur, Guid Id);

public sealed record FavoritBefehl(Guid Akteur, Guid Id, bool An);

/// <summary>Die Ablage für alle Angemeldeten: Lesen, Suche, Lesebestätigung und Favoriten (DO-01 bis DO-09).</summary>
public sealed class AblageLesen(IDokumenteSpeicher speicher, Leserdienst leser, TimeProvider zeit) :
    IHandler<AblageAbfrage, AblageDto>,
    IHandler<EintragAbfrage, EintragDetailDto>,
    IHandler<DateiAbfrage, Datei>,
    IHandler<SucheAbfrage, IReadOnlyList<SuchtrefferDto>>,
    IHandler<BestaetigenBefehl, EintragDto>,
    IHandler<FavoritBefehl, Erledigt>
{
    internal static readonly Fehler Fehlt = Fehler.NichtGefunden("dokumente.nicht_gefunden", "Diesen Eintrag gibt es nicht.");
    private const int ZuletztMax = 20;

    public async Task<Result<AblageDto>> Handle(AblageAbfrage anfrage, CancellationToken ct)
    {
        var s = await Sicht.LadenAsync(speicher, leser, anfrage.Akteur, ct);
        var merk = await speicher.MerkeintraegeAsync(anfrage.Akteur, ct);
        var favoriten = merk.Where(m => m.Art == Merkeintrag.Favorit).Select(m => m.DokumentId).ToHashSet();
        var eigene = await speicher.BestaetigungenAsync(null, anfrage.Akteur, ct);
        var sichtbar = s.Sichtbare.ToList();
        var ids = sichtbar.Select(d => d.Id).ToHashSet();
        var e = (await speicher.AblageeinstellungenAsync(ct)).Werte;
        var offen = (await speicher.VorschlaegeAsync(anfrage.Akteur, true, ct)).Count;
        return new AblageDto(
            [.. s.Baum.Alle.Where(o => s.Baum.Lesen(o.Id, s.Leser)).OrderBy(o => o.Reihenfolge).ThenBy(o => o.Name, StringComparer.CurrentCultureIgnoreCase).Select(o => s.Dto(o, null))],
            [.. sichtbar.OrderBy(d => d.Titel, StringComparer.CurrentCultureIgnoreCase).Select(d => s.Dto(d, favoriten, eigene))],
            [.. merk.Where(m => m.Art == Merkeintrag.Geoeffnet && ids.Contains(m.DokumentId)).OrderByDescending(m => m.Zeit).Select(m => m.DokumentId)],
            e.Abschnitte,
            e.PersonenOrdnen,
            e.OfflineMb,
            s.Leser.Verwalten,
            offen);
    }

    public async Task<Result<EintragDetailDto>> Handle(EintragAbfrage anfrage, CancellationToken ct)
    {
        var s = await Sicht.LadenAsync(speicher, leser, anfrage.Akteur, ct);
        if (s.Alle.FirstOrDefault(d => d.Id == anfrage.Id) is not { } d || !s.Sieht(d))
        {
            return Fehlt;
        }

        // «Zuletzt geöffnet» (DO-09)
        var merk = await speicher.MerkeintraegeAsync(anfrage.Akteur, ct);
        var jetzt = zeit.GetUtcNow();
        if (merk.FirstOrDefault(m => m.Art == Merkeintrag.Geoeffnet && m.DokumentId == d.Id) is { } m)
        {
            m.Erneut(jetzt);
        }
        else
        {
            speicher.Hinzufuegen(Merkeintrag.Neu(anfrage.Akteur, d.Id, Merkeintrag.Geoeffnet, jetzt));
            foreach (var alt in merk.Where(x => x.Art == Merkeintrag.Geoeffnet).OrderByDescending(x => x.Zeit).Skip(ZuletztMax - 1))
            {
                speicher.Entfernen(alt);
            }
        }

        await speicher.SpeichernAsync(ct);
        var favoriten = merk.Where(x => x.Art == Merkeintrag.Favorit).Select(x => x.DokumentId).ToHashSet();
        var eigene = await speicher.BestaetigungenAsync(d.Id, anfrage.Akteur, ct);
        var versionen = d.Art == Dokument.Datei && s.Redigiert(d) ? await VersionenAsync(d.Id, ct) : [];
        return new EintragDetailDto(
            s.Dto(d, favoriten, eigene),
            d.Inhalt,
            versionen,
            [.. s.Baum.Pfad(d.OrdnerId).Select(o => o.Name)],
            s.Baum.Vorschlagen(d.OrdnerId, s.Leser));
    }

    private async Task<IReadOnlyList<VersionDto>> VersionenAsync(Guid id, CancellationToken ct)
    {
        var liste = new List<VersionDto>();
        foreach (var v in (await speicher.VersionenAsync(id, ct)).OrderByDescending(v => v.Nummer))
        {
            liste.Add(new VersionDto(v.Id, v.Nummer, v.Dateiname, v.Groesse, v.Wesentlich, v.Erstellt, await leser.NameAsync(v.Von, ct)));
        }

        return liste;
    }

    public async Task<Result<Datei>> Handle(DateiAbfrage anfrage, CancellationToken ct)
    {
        var s = await Sicht.LadenAsync(speicher, leser, anfrage.Akteur, ct);
        if (s.Alle.FirstOrDefault(d => d.Id == anfrage.Id) is not { } d || !s.Sieht(d) || d.Art != Dokument.Datei)
        {
            return Fehlt;
        }

        // Frühere Versionen nur für die Redaktion
        var v = anfrage.VersionId is { } vid && s.Redigiert(d)
            ? (await speicher.VersionenAsync(d.Id, ct)).FirstOrDefault(x => x.Id == vid)
            : s.Laufend(d.Id);
        if (v is null || await speicher.InhaltAsync(v.Id, ct) is not { } inhalt)
        {
            return Fehlt;
        }

        return new Datei(inhalt.Daten, v.Inhaltstyp, v.Dateiname, Dateipruefung.Anzeigen(v.Inhaltstyp));
    }

    public async Task<Result<IReadOnlyList<SuchtrefferDto>>> Handle(SucheAbfrage anfrage, CancellationToken ct)
    {
        var begriff = (anfrage.Begriff ?? string.Empty).Trim();
        if (begriff.Length is < 2 or > 100)
        {
            return Fehler.Validierung("dokumente.suche", "Suchbegriff: 2 bis 100 Zeichen.");
        }

        var s = await Sicht.LadenAsync(speicher, leser, anfrage.Akteur, ct);
        var sichtbar = s.Sichtbare.ToList();
        var treffer = new List<SuchtrefferDto>();
        var vgl = StringComparison.CurrentCultureIgnoreCase;
        foreach (var d in sichtbar)
        {
            if (d.Titel.Contains(begriff, vgl))
            {
                treffer.Add(new SuchtrefferDto(d.Id, d.Titel, "titel", null, null));
            }
            else if (d.Schlagwoerter.FirstOrDefault(w => w.Contains(begriff, vgl)) is { } w)
            {
                treffer.Add(new SuchtrefferDto(d.Id, d.Titel, "schlagwort", w, null));
            }
            else if (d.Beschreibung.IndexOf(begriff, vgl) is var i and >= 0)
            {
                treffer.Add(new SuchtrefferDto(d.Id, d.Titel, "beschreibung", Suche.Ausschnitt(d.Beschreibung, i, begriff.Length), null));
            }
            else if (d.Inhalt is { } text && text.IndexOf(begriff, vgl) is var j and >= 0)
            {
                treffer.Add(new SuchtrefferDto(d.Id, d.Titel, "text", Suche.Ausschnitt(text, j, begriff.Length), null));
            }
        }

        var gefunden = treffer.Select(t => t.EintragId).ToHashSet();
        var versionen = sichtbar.Where(d => !gefunden.Contains(d.Id)).Select(d => s.Laufend(d.Id)?.Id).OfType<Guid>().ToList();
        if (versionen.Count > 0)
        {
            foreach (var t in await speicher.TexteSuchenAsync(versionen, begriff, ct))
            {
                if (t.Finden(begriff) is { } f && sichtbar.FirstOrDefault(d => d.Id == t.DokumentId) is { } d)
                {
                    treffer.Add(new SuchtrefferDto(d.Id, d.Titel, "datei", f.Ausschnitt, f.Seite));
                }
            }
        }

        return treffer.Take(50).ToList();
    }

    public async Task<Result<EintragDto>> Handle(BestaetigenBefehl anfrage, CancellationToken ct)
    {
        var s = await Sicht.LadenAsync(speicher, leser, anfrage.Akteur, ct);
        if (s.Alle.FirstOrDefault(d => d.Id == anfrage.Id) is not { } d || !s.Sieht(d))
        {
            return Fehlt;
        }

        var eigene = await speicher.BestaetigungenAsync(d.Id, anfrage.Akteur, ct);
        var b = eigene.Count > 0 ? eigene[0] : null;
        if (b is null)
        {
            b = Lesebestaetigung.Neu(d.Id, anfrage.Akteur);
            speicher.Hinzufuegen(b);
            eigene = [b];
        }

        b.Bestaetigen(d.Version, zeit.GetUtcNow());
        await speicher.SpeichernAsync(ct);
        var merk = await speicher.MerkeintraegeAsync(anfrage.Akteur, ct);
        return s.Dto(d, [.. merk.Where(m => m.Art == Merkeintrag.Favorit).Select(m => m.DokumentId)], eigene);
    }

    public async Task<Result<Erledigt>> Handle(FavoritBefehl anfrage, CancellationToken ct)
    {
        var s = await Sicht.LadenAsync(speicher, leser, anfrage.Akteur, ct);
        if (s.Alle.FirstOrDefault(d => d.Id == anfrage.Id) is not { } d || !s.Sieht(d))
        {
            return Fehlt;
        }

        var f = (await speicher.MerkeintraegeAsync(anfrage.Akteur, ct)).FirstOrDefault(m => m.Art == Merkeintrag.Favorit && m.DokumentId == d.Id);
        if (anfrage.An && f is null)
        {
            speicher.Hinzufuegen(Merkeintrag.Neu(anfrage.Akteur, d.Id, Merkeintrag.Favorit, zeit.GetUtcNow()));
        }
        else if (!anfrage.An && f is not null)
        {
            speicher.Entfernen(f);
        }

        await speicher.SpeichernAsync(ct);
        return Erledigt.Wert;
    }
}

/// <summary>Erinnert an fällige Lesebestätigungen (DO-06): einmal je Version, sobald die Frist in einem Tag abläuft.</summary>
internal sealed class Bestaetigungserinnerung(IDokumenteSpeicher speicher, Leserdienst leser, IGeraeteversand versand) : IFaelligkeit
{
    public async Task AusfuehrenAsync(DateTimeOffset jetzt, CancellationToken ct)
    {
        var faellig = (await speicher.DokumenteAsync(ct))
            .Where(d => d.Aktiv && d.Bestaetigung.Aktiv && d.Frist is { } f && f - jetzt <= TimeSpan.FromDays(1))
            .ToList();
        if (faellig.Count == 0)
        {
            return;
        }

        var baum = new Ablagebaum(await speicher.OrdnerAsync(ct));
        var alle = await leser.AlleAsync(ct);
        foreach (var d in faellig)
        {
            var bestaetigungen = await speicher.BestaetigungenAsync(d.Id, null, ct);
            var empfaenger = new List<Guid>();
            foreach (var (person, l) in alle)
            {
                if (!baum.Lesen(d.OrdnerId, l) || !d.Pflichtig(l))
                {
                    continue;
                }

                var b = bestaetigungen.FirstOrDefault(x => x.KontoId == person.KontoId);
                if (d.Bestaetigt(b?.Version is >= 0 ? b.Version : null) || (b?.Erinnert is { } e && e >= d.BestaetigungSeit))
                {
                    continue;
                }

                if (b is null)
                {
                    b = Lesebestaetigung.Neu(d.Id, person.KontoId);
                    speicher.Hinzufuegen(b);
                }

                b.Erinnern(jetzt);
                empfaenger.Add(person.KontoId);
            }

            await speicher.SpeichernAsync(ct);
            await versand.HinweisAsync(empfaenger, "dokument", "Lesebestätigung", d.Titel, ct);
        }
    }
}
