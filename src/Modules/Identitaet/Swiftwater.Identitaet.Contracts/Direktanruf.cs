namespace Swiftwater.Identitaet.Contracts;

/// <summary>Einstellung «Direktanruf» der Organisation (EK-10).</summary>
/// <param name="Anzeigen">Nummer bei den Einsatzkräften anzeigen.</param>
/// <param name="Anrufen">Knopf «Anrufen» (öffnet die Telefon-App).</param>
/// <param name="Selbst">Jede Person pflegt ihre Nummer im Profil; sonst nur die Benutzerverwaltung.</param>
/// <param name="NurLeitung">Nummern nur für die Einsatzleitung statt für alle Teilnehmenden.</param>
public sealed record DirektanrufDto(bool Anzeigen, bool Anrufen, bool Selbst, bool NurLeitung);

/// <summary>Eigene Telefonnummer in der Organisation.</summary>
/// <param name="Telefon">Nummer oder leer.</param>
/// <param name="Selbst">Darf die Person sie selbst ändern.</param>
public sealed record TelefonDto(string? Telefon, bool Selbst);

/// <summary>Telefonnummer setzen; leer = entfernen.</summary>
/// <param name="Telefon">Nummer.</param>
public sealed record TelefonAnfrage(string? Telefon);

/// <summary>Direktanruf für andere Module (Einsatz-Lage).</summary>
public interface IDirektanruf
{
    /// <summary>Einstellung des aktuellen Mandanten.</summary>
    Task<DirektanrufDto> RegelAsync(CancellationToken ct);

    /// <summary>Hinterlegte Nummern der Personen des aktuellen Mandanten.</summary>
    Task<IReadOnlyDictionary<Guid, string>> NummernAsync(CancellationToken ct);
}
