using Swiftwater.Einsatzkonfiguration.Domain;

namespace Swiftwater.Einsatzkonfiguration.Application;

/// <summary>Einsatzkonfiguration des Mandanten (Datenbank des Mandanten, Schema «einsatzkonfiguration»).</summary>
public interface IKonfigurationSpeicher
{
    /// <summary>Einstellungen; fehlen sie, werden sie mit den Startwerten angelegt (gespeichert erst mit <see cref="SpeichernAsync"/>).</summary>
    Task<Einsatzeinstellungen> EinstellungenAsync(CancellationToken ct);

    /// <summary>Alle Einsatztypen, auch gelöschte, nach Reihenfolge.</summary>
    Task<IReadOnlyList<Einsatztyp>> EinsatztypenAsync(CancellationToken ct);

    Task<IReadOnlyList<Einrueckoption>> EinrueckoptionenAsync(CancellationToken ct);

    Task<IReadOnlyList<Spezialrolle>> SpezialrollenAsync(CancellationToken ct);

    Task<IReadOnlyList<VorlageExterne>> VorlagenAsync(CancellationToken ct);

    void Hinzufuegen(Einsatztyp typ);

    void Hinzufuegen(Einrueckoption option);

    void Hinzufuegen(Spezialrolle rolle);

    void Hinzufuegen(VorlageExterne vorlage);

    void Entfernen(VorlageExterne vorlage);

    Task SpeichernAsync(CancellationToken ct);
}
