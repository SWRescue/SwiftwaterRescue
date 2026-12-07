namespace Swiftwater.Organisation.Domain.Ausbildung;

/// <summary>Stand einer Person in einer Fähigkeit (AU-03).</summary>
public enum StandArt
{
    Gueltig = 1,
    LaeuftBaldAb = 2,
    Abgelaufen = 3,

    /// <summary>Pflicht, aber nie erfasst.</summary>
    Fehlt = 4,

    /// <summary>Keine Pflicht und nie erfasst.</summary>
    NichtErfasst = 5,
}

/// <summary>Stand mit dem massgebenden Eintrag.</summary>
/// <param name="Art">Stand.</param>
/// <param name="Datum">Datum des neusten Eintrags.</param>
/// <param name="Ablauf">Gültig bis und mit; leer = unbegrenzt oder nie erfasst.</param>
public sealed record AusbildungStand(StandArt Art, DateOnly? Datum, DateOnly? Ablauf)
{
    /// <summary>Handlungsbedarf: abgelaufen, läuft bald ab oder fehlt.</summary>
    public bool Handlungsbedarf => Art is StandArt.Abgelaufen or StandArt.LaeuftBaldAb or StandArt.Fehlt;

    public static AusbildungStand Berechnen(Faehigkeit faehigkeit, bool pflicht, IEnumerable<Ausbildungseintrag> eintraege, DateOnly heute)
    {
        ArgumentNullException.ThrowIfNull(faehigkeit);
        var neuster = eintraege.Where(e => e.FaehigkeitId == faehigkeit.Id).MaxBy(e => (e.Datum, e.ErfasstAm));
        if (neuster is null)
        {
            return new(pflicht ? StandArt.Fehlt : StandArt.NichtErfasst, null, null);
        }

        var ablauf = faehigkeit.Ablauf(neuster.Datum);
        var art = ablauf switch
        {
            null => StandArt.Gueltig,
            { } a when a < heute => StandArt.Abgelaufen,
            { } a when a < heute.AddDays(faehigkeit.VorwarnungTage) => StandArt.LaeuftBaldAb,
            _ => StandArt.Gueltig,
        };
        return new(art, neuster.Datum, ablauf);
    }
}
