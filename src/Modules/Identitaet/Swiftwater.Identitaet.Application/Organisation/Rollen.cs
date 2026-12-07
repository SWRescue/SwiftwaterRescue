using Swiftwater.Identitaet.Application.Abstraktionen;
using Swiftwater.Identitaet.Application.Gemeinsam;
using Swiftwater.Identitaet.Contracts;
using Swiftwater.Identitaet.Domain.Konten;
using Swiftwater.Identitaet.Domain.Rollen;
using Swiftwater.SharedKernel;

namespace Swiftwater.Identitaet.Application.Organisation;

/// <summary>Benutzerrollen der Organisation; der Systemadministrator ist immer dabei.</summary>
public sealed record RollenAbfrage;

public sealed class RollenAbfrageHandler(IRollenSpeicher speicher) : IHandler<RollenAbfrage, IReadOnlyList<RolleDto>>
{
    public async Task<Result<IReadOnlyList<RolleDto>>> Handle(RollenAbfrage anfrage, CancellationToken ct)
    {
        await speicher.SystemadministratorAsync(ct);
        var rollen = await speicher.RollenAsync(ct);
        var zuweisungen = await speicher.ZuweisungenAsync(ct);
        return Result.Erfolg<IReadOnlyList<RolleDto>>(
        [
            .. rollen
                .OrderByDescending(r => r.IstSystemadministrator)
                .ThenBy(r => r.Name, StringComparer.CurrentCulture)
                .Select(r => r.AlsDto(zuweisungen.Count(z => z.RolleId == r.Id))),
        ]);
    }
}

/// <summary>Rolle anlegen (Id leer) oder ändern; nur mit Rechten, die man selbst hat (BE-04).</summary>
public sealed record RolleSpeichernBefehl(KontoId Akteur, Guid? Id, RolleSpeichernAnfrage Daten);

public sealed class RolleSpeichernHandler(IRollenSpeicher speicher, IBerechtigungen berechtigungen)
    : IHandler<RolleSpeichernBefehl, RolleDto>
{
    public async Task<Result<RolleDto>> Handle(RolleSpeichernBefehl anfrage, CancellationToken ct)
    {
        var akteur = await berechtigungen.ImMandantAsync(anfrage.Akteur.Wert, ct);
        var rechte = anfrage.Daten.Rechte ?? [];
        if (!BerechtigungenDienst.Umfasst(akteur, rechte))
        {
            return Fehler.Verboten("rolle.rechte_zu_hoch", "Rechte, die man selbst nicht hat, können nicht vergeben werden.");
        }

        Benutzerrolle rolle;
        if (anfrage.Id is { } id)
        {
            var vorhanden = await speicher.RolleAsync(id, ct);
            if (vorhanden is null)
            {
                return RolleEntfernenHandler.NichtGefunden;
            }

            if (!BerechtigungenDienst.Umfasst(akteur, vorhanden.WirksameRechte(Rechtekatalog.Schluessel)))
            {
                return Fehler.Verboten("rolle.rechte_zu_hoch", "Diese Rolle hat Rechte, die man selbst nicht hat.");
            }

            var geaendert = vorhanden.Aendern(anfrage.Daten.Name, rechte, anfrage.Daten.Vorausgewaehlt, Rechtekatalog.Schluessel);
            if (!geaendert.IstErfolg)
            {
                return geaendert.Fehler;
            }

            rolle = vorhanden;
            rolle.AufgebotSetzen(anfrage.Daten.AlleGruppenAufbieten, anfrage.Daten.AufbietbareGruppen ?? []);
        }
        else
        {
            var angelegt = Benutzerrolle.Anlegen(anfrage.Daten.Name, rechte, anfrage.Daten.Vorausgewaehlt, Rechtekatalog.Schluessel);
            if (!angelegt.IstErfolg)
            {
                return angelegt.Fehler;
            }

            rolle = angelegt.Wert;
            rolle.AufgebotSetzen(anfrage.Daten.AlleGruppenAufbieten, anfrage.Daten.AufbietbareGruppen ?? []);
            speicher.Hinzufuegen(rolle);
        }

        var andere = (await speicher.RollenAsync(ct)).Where(r => r.Id != rolle.Id);
        if (andere.Any(r => string.Equals(r.Name, rolle.Name, StringComparison.OrdinalIgnoreCase)))
        {
            return Fehler.Konflikt("rolle.name_vergeben", "Eine Rolle mit diesem Namen gibt es bereits.");
        }

        await speicher.SpeichernAsync(ct);
        var anzahl = (await speicher.ZuweisungenAsync(ct)).Count(z => z.RolleId == rolle.Id);
        return rolle.AlsDto(anzahl);
    }
}

/// <summary>Rolle entfernen; der Systemadministrator ist nicht entfernbar (BE-03).</summary>
public sealed record RolleEntfernenBefehl(KontoId Akteur, Guid Id);

public sealed class RolleEntfernenHandler(IRollenSpeicher speicher, IBerechtigungen berechtigungen)
    : IHandler<RolleEntfernenBefehl, Erledigt>
{
    public static readonly Fehler NichtGefunden = Fehler.NichtGefunden("rolle.nicht_gefunden", "Diese Rolle gibt es nicht.");

    public async Task<Result<Erledigt>> Handle(RolleEntfernenBefehl anfrage, CancellationToken ct)
    {
        var rolle = await speicher.RolleAsync(anfrage.Id, ct);
        if (rolle is null)
        {
            return NichtGefunden;
        }

        if (rolle.IstSystemadministrator)
        {
            return Fehler.Validierung("rolle.systemadministrator_fest", "Die Rolle Systemadministrator kann nicht entfernt werden.");
        }

        var akteur = await berechtigungen.ImMandantAsync(anfrage.Akteur.Wert, ct);
        if (!BerechtigungenDienst.Umfasst(akteur, rolle.Rechte))
        {
            return Fehler.Verboten("rolle.rechte_zu_hoch", "Diese Rolle hat Rechte, die man selbst nicht hat.");
        }

        foreach (var zuweisung in (await speicher.ZuweisungenAsync(ct)).Where(z => z.RolleId == rolle.Id))
        {
            speicher.Entfernen(zuweisung);
        }

        speicher.Entfernen(rolle);
        await speicher.SpeichernAsync(ct);
        return Erledigt.Wert;
    }
}

internal static class RolleAbbildung
{
    public static RolleDto AlsDto(this Benutzerrolle rolle, int anzahl) => new(
        rolle.Id,
        rolle.Name,
        [.. rolle.WirksameRechte(Rechtekatalog.Schluessel).Order(StringComparer.Ordinal)],
        rolle.IstSystemadministrator,
        rolle.Vorausgewaehlt,
        anzahl,
        rolle.AlleGruppenAufbieten,
        rolle.AufbietbareGruppen);
}
