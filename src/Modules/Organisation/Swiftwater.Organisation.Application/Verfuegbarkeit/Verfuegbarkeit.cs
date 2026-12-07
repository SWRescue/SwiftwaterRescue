using Swiftwater.Identitaet.Contracts;
using Swiftwater.Organisation.Application.Abstraktionen;
using Swiftwater.Organisation.Application.Gemeinsam;
using Swiftwater.Organisation.Contracts;
using Swiftwater.Organisation.Domain.Verfuegbarkeit;
using Swiftwater.SharedKernel;

namespace Swiftwater.Organisation.Application.Verfuegbarkeit;

/// <summary>
/// Gemeinsame Regeln für Abwesenheiten und Einsatzzeiten (ADR 0017): Eine Person verwaltet ihre eigenen für alle
/// oder gewählte Organisationen. Die Verwaltung einer Organisation sieht alle, die dort gelten, und ändert nur
/// solche, die ausschliesslich dort gelten; neue erfasst sie immer nur für die eigene Organisation.
/// </summary>
public sealed class VerfuegbarkeitDienst(IVerfuegbarkeitSpeicher speicher, IMitgliederVerzeichnis verzeichnis, IMandantKontext mandant, TimeProvider zeit)
{
    public DateTimeOffset Jetzt => zeit.GetUtcNow();

    public MandantId Mandant => mandant.MandantId;

    public static bool Aenderbar(Guid akteur, Guid kontoId, IReadOnlyList<Guid> mandanten, MandantId hier, bool verwaltung) =>
        akteur == kontoId ? !verwaltung || (mandanten.Count == 1 && mandanten[0] == hier.Wert) : verwaltung && mandanten.Count == 1 && mandanten[0] == hier.Wert;

    /// <summary>Organisationen für eine neue oder geänderte Angabe prüfen bzw. festlegen.</summary>
    public async Task<Result<IReadOnlyList<Guid>>> MandantenAsync(Guid akteur, Guid kontoId, bool verwaltung, IReadOnlyList<Guid>? gewuenscht, CancellationToken ct)
    {
        if (verwaltung || akteur != kontoId)
        {
            return Result.Erfolg<IReadOnlyList<Guid>>([Mandant.Wert]);
        }

        var wahl = gewuenscht?.Distinct().ToList() ?? [];
        if (wahl.Count == 0)
        {
            return Result.Erfolg<IReadOnlyList<Guid>>([]);
        }

        var eigene = await verzeichnis.MandantenAsync(kontoId, ct);
        return wahl.All(eigene.Contains)
            ? Result.Erfolg<IReadOnlyList<Guid>>(wahl)
            : Fehler.Validierung("verfuegbarkeit.organisation_ungueltig", "Nur eigene Organisationen wählen.");
    }

    /// <summary>Ziel der Verwaltung: aktive oder deaktivierte Person dieser Organisation.</summary>
    public async Task<Result> PersonPruefenAsync(Guid kontoId, CancellationToken ct) =>
        (await verzeichnis.ImMandantAsync(ct)).Any(m => m.KontoId == kontoId && m.Status != MitgliedStatus.Eingeladen)
            ? Result.Erfolg()
            : Fehler.NichtGefunden("mitglied.nicht_gefunden", "Die Person gehört nicht zur Organisation.");

    public EinsatzfaehigkeitDto Stand(Guid kontoId, IReadOnlyCollection<Abwesenheit> abwesenheiten, IReadOnlyCollection<Einsatzzeitregel> regeln)
    {
        var eigeneAbw = abwesenheiten.Where(a => a.KontoId == kontoId).ToList();
        var eigeneRegeln = regeln.Where(r => r.KontoId == kontoId).ToList();
        var grund = Einsatzfaehigkeit.Pruefen(Mandant, Jetzt, eigeneAbw, eigeneRegeln);
        return grund is null
            ? new(kontoId, true, null, null)
            : new(kontoId, false, grund.Value.Text(), Einsatzfaehigkeit.Bis(Mandant, Jetzt, eigeneAbw, eigeneRegeln));
    }

    public IVerfuegbarkeitSpeicher Speicher => speicher;
}

/// <summary>Eigene Verfügbarkeit (KO-06, EI-19, EI-38).</summary>
public sealed record MeineVerfuegbarkeitAbfrage(Guid Akteur);

public sealed class MeineVerfuegbarkeitAbfrageHandler(VerfuegbarkeitDienst dienst) : IHandler<MeineVerfuegbarkeitAbfrage, MeineVerfuegbarkeitDto>
{
    public async Task<Result<MeineVerfuegbarkeitDto>> Handle(MeineVerfuegbarkeitAbfrage anfrage, CancellationToken ct)
    {
        var abwesenheiten = await dienst.Speicher.AbwesenheitenAsync([anfrage.Akteur], dienst.Jetzt, ct);
        var regeln = await dienst.Speicher.RegelnAsync([anfrage.Akteur], ct);
        return new MeineVerfuegbarkeitDto(
            dienst.Stand(anfrage.Akteur, abwesenheiten, regeln),
            [.. abwesenheiten.OrderBy(a => a.Von).Select(a => a.AlsDto(aenderbar: true))],
            [.. regeln.Select(r => r.AlsDto(aenderbar: true))]);
    }
}

/// <summary>Verfügbarkeit aller Personen dieser Organisation (EI-20, EI-21, EI-39).</summary>
public sealed record VerfuegbarkeitAbfrage(Guid Akteur);

public sealed class VerfuegbarkeitAbfrageHandler(VerfuegbarkeitDienst dienst, IMitgliederVerzeichnis verzeichnis) : IHandler<VerfuegbarkeitAbfrage, VerfuegbarkeitDto>
{
    public async Task<Result<VerfuegbarkeitDto>> Handle(VerfuegbarkeitAbfrage anfrage, CancellationToken ct)
    {
        var personen = (await verzeichnis.ImMandantAsync(ct)).Where(m => m.Status != MitgliedStatus.Eingeladen).Select(m => m.KontoId).ToList();
        var abwesenheiten = (await dienst.Speicher.AbwesenheitenAsync(personen, dienst.Jetzt, ct)).Where(a => a.GiltIn(dienst.Mandant)).ToList();
        var regeln = (await dienst.Speicher.RegelnAsync(personen, ct)).Where(r => r.GiltIn(dienst.Mandant)).ToList();
        return new VerfuegbarkeitDto(
            [.. personen.Select(p => dienst.Stand(p, abwesenheiten, regeln))],
            [.. abwesenheiten.OrderBy(a => a.Von).Select(a => a.AlsDto(VerfuegbarkeitDienst.Aenderbar(anfrage.Akteur, a.KontoId, a.Mandanten, dienst.Mandant, verwaltung: true), Sicht(anfrage.Akteur, a.KontoId)))],
            [.. regeln.Select(r => r.AlsDto(VerfuegbarkeitDienst.Aenderbar(anfrage.Akteur, r.KontoId, r.Mandanten, dienst.Mandant, verwaltung: true), Sicht(anfrage.Akteur, r.KontoId)))]);

        Guid? Sicht(Guid akteur, Guid kontoId) => akteur == kontoId ? null : dienst.Mandant.Wert;
    }
}

/// <summary>
/// Abwesenheit erfassen (<see cref="Id"/> leer) oder ändern: eigene (<see cref="Verwaltung"/> false) oder als
/// Verwaltung mit dem Recht «Abwesenheiten verwalten» für <see cref="KontoId"/> (EI-19, EI-20).
/// </summary>
public sealed record AbwesenheitSpeichernBefehl(Guid Akteur, Guid KontoId, bool Verwaltung, Guid? Id, AbwesenheitSpeichernAnfrage Daten);

public sealed class AbwesenheitSpeichernHandler(VerfuegbarkeitDienst dienst, IApplikationslog log) : IHandler<AbwesenheitSpeichernBefehl, AbwesenheitDto>
{
    public async Task<Result<AbwesenheitDto>> Handle(AbwesenheitSpeichernBefehl anfrage, CancellationToken ct)
    {
        if (anfrage.Verwaltung && await dienst.PersonPruefenAsync(anfrage.KontoId, ct) is { IstErfolg: false } person)
        {
            return person.Fehler;
        }

        var art = Abbildung.AbwesenheitArtLesen(anfrage.Daten.Art);
        if (!art.IstErfolg)
        {
            return art.Fehler;
        }

        Abwesenheit? vorhanden = null;
        IReadOnlyList<Guid>? bisherige = null;
        if (anfrage.Id is { } id)
        {
            vorhanden = await dienst.Speicher.AbwesenheitAsync(id, ct);
            if (vorhanden is null || vorhanden.KontoId != anfrage.KontoId || (anfrage.Verwaltung && !vorhanden.GiltIn(dienst.Mandant)))
            {
                return Fehler.NichtGefunden("abwesenheit.nicht_gefunden", "Die Abwesenheit gibt es nicht.");
            }

            if (!VerfuegbarkeitDienst.Aenderbar(anfrage.Akteur, vorhanden.KontoId, vorhanden.Mandanten, dienst.Mandant, anfrage.Verwaltung))
            {
                return Fehler.Verboten("verfuegbarkeit.andere_organisation", "Gilt auch in anderen Organisationen; nur die Person selbst kann sie ändern.");
            }

            bisherige = vorhanden.Mandanten;
        }

        var mandanten = anfrage.Verwaltung && bisherige is not null
            ? Result.Erfolg(bisherige)
            : await dienst.MandantenAsync(anfrage.Akteur, anfrage.KontoId, anfrage.Verwaltung, anfrage.Daten.Mandanten, ct);
        if (!mandanten.IstErfolg)
        {
            return mandanten.Fehler;
        }

        Abwesenheit abwesenheit;
        if (vorhanden is not null)
        {
            var geaendert = vorhanden.Aendern(art.Wert, anfrage.Daten.Von, anfrage.Daten.Bis, anfrage.Daten.Bemerkung, mandanten.Wert);
            if (!geaendert.IstErfolg)
            {
                return geaendert.Fehler;
            }

            abwesenheit = vorhanden;
        }
        else
        {
            var neu = Abwesenheit.Erfassen(anfrage.KontoId, anfrage.Akteur, art.Wert, anfrage.Daten.Von, anfrage.Daten.Bis, anfrage.Daten.Bemerkung, mandanten.Wert, dienst.Jetzt);
            if (!neu.IstErfolg)
            {
                return neu.Fehler;
            }

            abwesenheit = neu.Wert;
            dienst.Speicher.Hinzufuegen(abwesenheit);
        }

        await dienst.Speicher.SpeichernAsync(ct);
        if (anfrage.Verwaltung)
        {
            await log.SchreibenAsync(Logstufe.Info, "abwesenheiten", $"Abwesenheit einer Person {(anfrage.Id is null ? "erfasst" : "geändert")}", anfrage.Akteur, ct);
        }

        return abwesenheit.AlsDto(aenderbar: true);
    }
}

/// <summary>Abwesenheit beenden (jetzt) bzw. eine künftige löschen (EI-19, EI-20).</summary>
public sealed record AbwesenheitBeendenBefehl(Guid Akteur, Guid KontoId, bool Verwaltung, Guid Id);

public sealed class AbwesenheitBeendenHandler(VerfuegbarkeitDienst dienst) : IHandler<AbwesenheitBeendenBefehl, Erledigt>
{
    public async Task<Result<Erledigt>> Handle(AbwesenheitBeendenBefehl anfrage, CancellationToken ct)
    {
        var abwesenheit = await dienst.Speicher.AbwesenheitAsync(anfrage.Id, ct);
        if (abwesenheit is null || abwesenheit.KontoId != anfrage.KontoId || (anfrage.Verwaltung && !abwesenheit.GiltIn(dienst.Mandant)))
        {
            return Fehler.NichtGefunden("abwesenheit.nicht_gefunden", "Die Abwesenheit gibt es nicht.");
        }

        if (!VerfuegbarkeitDienst.Aenderbar(anfrage.Akteur, abwesenheit.KontoId, abwesenheit.Mandanten, dienst.Mandant, anfrage.Verwaltung))
        {
            return Fehler.Verboten("verfuegbarkeit.andere_organisation", "Gilt auch in anderen Organisationen; nur die Person selbst kann sie ändern.");
        }

        if (abwesenheit.Von >= dienst.Jetzt)
        {
            dienst.Speicher.Entfernen(abwesenheit);
        }
        else
        {
            abwesenheit.Beenden(dienst.Jetzt);
        }

        await dienst.Speicher.SpeichernAsync(ct);
        return Erledigt.Wert;
    }
}

/// <summary>Regel erfassen (<see cref="Id"/> leer) oder ändern (EI-38, EI-39); höchstens 20 je Person.</summary>
public sealed record RegelSpeichernBefehl(Guid Akteur, Guid KontoId, bool Verwaltung, Guid? Id, RegelSpeichernAnfrage Daten);

public sealed class RegelSpeichernHandler(VerfuegbarkeitDienst dienst, IApplikationslog log) : IHandler<RegelSpeichernBefehl, RegelDto>
{
    public async Task<Result<RegelDto>> Handle(RegelSpeichernBefehl anfrage, CancellationToken ct)
    {
        if (anfrage.Verwaltung && await dienst.PersonPruefenAsync(anfrage.KontoId, ct) is { IstErfolg: false } person)
        {
            return person.Fehler;
        }

        var daten = anfrage.Daten;
        var art = Abbildung.RegelArtLesen(daten.Art);
        var von = Abbildung.ZeitLesen(daten.Von);
        var bis = Abbildung.ZeitLesen(daten.Bis);
        if (!art.IstErfolg || !von.IstErfolg || !bis.IstErfolg)
        {
            return art.Fehler ?? von.Fehler ?? bis.Fehler!;
        }

        var bestehende = await dienst.Speicher.RegelnAsync([anfrage.KontoId], ct);
        Einsatzzeitregel? vorhanden = null;
        if (anfrage.Id is { } id)
        {
            vorhanden = bestehende.FirstOrDefault(r => r.Id == id);
            if (vorhanden is null || (anfrage.Verwaltung && !vorhanden.GiltIn(dienst.Mandant)))
            {
                return Fehler.NichtGefunden("regel.nicht_gefunden", "Die Regel gibt es nicht.");
            }

            if (!VerfuegbarkeitDienst.Aenderbar(anfrage.Akteur, vorhanden.KontoId, vorhanden.Mandanten, dienst.Mandant, anfrage.Verwaltung))
            {
                return Fehler.Verboten("verfuegbarkeit.andere_organisation", "Gilt auch in anderen Organisationen; nur die Person selbst kann sie ändern.");
            }
        }
        else if (bestehende.Count >= Einsatzzeitregel.MaxJePerson)
        {
            return Fehler.Validierung("regel.zu_viele", $"Höchstens {Einsatzzeitregel.MaxJePerson} Regeln je Person.");
        }

        var mandanten = anfrage.Verwaltung && vorhanden is not null
            ? Result.Erfolg(vorhanden.Mandanten)
            : await dienst.MandantenAsync(anfrage.Akteur, anfrage.KontoId, anfrage.Verwaltung, daten.Mandanten, ct);
        if (!mandanten.IstErfolg)
        {
            return mandanten.Fehler;
        }

        Einsatzzeitregel regel;
        if (vorhanden is not null)
        {
            var geaendert = vorhanden.Aendern(art.Wert, (Wochentage)daten.Tage, von.Wert, bis.Wert, daten.Bemerkung, [.. mandanten.Wert]);
            if (!geaendert.IstErfolg)
            {
                return geaendert.Fehler;
            }

            regel = vorhanden;
        }
        else
        {
            var neu = Einsatzzeitregel.Erfassen(anfrage.KontoId, art.Wert, (Wochentage)daten.Tage, von.Wert, bis.Wert, daten.Bemerkung, mandanten.Wert);
            if (!neu.IstErfolg)
            {
                return neu.Fehler;
            }

            regel = neu.Wert;
            dienst.Speicher.Hinzufuegen(regel);
        }

        await dienst.Speicher.SpeichernAsync(ct);
        if (anfrage.Verwaltung)
        {
            await log.SchreibenAsync(Logstufe.Info, "abwesenheiten", $"Einsatzzeit-Regel einer Person {(anfrage.Id is null ? "erfasst" : "geändert")}", anfrage.Akteur, ct);
        }

        return regel.AlsDto(aenderbar: true);
    }
}

/// <summary>Regel entfernen (EI-38, EI-39).</summary>
public sealed record RegelEntfernenBefehl(Guid Akteur, Guid KontoId, bool Verwaltung, Guid Id);

public sealed class RegelEntfernenHandler(VerfuegbarkeitDienst dienst) : IHandler<RegelEntfernenBefehl, Erledigt>
{
    public async Task<Result<Erledigt>> Handle(RegelEntfernenBefehl anfrage, CancellationToken ct)
    {
        var regel = await dienst.Speicher.RegelAsync(anfrage.Id, ct);
        if (regel is null || regel.KontoId != anfrage.KontoId || (anfrage.Verwaltung && !regel.GiltIn(dienst.Mandant)))
        {
            return Fehler.NichtGefunden("regel.nicht_gefunden", "Die Regel gibt es nicht.");
        }

        if (!VerfuegbarkeitDienst.Aenderbar(anfrage.Akteur, regel.KontoId, regel.Mandanten, dienst.Mandant, anfrage.Verwaltung))
        {
            return Fehler.Verboten("verfuegbarkeit.andere_organisation", "Gilt auch in anderen Organisationen; nur die Person selbst kann sie ändern.");
        }

        dienst.Speicher.Entfernen(regel);
        await dienst.Speicher.SpeichernAsync(ct);
        return Erledigt.Wert;
    }
}

/// <summary>Stand der Einsatzfähigkeit für andere Module.</summary>
public sealed class VerfuegbarkeitVerzeichnis(VerfuegbarkeitDienst dienst) : IVerfuegbarkeitVerzeichnis
{
    public async Task<IReadOnlyList<EinsatzfaehigkeitDto>> StaendeAsync(IReadOnlyCollection<Guid> konten, CancellationToken ct)
    {
        if (konten.Count == 0)
        {
            return [];
        }

        var abwesenheiten = await dienst.Speicher.AbwesenheitenAsync(konten, dienst.Jetzt, ct);
        var regeln = await dienst.Speicher.RegelnAsync(konten, ct);
        return [.. konten.Select(k => dienst.Stand(k, abwesenheiten, regeln))];
    }
}
