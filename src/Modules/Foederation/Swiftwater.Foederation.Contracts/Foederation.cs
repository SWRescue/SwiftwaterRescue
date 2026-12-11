using System.Text.Json.Nodes;
using Swiftwater.SharedKernel;

namespace Swiftwater.Foederation.Contracts;

/// <summary>Eine geprüfte Anfrage eines Partners an diese Organisation.</summary>
/// <param name="PartnerId">Vereinbarung mit dem anfragenden Partner (in dieser Organisation).</param>
/// <param name="PartnerName">Name des Partners, wie hier eingetragen.</param>
/// <param name="Daten">Inhalt der Anfrage (JSON) oder null.</param>
public sealed record Partneranfrage(Guid PartnerId, string PartnerName, JsonNode? Daten);

/// <summary>
/// Route, die Partner aufrufen dürfen (z. B. «hello»). Fachmodule setzen sie um; die Föderation prüft vorher
/// Vereinbarung, Signatur, Zeitfenster und Einmalwert (PO-02, PO-13) und setzt den Mandanten.
/// </summary>
public interface IPartnerroute
{
    /// <summary>Name der Route (Kleinbuchstaben, Ziffern, «-» und «/»).</summary>
    string Name { get; }

    Task<Result<JsonNode?>> VerarbeitenAsync(Partneranfrage anfrage, CancellationToken ct);
}

/// <summary>Antwort eines Partners.</summary>
/// <param name="Ok">Erfolgreich beantwortet.</param>
/// <param name="Daten">Inhalt der Antwort.</param>
/// <param name="Fehlercode">Stabiler Code bei Fehlern (z. B. «foederation.nicht_erreichbar»), sonst null.</param>
/// <param name="Ms">Dauer in Millisekunden.</param>
public sealed record Partnerantwort(bool Ok, JsonNode? Daten, string? Fehlercode, long Ms)
{
    public static Partnerantwort Fehler(string code, long ms = 0) => new(false, null, code, ms);
}

/// <summary>Partner in Kurzform für andere Module.</summary>
/// <param name="Id">Vereinbarung.</param>
/// <param name="Name">Name.</param>
/// <param name="Bereit">Aktiv und eingerichtet.</param>
public sealed record PartnerKurz(Guid Id, string Name, bool Bereit);

/// <summary>Partner für andere Module: auflisten und aufrufen. Jeder Aufruf geht durch dieselbe Prüfung wie extern (ADR 0006).</summary>
public interface IPartnerverzeichnis
{
    Task<IReadOnlyList<PartnerKurz>> PartnerAsync(CancellationToken ct);

    /// <summary>Ruft die Route beim Partner auf; nie mit Ausnahme, Fehler als Code.</summary>
    Task<Partnerantwort> SendenAsync(Guid partnerId, string route, JsonNode? daten, CancellationToken ct);
}
