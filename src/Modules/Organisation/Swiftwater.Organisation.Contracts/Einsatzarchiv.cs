using Swiftwater.SharedKernel;

namespace Swiftwater.Organisation.Contracts;

/// <summary>Teile des Einsatzarchivs aus dem Einsatzmodul (LO-22): Angaben, Bezeichnungen fürs anonyme Archiv und Dokumente.</summary>
/// <param name="Typ">Name des Einsatztyps.</param>
/// <param name="Meldung">Meldung, im anonymen Archiv mit Bezeichnungen statt Namen.</param>
/// <param name="Alarmzeit">Alarm.</param>
/// <param name="Beendet">Einsatzende.</param>
/// <param name="Anonymisiert">Eine Stufe der Anonymisierung ausser «Aufzeichnung» ist erledigt; der aktuelle Stand ist dann immer anonym.</param>
/// <param name="Personen">Konto → Bezeichnung («Einsatzkraft n») für die Tabellen im anonymen Archiv.</param>
/// <param name="Namen">Name → Bezeichnung für Texte im anonymen Archiv (Personen und Rettlinge), längere zuerst.</param>
/// <param name="Dokumente">Einsatzlog und Nachrichten als PDF und CSV, After Action Review als PDF (Pfade im ZIP).</param>
public sealed record Einsatzarchivteile(
    string Typ,
    string Meldung,
    DateTimeOffset Alarmzeit,
    DateTimeOffset? Beendet,
    bool Anonymisiert,
    IReadOnlyDictionary<Guid, string> Personen,
    IReadOnlyList<KeyValuePair<string, string>> Namen,
    IReadOnlyList<Exportdatei> Dokumente);

/// <summary>Angaben für die Auswahl vor dem Export des Einsatzarchivs (LO-22).</summary>
/// <param name="Anonymisiert">Der aktuelle Stand ist anonymisiert und wird nur anonym exportiert.</param>
/// <param name="Sicherung">Zeitpunkt der Sicherung vor dem Anonymisieren, sonst leer.</param>
public sealed record EinsatzarchivInfoDto(bool Anonymisiert, DateTimeOffset? Sicherung);

/// <summary>Liefert die Teile des Einsatzarchivs; umgesetzt im Einsatzmodul.</summary>
public interface IEinsatzarchivquelle
{
    /// <summary>Teile eines beendeten Einsatzes; <c>archiv.nicht_beendet</c> bei laufendem Einsatz.</summary>
    /// <param name="einsatzId">Der Einsatz.</param>
    /// <param name="anonym">Log, Nachrichten und Review mit Bezeichnungen statt Namen.</param>
    /// <param name="sprache">Sprache der Dokumente.</param>
    /// <param name="ct">Abbruch.</param>
    Task<Result<Einsatzarchivteile>> TeileAsync(Guid einsatzId, bool anonym, string sprache, CancellationToken ct);
}
