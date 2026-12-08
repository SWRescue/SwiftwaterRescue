namespace Swiftwater.Einsaetze.Contracts;

/// <summary>Einsatzdaten für andere Module, z. B. beim Deaktivieren und Löschen von Personen (BE-06, BE-07).</summary>
public interface IEinsatzVerzeichnis
{
    /// <summary>Kommt das Konto im laufenden Mandanten in Einsatzdaten vor (Teilnahme, Start, Nachricht, Log)?</summary>
    Task<bool> KommtVorAsync(Guid kontoId, CancellationToken ct);

    /// <summary>Trägt das Konto aus laufenden Einsätzen des Mandanten aus (BE-06).</summary>
    Task AustragenAsync(Guid kontoId, CancellationToken ct);

    /// <summary>Laufende und im letzten Jahr beendete Einsätze, neuste zuerst («Aus Einsatz übernehmen», KZ-10).</summary>
    Task<IReadOnlyList<EinsatzEintragDto>> LetzteAsync(int anzahl, CancellationToken ct);
}

/// <summary>Einsatz in einer Auswahlliste.</summary>
/// <param name="Id">Kennung.</param>
/// <param name="Typname">Einsatztyp.</param>
/// <param name="Meldung">Meldung.</param>
/// <param name="Alarmzeit">Alarmeingang.</param>
/// <param name="Laeuft">Läuft noch.</param>
public sealed record EinsatzEintragDto(Guid Id, string Typname, string Meldung, DateTimeOffset Alarmzeit, bool Laeuft);
