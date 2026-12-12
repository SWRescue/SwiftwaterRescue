using Swiftwater.SharedKernel;

namespace Swiftwater.Organisation.Contracts;

/// <summary>Allgemeine Einstellungen der Organisation.</summary>
/// <param name="Vorgabesprache">Vorgabesprache (ML-03): de, en, fr oder it.</param>
/// <param name="Geschwindigkeit">Standard der Geschwindigkeiten (KO-09): «ms», «kmh» oder «beide».</param>
/// <param name="ApplogFristTage">Aufbewahrung des Applikationslogs in Tagen, 1–365 (VW-07).</param>
public sealed record EinstellungenDto(string Vorgabesprache, string Geschwindigkeit, int ApplogFristTage);

/// <summary>Eintrag im Applikationslog (VW-06).</summary>
/// <param name="Id">Laufnummer.</param>
/// <param name="Zeit">Zeitpunkt.</param>
/// <param name="Stufe">«info», «warnung» oder «fehler».</param>
/// <param name="Bereich">Bereich, z. B. «anmeldung».</param>
/// <param name="Text">Text.</param>
/// <param name="KontoId">Auslösendes Konto.</param>
/// <param name="Person">Name des Kontos, sofern bekannt.</param>
public sealed record LogeintragDto(long Id, DateTimeOffset Zeit, string Stufe, string Bereich, string Text, Guid? KontoId, string? Person);

/// <summary>Seite des Applikationslogs.</summary>
/// <param name="Eintraege">Einträge, neuste zuerst.</param>
/// <param name="Weitere">Ob ältere Einträge folgen (mit <c>vor</c> = kleinste Id abrufen).</param>
public sealed record ApplogDto(IReadOnlyList<LogeintragDto> Eintraege, bool Weitere);

/// <summary>Eintrag im Kalender (EI-40).</summary>
/// <param name="Art">«abwesenheit», «regel», «ausbildung», «einsatz», «uebung» oder «fahrzeugkontrolle».</param>
/// <param name="KontoId">Person.</param>
/// <param name="Von">Beginn.</param>
/// <param name="Bis">Ende; leer = bis auf Weiteres bzw. ein Zeitpunkt.</param>
/// <param name="Text">Art der Abwesenheit, Name der Fähigkeit oder Regel.</param>
/// <param name="Bemerkung">Bemerkung.</param>
/// <param name="Stand">Bei Ausbildungen: Stand am Ablauftag; bei Übungen: «angemeldet», «abgemeldet» oder leer; bei Fahrzeugkontrollen: «ueberfaellig» oder leer.</param>
/// <param name="Bezug">Einsatz, Planung oder Fahrzeug, auf das sich der Eintrag bezieht.</param>
public sealed record KalenderEintragDto(string Art, Guid KontoId, DateTimeOffset Von, DateTimeOffset? Bis, string Text, string? Bemerkung, string? Stand, Guid? Bezug = null);

/// <summary>
/// Liefert weitere Einträge für den Kalender (EI-40) aus anderen Modulen: Einsätze, Übungen, Fahrzeugkontrollen. Jede
/// Quelle prüft selbst, was die Person sehen darf.
/// </summary>
public interface IKalenderQuelle
{
    Task<IReadOnlyList<KalenderEintragDto>> EintraegeAsync(Guid akteur, DateTimeOffset von, DateTimeOffset bis, CancellationToken ct);
}

/// <summary>Angaben für Impressum und Datenschutz (RC-05) und Logo (RC-06); leere Felder = keine Angabe.</summary>
/// <param name="Name">Name im Impressum; leer = Name der Organisation.</param>
/// <param name="Adresse">Adresse (mehrzeilig).</param>
/// <param name="Kontakt">E-Mail, Telefon, Website.</param>
/// <param name="Verantwortlich">Verantwortliche Person bzw. Stelle.</param>
/// <param name="Datenschutzkontakt">Kontakt für Datenschutzfragen.</param>
/// <param name="Hosting">Hosting bzw. Ort der Daten.</param>
/// <param name="ZusatzImpressum">Zusätzlicher Text im Impressum.</param>
/// <param name="ZusatzDatenschutz">Zusätzlicher Text in der Datenschutzerklärung.</param>
/// <param name="Logo">Logo als data-URL (PNG, JPEG oder WebP, bis 300 KB).</param>
public sealed record RechtlichesDto(
    string? Name,
    string? Adresse,
    string? Kontakt,
    string? Verantwortlich,
    string? Datenschutzkontakt,
    string? Hosting,
    string? ZusatzImpressum,
    string? ZusatzDatenschutz,
    string? Logo);

/// <summary>Inhalt der Seite «Impressum, Lizenzen &amp; Datenschutz» einer Organisation (RC-01 bis RC-04).</summary>
/// <param name="Angaben">Angaben der Organisation.</param>
/// <param name="Quellen">Datenquellen und Dienste gemäss den aktuellen Einstellungen.</param>
/// <param name="Geaendert">Letzte Änderung der Angaben.</param>
/// <param name="Fristen">Fristen der automatischen Anonymisierung je aktivem Einsatztyp (RC-04).</param>
public sealed record RechtlicheSeiteDto(RechtlichesDto Angaben, IReadOnlyList<Datenquelle> Quellen, DateTimeOffset? Geaendert, IReadOnlyList<Aufbewahrungsfrist> Fristen);

/// <summary>Vorgaben der Organisation für andere Module, z. B. die Einheit der Geschwindigkeiten der öffentlichen Ansicht (KO-09).</summary>
public interface IOrganisationsvorgaben
{
    /// <summary>Einheit der Geschwindigkeiten: ms, kmh oder beide.</summary>
    Task<string> GeschwindigkeitAsync(CancellationToken ct);
}
