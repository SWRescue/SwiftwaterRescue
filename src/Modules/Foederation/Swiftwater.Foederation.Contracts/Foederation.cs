using System.Text.Json.Nodes;
using Swiftwater.SharedKernel;

namespace Swiftwater.Foederation.Contracts;

/// <summary>Eine geprüfte Anfrage eines Partners an diese Organisation.</summary>
/// <param name="PartnerId">Vereinbarung mit dem anfragenden Partner (in dieser Organisation).</param>
/// <param name="PartnerName">Name des Partners, wie hier eingetragen.</param>
/// <param name="Daten">Inhalt der Anfrage (JSON) oder null.</param>
/// <param name="Freigabe">Was der Partner hier darf (PO-03).</param>
public sealed record Partneranfrage(Guid PartnerId, string PartnerName, JsonNode? Daten, PartnerFreigabe Freigabe);

/// <summary>Freigaben dieser Organisation für einen Partner (PO-03).</summary>
/// <param name="AlleGruppen">Darf alle Einsatzgruppen aufbieten.</param>
/// <param name="Gruppen">Sonst die freigegebenen Einsatzgruppen.</param>
/// <param name="Typen">Einsatztyp des Partners → eigener Einsatztyp; ohne Eintrag löst der Typ nichts aus.</param>
public sealed record PartnerFreigabe(bool AlleGruppen, IReadOnlyList<Guid> Gruppen, IReadOnlyDictionary<string, Guid> Typen)
{
    public static readonly PartnerFreigabe Keine = new(false, [], new Dictionary<string, Guid>());

    public bool DarfAufbieten(Guid gruppe) => AlleGruppen || Gruppen.Contains(gruppe);

    public Guid? EigenerTyp(string partnerTyp) => Typen.TryGetValue(partnerTyp, out var t) ? t : null;
}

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

    /// <summary>Name dieser Organisation, wie Partner ihn sehen.</summary>
    Task<string> EigenerNameAsync(CancellationToken ct);

    /// <summary>Ruft die Route beim Partner auf; nie mit Ausnahme, Fehler als Code.</summary>
    Task<Partnerantwort> SendenAsync(Guid partnerId, string route, JsonNode? daten, CancellationToken ct);
}
