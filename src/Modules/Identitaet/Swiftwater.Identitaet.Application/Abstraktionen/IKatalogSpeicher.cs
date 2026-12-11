using Swiftwater.Identitaet.Domain.Einmaltokens;
using Swiftwater.Identitaet.Domain.Konten;
using Swiftwater.Identitaet.Domain.Mitgliedschaften;
using Swiftwater.Identitaet.Domain.Richtlinien;
using Swiftwater.Identitaet.Domain.Sitzungen;
using Swiftwater.SharedKernel;

namespace Swiftwater.Identitaet.Application.Abstraktionen;

/// <summary>Daten des Moduls in der gemeinsamen Datenbank: Konten, Sitzungen, Mitgliedschaften, Richtlinien.</summary>
public interface IKatalogSpeicher
{
    Task<Konto?> KontoAsync(KontoId id, CancellationToken ct);

    Task<IReadOnlyList<Konto>> KontenAsync(IReadOnlyCollection<KontoId> ids, CancellationToken ct);

    /// <summary>Sucht zuerst nach Anmeldename, dann nach E-Mail (ohne Gross-/Kleinschreibung).</summary>
    Task<Konto?> KontoNachAnmeldenameOderEmailAsync(string eingabe, CancellationToken ct);

    Task<bool> AnmeldenameVergebenAsync(string anmeldename, CancellationToken ct);

    Task<bool> EmailVergebenAsync(string email, CancellationToken ct);

    Task<bool> PlattformAdministratorVorhandenAsync(CancellationToken ct);

    void Hinzufuegen(Konto konto);

    /// <summary>Konto löschen, samt Sitzungen, Mitgliedschaften und Einmaltokens (BE-07).</summary>
    void Entfernen(Konto konto);

    Task<Sitzung?> SitzungAsync(Guid id, CancellationToken ct);

    /// <summary>Sitzung mit diesem aktuellen oder eben ersetzten Erneuerungstoken.</summary>
    Task<Sitzung?> SitzungNachTokenAsync(byte[] hash, CancellationToken ct);

    Task<IReadOnlyList<Sitzung>> OffeneSitzungenAsync(KontoId kontoId, CancellationToken ct);

    /// <summary>Offene Sitzungen mehrerer Konten (Übersicht «Versionen», VS-07).</summary>
    Task<IReadOnlyList<Sitzung>> OffeneSitzungenAsync(IReadOnlyCollection<KontoId> konten, CancellationToken ct);

    void Hinzufuegen(Sitzung sitzung);

    Task<IReadOnlyList<Mitgliedschaft>> MitgliedschaftenAsync(KontoId kontoId, CancellationToken ct);

    Task<IReadOnlyList<Mitgliedschaft>> MitgliedschaftenImMandantAsync(MandantId mandantId, CancellationToken ct);

    Task<Mitgliedschaft?> MitgliedschaftAsync(KontoId kontoId, MandantId mandantId, CancellationToken ct);

    void Hinzufuegen(Mitgliedschaft mitgliedschaft);

    void Entfernen(Mitgliedschaft mitgliedschaft);

    /// <summary>Richtlinie des Mandanten, sonst null (dann gilt der Standard).</summary>
    Task<MandantRichtlinie?> RichtlinieAsync(MandantId mandantId, CancellationToken ct);

    Task<IReadOnlyList<MandantRichtlinie>> RichtlinienAsync(IReadOnlyCollection<MandantId> mandanten, CancellationToken ct);

    void Hinzufuegen(MandantRichtlinie richtlinie);

    Task<Einmaltoken?> EinmaltokenAsync(byte[] hash, CancellationToken ct);

    Task<Einmaltoken?> NeuestesEinmaltokenAsync(KontoId kontoId, EinmaltokenZweck zweck, CancellationToken ct);

    void Hinzufuegen(Einmaltoken token);

    Task SpeichernAsync(CancellationToken ct);
}
