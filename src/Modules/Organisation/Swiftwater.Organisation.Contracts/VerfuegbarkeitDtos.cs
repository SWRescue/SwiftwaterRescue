namespace Swiftwater.Organisation.Contracts;

/// <summary>Abwesenheit (EI-19).</summary>
/// <param name="Id">Kennung.</param>
/// <param name="KontoId">Person.</param>
/// <param name="Art">«abwesend» oder «ausgesetzt».</param>
/// <param name="Von">Beginn.</param>
/// <param name="Bis">Ende; leer = bis auf Weiteres.</param>
/// <param name="Bemerkung">Bemerkung.</param>
/// <param name="Mandanten">Organisationen, in denen sie gilt; leer = alle.</param>
/// <param name="Aenderbar">Ob das angemeldete Konto sie ändern darf (eigene, oder nur hier geltende mit Recht).</param>
public sealed record AbwesenheitDto(Guid Id, Guid KontoId, string Art, DateTimeOffset Von, DateTimeOffset? Bis, string? Bemerkung, IReadOnlyList<Guid> Mandanten, bool Aenderbar);

/// <summary>Abwesenheit erfassen oder ändern.</summary>
/// <param name="Art">«abwesend» oder «ausgesetzt».</param>
/// <param name="Von">Beginn.</param>
/// <param name="Bis">Ende; leer = bis auf Weiteres.</param>
/// <param name="Bemerkung">Bemerkung, höchstens 500 Zeichen.</param>
/// <param name="Mandanten">Nur für die eigenen: Organisationen, in denen sie gilt (leer = alle). Die Verwaltung erfasst immer nur für die eigene Organisation.</param>
public sealed record AbwesenheitSpeichernAnfrage(string Art, DateTimeOffset Von, DateTimeOffset? Bis, string? Bemerkung, IReadOnlyList<Guid>? Mandanten);

/// <summary>Regelmässige Einsatzzeit (EI-38).</summary>
/// <param name="Id">Kennung.</param>
/// <param name="KontoId">Person.</param>
/// <param name="Art">«ausgesetzt» oder «einsatzzeit».</param>
/// <param name="Tage">Wochentage als Bitmaske, Montag = 1 … Sonntag = 64.</param>
/// <param name="Von">Beginn «HH:mm»; leer = ganzer Tag.</param>
/// <param name="Bis">Ende «HH:mm»; vor dem Beginn = über Mitternacht.</param>
/// <param name="Bemerkung">Bemerkung.</param>
/// <param name="Mandanten">Organisationen, in denen sie gilt; leer = alle.</param>
/// <param name="Aenderbar">Ob das angemeldete Konto sie ändern darf.</param>
public sealed record RegelDto(Guid Id, Guid KontoId, string Art, int Tage, string? Von, string? Bis, string? Bemerkung, IReadOnlyList<Guid> Mandanten, bool Aenderbar);

/// <summary>Regel erfassen oder ändern.</summary>
/// <param name="Art">«ausgesetzt» oder «einsatzzeit».</param>
/// <param name="Tage">Wochentage als Bitmaske, Montag = 1 … Sonntag = 64.</param>
/// <param name="Von">Beginn «HH:mm»; leer zusammen mit Bis = ganzer Tag.</param>
/// <param name="Bis">Ende «HH:mm».</param>
/// <param name="Bemerkung">Bemerkung, höchstens 200 Zeichen.</param>
/// <param name="Mandanten">Nur für die eigenen: Organisationen (leer = alle).</param>
public sealed record RegelSpeichernAnfrage(string Art, int Tage, string? Von, string? Bis, string? Bemerkung, IReadOnlyList<Guid>? Mandanten);

/// <summary>Stand der Einsatzfähigkeit einer Person in dieser Organisation.</summary>
/// <param name="KontoId">Person.</param>
/// <param name="Einsatzfaehig">Wird alarmiert und kann aufgeboten werden.</param>
/// <param name="Grund">«abwesend», «ausgesetzt», «regel_ausgesetzt» oder «ausserhalb_einsatzzeit».</param>
/// <param name="Bis">Bis wann (höchstens eine Woche voraus berechnet); leer = bis auf Weiteres.</param>
public sealed record EinsatzfaehigkeitDto(Guid KontoId, bool Einsatzfaehig, string? Grund, DateTimeOffset? Bis);

/// <summary>Eigene Verfügbarkeit: Stand, Abwesenheiten und Regeln.</summary>
/// <param name="Stand">Stand in dieser Organisation.</param>
/// <param name="Abwesenheiten">Laufende und künftige Abwesenheiten.</param>
/// <param name="Regeln">Regelmässige Einsatzzeiten.</param>
public sealed record MeineVerfuegbarkeitDto(EinsatzfaehigkeitDto Stand, IReadOnlyList<AbwesenheitDto> Abwesenheiten, IReadOnlyList<RegelDto> Regeln);

/// <summary>Verfügbarkeit aller Personen für die Verwaltung (EI-20, EI-39).</summary>
/// <param name="Staende">Stand je Person.</param>
/// <param name="Abwesenheiten">Laufende und künftige Abwesenheiten aller Personen, die hier gelten.</param>
/// <param name="Regeln">Regeln aller Personen, die hier gelten.</param>
public sealed record VerfuegbarkeitDto(IReadOnlyList<EinsatzfaehigkeitDto> Staende, IReadOnlyList<AbwesenheitDto> Abwesenheiten, IReadOnlyList<RegelDto> Regeln);
