namespace Swiftwater.SharedKernel;

/// <summary>Stufen der Anonymisierung beendeter Einsätze in ihrer Reihenfolge (LO-07).</summary>
public static class Anonymisierungsstufen
{
    /// <summary>Log und Replay zeigen nur Bezeichnungen; die Daten bleiben, umkehrbar.</summary>
    public const string Anzeige = "anzeige";

    /// <summary>Sprachaufnahmen der Durchsagen löschen.</summary>
    public const string Sprache = "sprache";

    /// <summary>Standortverläufe ohne Konto, Standorte von Notruf und Totmann entfernen.</summary>
    public const string Replay = "replay";

    /// <summary>Log, Nachrichten, Durchsagen und Fotos ohne Konto, Namen im Text ersetzt.</summary>
    public const string Protokoll = "protokoll";

    /// <summary>Namen und Beschreibungen von Rettlingen und Externen, Bezeichnungen, Nachrichtentexte entfernen.</summary>
    public const string Freitexte = "freitexte";

    /// <summary>Teilnahmen und alle übrigen Verweise vom Konto lösen.</summary>
    public const string Teilnahmen = "teilnahmen";

    /// <summary>Fotos des Einsatzes löschen.</summary>
    public const string Fotos = "fotos";

    /// <summary>Aufzeichnung (Spuren und Zeiträume) löschen.</summary>
    public const string Aufzeichnung = "aufzeichnung";

    public static IReadOnlyList<string> Alle { get; } = [Anzeige, Sprache, Replay, Protokoll, Freitexte, Teilnahmen, Fotos, Aufzeichnung];

    /// <summary>Alle Stufen ausser «Anzeige» verändern Daten und sind nicht umkehrbar.</summary>
    public static bool IstEndgueltig(string stufe) => stufe != Anzeige;
}

/// <summary>
/// Auftrag an ein Modul, die Daten eines beendeten Einsatzes für eine Stufe zu anonymisieren (LO-07). Jedes Modul ändert
/// nur seine eigenen Tabellen; wiederholte Aufrufe dürfen nichts verschlechtern (bei einem Fehler wird die Stufe erneut
/// angewendet).
/// </summary>
/// <param name="EinsatzId">Der Einsatz.</param>
/// <param name="Stufe">Eine der <see cref="Anonymisierungsstufen"/>.</param>
/// <param name="Pseudonym">Ersatzkennung für ein Konto, gleich in allen Modulen; Pseudonyme bleiben unverändert.</param>
/// <param name="Bezeichnung">Bezeichnung für ein Konto, z. B. «Einsatzkraft 3».</param>
/// <param name="Text">Ersetzt bekannte Namen von Personen und Rettlingen in einem Text.</param>
public sealed record Anonymisierungsauftrag(
    Guid EinsatzId,
    string Stufe,
    Func<Guid, Guid> Pseudonym,
    Func<Guid, string> Bezeichnung,
    Func<string, string> Text)
{
    /// <summary>Ersatz für entfernte Freitexte.</summary>
    public const string Entfernt = "(Text entfernt)";
}

/// <summary>Anonymisiert die Daten eines Moduls zu einem Einsatz; mehrere Registrierungen, das Modul Einsaetze ruft alle auf.</summary>
public interface IEinsatzAnonymisierung
{
    Task AnonymisierenAsync(Anonymisierungsauftrag auftrag, CancellationToken ct);
}

/// <summary>Aufbewahrungsfrist bis zu einer Stufe der Anonymisierung (RC-04).</summary>
/// <param name="Typname">Einsatztyp.</param>
/// <param name="Stufe">Stufe der Anonymisierung.</param>
/// <param name="TageEinsatz">Tage nach dem Ende bei Einsätzen; <c>null</c> = nie automatisch.</param>
/// <param name="TageUebung">Tage nach dem Ende bei Übungen; <c>null</c> = nie automatisch.</param>
public sealed record Aufbewahrungsfrist(string Typname, string Stufe, int? TageEinsatz, int? TageUebung);

/// <summary>Fristen der automatischen Anonymisierung je aktivem Einsatztyp für die Datenschutzerklärung (RC-04).</summary>
public interface IAufbewahrungsfristen
{
    Task<IReadOnlyList<Aufbewahrungsfrist>> FristenAsync(CancellationToken ct);
}
