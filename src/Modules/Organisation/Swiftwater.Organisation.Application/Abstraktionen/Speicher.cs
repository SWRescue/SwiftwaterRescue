using Swiftwater.Organisation.Domain.Applog;
using Swiftwater.Organisation.Domain.Ausbildung;
using Swiftwater.Organisation.Domain.Einstellungen;
using Swiftwater.Organisation.Domain.Gruppen;
using Swiftwater.Organisation.Domain.Verfuegbarkeit;

namespace Swiftwater.Organisation.Application.Abstraktionen;

/// <summary>Daten des Mandanten: Einsatzgruppen, Fähigkeiten, Ausbildungen und Einstellungen.</summary>
public interface IOrganisationSpeicher
{
    Task<IReadOnlyList<Einsatzgruppe>> GruppenAsync(CancellationToken ct);

    Task<Einsatzgruppe?> GruppeAsync(Guid id, CancellationToken ct);

    void Hinzufuegen(Einsatzgruppe gruppe);

    void Entfernen(Einsatzgruppe gruppe);

    Task<IReadOnlyList<Faehigkeit>> FaehigkeitenAsync(CancellationToken ct);

    Task<Faehigkeit?> FaehigkeitAsync(Guid id, CancellationToken ct);

    void Hinzufuegen(Faehigkeit faehigkeit);

    void Entfernen(Faehigkeit faehigkeit);

    /// <summary>Ausbildungen einer Person oder, ohne Angabe, aller Personen.</summary>
    Task<IReadOnlyList<Ausbildungseintrag>> AusbildungenAsync(Guid? kontoId, CancellationToken ct);

    Task<Ausbildungseintrag?> AusbildungAsync(Guid id, CancellationToken ct);

    void Hinzufuegen(Ausbildungseintrag eintrag);

    void Entfernen(Ausbildungseintrag eintrag);

    /// <summary>Einstellungen des Mandanten; fehlen sie, werden Standardwerte angelegt (gespeichert erst mit <see cref="SpeichernAsync"/>).</summary>
    Task<Organisationseinstellungen> EinstellungenAsync(CancellationToken ct);

    /// <summary>Angaben für Impressum und Datenschutz; fehlen sie, leer (beim Speichern angelegt).</summary>
    Task<RechtlicheAngaben> RechtlichesAsync(CancellationToken ct);

    /// <summary>Verlauf der Auszüge und Exporte, neueste zuerst (RC-09).</summary>
    Task<IReadOnlyList<Datenschutzauszug>> DatenschutzverlaufAsync(CancellationToken ct);

    /// <summary>Eintrag hinzufügen und ältere über <see cref="Datenschutzauszug.VerlaufMax"/> entfernen; speichert nicht.</summary>
    Task DatenschutzauszugHinzufuegenAsync(Datenschutzauszug eintrag, CancellationToken ct);

    /// <summary>Ob eine Sicherung des Einsatzes besteht (LO-23).</summary>
    Task<bool> EinsatzsicherungVorhandenAsync(Guid einsatzId, CancellationToken ct);

    Task<Einsatzsicherung?> EinsatzsicherungAsync(Guid einsatzId, CancellationToken ct);

    void Hinzufuegen(Einsatzsicherung sicherung);

    Task SpeichernAsync(CancellationToken ct);
}

/// <summary>Abwesenheiten und Regeln; gehören dem Konto und liegen in der gemeinsamen Datenbank.</summary>
public interface IVerfuegbarkeitSpeicher
{
    /// <summary>Abwesenheiten der Konten (ohne Angabe aller), die nach <paramref name="ab"/> enden oder offen sind.</summary>
    Task<IReadOnlyList<Abwesenheit>> AbwesenheitenAsync(IReadOnlyCollection<Guid>? konten, DateTimeOffset ab, CancellationToken ct);

    Task<Abwesenheit?> AbwesenheitAsync(Guid id, CancellationToken ct);

    void Hinzufuegen(Abwesenheit abwesenheit);

    void Entfernen(Abwesenheit abwesenheit);

    Task<IReadOnlyList<Einsatzzeitregel>> RegelnAsync(IReadOnlyCollection<Guid>? konten, CancellationToken ct);

    Task<Einsatzzeitregel?> RegelAsync(Guid id, CancellationToken ct);

    void Hinzufuegen(Einsatzzeitregel regel);

    void Entfernen(Einsatzzeitregel regel);

    /// <summary>Entfernt alle Abwesenheiten und Regeln eines Kontos (BE-07).</summary>
    Task KontoEntfernenAsync(Guid kontoId, CancellationToken ct);

    Task SpeichernAsync(CancellationToken ct);
}

/// <summary>Lesen des Applikationslogs.</summary>
public interface IApplogSpeicher
{
    /// <summary>Neuste Einträge vor der Laufnummer <paramref name="vor"/>, höchstens <paramref name="anzahl"/>.</summary>
    Task<IReadOnlyList<Logeintrag>> SeiteAsync(long? vor, int anzahl, Swiftwater.SharedKernel.Logstufe? stufe, string? suche, CancellationToken ct);
}
