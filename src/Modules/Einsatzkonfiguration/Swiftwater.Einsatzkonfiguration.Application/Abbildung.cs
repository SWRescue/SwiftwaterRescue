using Swiftwater.Einsatzkonfiguration.Contracts;
using Swiftwater.Einsatzkonfiguration.Domain;
using Swiftwater.SharedKernel;

namespace Swiftwater.Einsatzkonfiguration.Application;

/// <summary>Abbildung zwischen Domäne und Contracts; Aufzählungen als Text.</summary>
public static class Abbildung
{
    public static EinsatztypDto AlsDto(this Einsatztyp t, string standardTon, IReadOnlySet<Guid>? rollen = null) => new(
        t.Id,
        t.Name,
        t.Farbe,
        t.Kategorie.ToString(),
        t.Alarmstufe.ToString(),
        t.StufeNachrichten?.ToString(),
        t.StufeEnde?.ToString(),
        t.WirksameStufeNachrichten.ToString(),
        t.WirksameStufeEnde.ToString(),
        t.UebungsmodusKritisch,
        t.Aufzeichnung,
        t.Helikopter,
        t.Einzelpersonen,
        t.FuerAlleSichtbar,
        t.Planungen,
        t.Bezug.ToString(),
        t.Ton,
        t.Ton ?? standardTon,
        t.FunktionenAus,
        t.GruppenAus,
        t.GruppenVorauswahl,
        // Gelöschte Benutzerrollen fallen weg (die Rolle liegt im Modul Identität).
        rollen is null ? t.Startrollen : [.. t.Startrollen.Where(rollen.Contains)],
        t.Reihenfolge,
        t.Aktiv);

    public static EinrueckoptionDto AlsDto(this Einrueckoption o) =>
        new(o.Id, o.Code, o.Name, o.Kategorie.ToString(), o.StandortTeilen, o.Leitungsrechte, o.Zaehlt, o.Aktiv);

    public static SpezialrolleDto AlsDto(this Spezialrolle r) =>
        new(r.Id, r.Name, r.Farbe, r.Kategorie.ToString(), r.Leitung, r.Posten, r.NachrichtenSenden, r.FunkSenden, r.Aktiv);

    public static VorlageExterneDto AlsDto(this VorlageExterne v) =>
        new(v.Id, v.Name, v.Beschreibung, v.SpezialrolleId, v.Kuerzel, v.Farbe, v.Breite, v.Laenge, v.Aktiv);

    public static EinsatzeinstellungenDto AlsDto(this Einsatzeinstellungen e) => new(e.StandardTon, e.NachrichtenOhneRolle, e.AlleNachrichtenLesen);

    /// <summary>Aufzählung aus Text, nur mit Namen (keine Zahlen).</summary>
    public static Result<T> Lesen<T>(string? wert, string feld)
        where T : struct, Enum =>
        wert is not null && !wert.Any(char.IsDigit) && Enum.TryParse<T>(wert, ignoreCase: true, out var ergebnis) && Enum.IsDefined(ergebnis)
            ? ergebnis
            : Fehler.Validierung("einsatzkonfiguration.wert_ungueltig", $"Unbekannter Wert für {feld}.");

    public static Result<T?> LesenOptional<T>(string? wert, string feld)
        where T : struct, Enum
    {
        if (string.IsNullOrWhiteSpace(wert))
        {
            return Result.Erfolg<T?>(null);
        }

        var ergebnis = Lesen<T>(wert, feld);
        return ergebnis.IstErfolg ? Result.Erfolg<T?>(ergebnis.Wert) : ergebnis.Fehler;
    }
}
