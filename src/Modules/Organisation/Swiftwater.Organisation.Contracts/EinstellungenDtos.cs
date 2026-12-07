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
/// <param name="Art">«abwesenheit», «regel» oder «ausbildung».</param>
/// <param name="KontoId">Person.</param>
/// <param name="Von">Beginn.</param>
/// <param name="Bis">Ende; leer = bis auf Weiteres bzw. ein Zeitpunkt.</param>
/// <param name="Text">Art der Abwesenheit, Name der Fähigkeit oder Regel.</param>
/// <param name="Bemerkung">Bemerkung.</param>
/// <param name="Stand">Bei Ausbildungen: Stand am Ablauftag.</param>
public sealed record KalenderEintragDto(string Art, Guid KontoId, DateTimeOffset Von, DateTimeOffset? Bis, string Text, string? Bemerkung, string? Stand);
