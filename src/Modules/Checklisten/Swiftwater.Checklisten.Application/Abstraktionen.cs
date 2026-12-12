using Swiftwater.Checklisten.Domain;

namespace Swiftwater.Checklisten.Application;

/// <summary>Daten der Checklisten des Mandanten (Datenbank des Mandanten, Schema «checklisten»).</summary>
public interface IChecklistenSpeicher
{
    Task<IReadOnlyList<Checkliste>> ChecklistenAsync(CancellationToken ct);

    Task<Checkliste?> ChecklisteAsync(Guid id, CancellationToken ct);

    /// <summary>Ausgefüllte Listen je Vorlage (Anzahl).</summary>
    Task<IReadOnlyDictionary<Guid, int>> AusgefuelltAsync(CancellationToken ct);

    /// <summary>Listen einer Person in den genannten Einsätzen.</summary>
    Task<IReadOnlyList<Checklistenlauf>> LaeufeAsync(Guid kontoId, IReadOnlyCollection<Guid> einsatzIds, CancellationToken ct);

    /// <summary>Alle Listen eines Einsatzes (After Action Review).</summary>
    Task<IReadOnlyList<Checklistenlauf>> EinsatzlaeufeAsync(Guid einsatzId, CancellationToken ct);

    /// <summary>Periodische Fahrzeugkontrollen (ohne Einsatz, CL-07).</summary>
    Task<IReadOnlyList<Checklistenlauf>> KontrollenAsync(CancellationToken ct);

    Task<Checklistenlauf?> LaufAsync(Guid id, CancellationToken ct);

    Task<IReadOnlyList<Mangel>> MaengelAsync(IReadOnlyCollection<Guid> laufIds, CancellationToken ct);

    Task<Mangel?> MangelAsync(Guid id, CancellationToken ct);

    void Hinzufuegen<T>(T eintrag)
        where T : class;

    void Entfernen<T>(T eintrag)
        where T : class;

    Task SpeichernAsync(CancellationToken ct);
}

/// <summary>Namen der Mitglieder des Mandanten.</summary>
public interface IMitgliedernamen
{
    Task<IReadOnlyDictionary<Guid, string>> NamenAsync(CancellationToken ct);
}

internal sealed class Mitgliedernamen(Identitaet.Contracts.IMitgliederVerzeichnis verzeichnis) : IMitgliedernamen
{
    public async Task<IReadOnlyDictionary<Guid, string>> NamenAsync(CancellationToken ct) =>
        (await verzeichnis.ImMandantAsync(ct)).ToDictionary(m => m.KontoId, m => m.Name);
}
