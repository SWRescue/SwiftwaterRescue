namespace Swiftwater.Foederation.Contracts;

/// <summary>Art des Partners.</summary>
public enum PartnerartDto
{
    /// <summary>Andere Instanz über HTTP mit gemeinsamem Schlüssel.</summary>
    Extern = 0,

    /// <summary>Anderer Mandant derselben Plattform.</summary>
    Intern = 1,
}

/// <summary>Eintrag (Einsatztyp oder Einsatzgruppe), eigener oder des Partners.</summary>
/// <param name="Id">Kennung.</param>
/// <param name="Name">Name.</param>
public sealed record PartnereintragDto(string Id, string Name);

/// <summary>Zuordnung eines Einsatztyps des Partners zu einem eigenen.</summary>
/// <param name="PartnerTyp">Kennung des Typs beim Partner.</param>
/// <param name="EigenerTyp">Eigener Einsatztyp.</param>
public sealed record TypzuordnungDto(string PartnerTyp, Guid EigenerTyp);

/// <summary>Stand des Partners aus dem letzten Test.</summary>
/// <param name="Name">Name der Organisation beim Partner.</param>
/// <param name="Version">Version der Software.</param>
/// <param name="Typen">Einsatztypen des Partners.</param>
/// <param name="Gruppen">Einsatzgruppen, die der Partner uns freigegeben hat.</param>
/// <param name="Stand">Zeitpunkt.</param>
public sealed record PartnerinfoDto(string Name, string Version, IReadOnlyList<PartnereintragDto> Typen, IReadOnlyList<PartnereintragDto> Gruppen, DateTimeOffset Stand);

/// <summary>Vereinbarung mit einer Partnerorganisation (ohne Schlüssel).</summary>
/// <param name="Id">Kennung.</param>
/// <param name="Name">Name.</param>
/// <param name="Art">Extern oder intern.</param>
/// <param name="Adresse">Basisadresse der Instanz (extern).</param>
/// <param name="Kennung">Kennung der Organisation beim Partner.</param>
/// <param name="Aktiv">Aktiv.</param>
/// <param name="SchluesselGesetzt">Ein Schlüssel ist hinterlegt (extern).</param>
/// <param name="AlleGruppen">Darf alle Einsatzgruppen aufbieten.</param>
/// <param name="Gruppen">Freigegebene Einsatzgruppen (wenn nicht alle).</param>
/// <param name="Typen">Zuordnung der Einsatztypen.</param>
/// <param name="Info">Stand aus dem letzten erfolgreichen Test.</param>
/// <param name="Geprueft">Letzter Test.</param>
/// <param name="Fehler">Fehlercode des letzten Tests oder null.</param>
/// <param name="Ampel">Ampel des stillen Tests (ER-10): «rot», «gelb» oder «gruen»; null bei gesperrten Partnern.</param>
public sealed record PartnerDto(
    Guid Id,
    string Name,
    PartnerartDto Art,
    string Adresse,
    string Kennung,
    bool Aktiv,
    bool SchluesselGesetzt,
    bool AlleGruppen,
    IReadOnlyList<Guid> Gruppen,
    IReadOnlyList<TypzuordnungDto> Typen,
    PartnerinfoDto? Info,
    DateTimeOffset? Geprueft,
    string? Fehler,
    string? Ampel);

/// <summary>Verwaltung der Partnerorganisationen.</summary>
/// <param name="EigeneAdresse">Adresse dieser Instanz für die Partner (aus der Konfiguration; leer, wenn nicht gesetzt).</param>
/// <param name="EigeneKennung">Kennung dieser Organisation.</param>
/// <param name="Partner">Vereinbarungen.</param>
/// <param name="Typen">Eigene Einsatztypen (aktiv).</param>
/// <param name="Gruppen">Eigene Einsatzgruppen (aktiv).</param>
/// <param name="TaeglichTesten">Stiller Test einmal am Tag (ER-10).</param>
/// <param name="LetzterTest">Zeitpunkt des letzten stillen Tests.</param>
public sealed record FoederationVerwaltungDto(
    string EigeneAdresse,
    string EigeneKennung,
    IReadOnlyList<PartnerDto> Partner,
    IReadOnlyList<PartnereintragDto> Typen,
    IReadOnlyList<PartnereintragDto> Gruppen,
    bool TaeglichTesten,
    DateTimeOffset? LetzterTest);

/// <summary>Einstellung des stillen Tests (ER-10).</summary>
/// <param name="TaeglichTesten">Einmal am Tag alle aktiven Partner prüfen.</param>
public sealed record PartnertestEinstellungDto(bool TaeglichTesten);

/// <summary>Vereinbarung anlegen oder ändern.</summary>
/// <param name="Name">Name, höchstens 100 Zeichen.</param>
/// <param name="Art">Extern oder intern (nur beim Anlegen).</param>
/// <param name="Adresse">Basisadresse (extern; https, http nur lokal).</param>
/// <param name="Kennung">Kennung der Organisation beim Partner.</param>
/// <param name="Aktiv">Aktiv.</param>
/// <param name="Schluessel">Leer = behalten, «neu» = erzeugen (wird einmal zurückgegeben), «-» = entfernen, sonst der vom Partner erhaltene Schlüssel.</param>
/// <param name="AlleGruppen">Darf alle Einsatzgruppen aufbieten.</param>
/// <param name="Gruppen">Freigegebene Einsatzgruppen.</param>
/// <param name="Typen">Zuordnung der Einsatztypen.</param>
public sealed record PartnerSpeichernDto(
    string Name,
    PartnerartDto Art,
    string? Adresse,
    string Kennung,
    bool Aktiv,
    string? Schluessel,
    bool AlleGruppen,
    IReadOnlyList<Guid>? Gruppen,
    IReadOnlyList<TypzuordnungDto>? Typen);

/// <summary>Ergebnis des Speicherns.</summary>
/// <param name="Id">Kennung der Vereinbarung.</param>
/// <param name="Schluessel">Neu erzeugter Schlüssel, nur dieses eine Mal; sonst null.</param>
public sealed record PartnerGespeichertDto(Guid Id, string? Schluessel);

/// <summary>Ergebnis von «Verbindung testen» (PO-01): beide Richtungen.</summary>
/// <param name="Hin">Unsere Anfrage kam an und wurde angenommen.</param>
/// <param name="Zurueck">Die Gegenanfrage des Partners kam bei uns an und wurde angenommen.</param>
/// <param name="Fehler">Fehlercode oder null.</param>
/// <param name="Ms">Dauer der Anfrage.</param>
/// <param name="Info">Stand des Partners.</param>
public sealed record PartnertestDto(bool Hin, bool Zurueck, string? Fehler, long Ms, PartnerinfoDto? Info);
