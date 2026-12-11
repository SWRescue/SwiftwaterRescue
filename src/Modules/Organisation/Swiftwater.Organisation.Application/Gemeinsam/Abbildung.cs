using Swiftwater.Organisation.Contracts;
using Swiftwater.Organisation.Domain.Ausbildung;
using Swiftwater.Organisation.Domain.Gruppen;
using Swiftwater.Organisation.Domain.Verfuegbarkeit;
using Swiftwater.SharedKernel;

namespace Swiftwater.Organisation.Application.Gemeinsam;

/// <summary>Abbildung zwischen Domäne und Contracts, inklusive der Texte für Aufzählungen.</summary>
public static class Abbildung
{
    public static GruppeDto AlsDto(this Einsatzgruppe g) => new(g.Id, g.Name, g.Farbe, g.FarbeBeimNamen, g.Aktiv, g.Mitglieder);

    // sicht: Mandant der Verwaltung; andere Organisationen der Person bleiben verborgen (ADR 0017).
    public static AbwesenheitDto AlsDto(this Abwesenheit a, bool aenderbar, Guid? sicht = null) =>
        new(a.Id, a.KontoId, a.Art == AbwesenheitArt.Ausgesetzt ? "ausgesetzt" : "abwesend", a.Von, a.Bis, a.Bemerkung, Sicht(a.Mandanten, sicht), aenderbar);

    // sicht: Mandant der Verwaltung; andere Organisationen der Person bleiben verborgen (ADR 0017).
    public static RegelDto AlsDto(this Einsatzzeitregel r, bool aenderbar, Guid? sicht = null) =>
        new(r.Id, r.KontoId, r.Art == RegelArt.Einsatzzeit ? "einsatzzeit" : "ausgesetzt", (int)r.Tage, Zeit(r.Von), Zeit(r.Bis), r.Bemerkung, Sicht(r.Mandanten, sicht), aenderbar);

    /// <summary>Leer (= alle) bleibt leer, sonst nur der eigene Mandant.</summary>
    private static IReadOnlyList<Guid> Sicht(IReadOnlyList<Guid> mandanten, Guid? sicht) =>
        sicht is null || mandanten.Count == 0 ? mandanten : [sicht.Value];

    public static FaehigkeitDto AlsDto(this Faehigkeit f, int anzahl) => new(
        f.Id,
        f.Name,
        f.Kategorie,
        f.Beschreibung,
        f.Reihenfolge,
        f.GueltigkeitArt switch { GueltigkeitArt.Monate => "monate", GueltigkeitArt.Jahresende => "jahresende", _ => "unbegrenzt" },
        f.GueltigkeitWert,
        f.VorwarnungTage,
        f.GiltFuerGruppen,
        f.Pflicht switch { PflichtArt.Alle => "alle", PflichtArt.Gruppen => "gruppen", _ => "nein" },
        f.PflichtGruppen,
        f.SelbstErfassbar,
        f.Aktiv,
        anzahl);

    public static AusbildungDto AlsDto(this Ausbildungseintrag e) => new(e.Id, e.KontoId, e.FaehigkeitId, e.Datum, e.Bemerkung, e.SelbstErfasst, e.ErfasstAm);

    public static string Text(this StandArt stand) => stand switch
    {
        StandArt.Gueltig => "gueltig",
        StandArt.LaeuftBaldAb => "laeuft_bald_ab",
        StandArt.Abgelaufen => "abgelaufen",
        StandArt.Fehlt => "fehlt",
        _ => "nicht_erfasst",
    };

    public static string Text(this NichtEinsatzfaehigGrund grund) => grund switch
    {
        NichtEinsatzfaehigGrund.Abwesend => "abwesend",
        NichtEinsatzfaehigGrund.Ausgesetzt => "ausgesetzt",
        NichtEinsatzfaehigGrund.RegelAusgesetzt => "regel_ausgesetzt",
        _ => "ausserhalb_einsatzzeit",
    };

    public static Result<AbwesenheitArt> AbwesenheitArtLesen(string? text) => text switch
    {
        "abwesend" => AbwesenheitArt.Abwesend,
        "ausgesetzt" => AbwesenheitArt.Ausgesetzt,
        _ => Fehler.Validierung("abwesenheit.art_ungueltig", "Art «abwesend» oder «ausgesetzt»."),
    };

    public static Result<RegelArt> RegelArtLesen(string? text) => text switch
    {
        "ausgesetzt" => RegelArt.Ausgesetzt,
        "einsatzzeit" => RegelArt.Einsatzzeit,
        _ => Fehler.Validierung("regel.art_ungueltig", "Art «ausgesetzt» oder «einsatzzeit»."),
    };

    public static Result<TimeOnly?> ZeitLesen(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return Result.Erfolg<TimeOnly?>(null);
        }

        return TimeOnly.TryParseExact(text, "HH:mm", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var zeit)
            ? Result.Erfolg<TimeOnly?>(zeit)
            : Fehler.Validierung("regel.zeit_ungueltig", "Uhrzeit als HH:mm.");
    }

    public static Result<FaehigkeitDaten> FaehigkeitLesen(FaehigkeitSpeichernAnfrage a)
    {
        ArgumentNullException.ThrowIfNull(a);
        GueltigkeitArt? gueltigkeit = a.Gueltigkeit switch
        {
            "unbegrenzt" => GueltigkeitArt.Unbegrenzt,
            "monate" => GueltigkeitArt.Monate,
            "jahresende" => GueltigkeitArt.Jahresende,
            _ => null,
        };
        PflichtArt? pflicht = a.Pflicht switch
        {
            "nein" => PflichtArt.Nein,
            "alle" => PflichtArt.Alle,
            "gruppen" => PflichtArt.Gruppen,
            _ => null,
        };
        if (gueltigkeit is null || pflicht is null)
        {
            return Fehler.Validierung("faehigkeit.art_ungueltig", "Unbekannte Gültigkeit oder Pflicht.");
        }

        return new FaehigkeitDaten(
            a.Name, a.Kategorie, a.Beschreibung, a.Reihenfolge, gueltigkeit.Value, a.GueltigkeitWert, a.VorwarnungTage, a.GiltFuerGruppen, pflicht.Value, a.PflichtGruppen, a.SelbstErfassbar);
    }

    private static string? Zeit(TimeOnly? zeit) => zeit?.ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture);
}
