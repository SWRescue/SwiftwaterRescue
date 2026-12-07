using Swiftwater.Identitaet.Domain.Konten;
using Swiftwater.Identitaet.Domain.Rollen;

namespace Swiftwater.Identitaet.Application.Abstraktionen;

/// <summary>Benutzerrollen und ihre Zuweisungen im Mandanten der laufenden Anfrage (Datenbank des Mandanten).</summary>
public interface IRollenSpeicher
{
    Task<IReadOnlyList<Benutzerrolle>> RollenAsync(CancellationToken ct);

    Task<Benutzerrolle?> RolleAsync(Guid id, CancellationToken ct);

    /// <summary>Die Rolle Systemadministrator; legt sie an, falls es sie noch nicht gibt (BE-03).</summary>
    Task<Benutzerrolle> SystemadministratorAsync(CancellationToken ct);

    Task<IReadOnlyList<Rollenzuweisung>> ZuweisungenAsync(CancellationToken ct);

    Task<IReadOnlyList<Rollenzuweisung>> ZuweisungenAsync(KontoId kontoId, CancellationToken ct);

    void Hinzufuegen(Benutzerrolle rolle);

    void Entfernen(Benutzerrolle rolle);

    void Hinzufuegen(Rollenzuweisung zuweisung);

    void Entfernen(Rollenzuweisung zuweisung);

    Task SpeichernAsync(CancellationToken ct);
}
