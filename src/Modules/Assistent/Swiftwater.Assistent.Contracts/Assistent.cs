using System.Text.Json.Nodes;
using Swiftwater.SharedKernel;

namespace Swiftwater.Assistent.Contracts;

/// <summary>Funktionen des AI-Assistenten (AI-02, AI-08). Die Schlüssel sind die der PHP-Version (<c>AI_FN</c>).</summary>
public static class Assistentfunktionen
{
    /// <summary>Entwürfe für leere Textfelder des After Action Review.</summary>
    public const string Review = "aar";

    /// <summary>Zusammenfassung des Einsatzlogs.</summary>
    public const string Log = "log";

    /// <summary>Lagezusammenfassung im laufenden Einsatz.</summary>
    public const string Lage = "sit";

    /// <summary>Vorschläge zu einer vorbereiteten Übung.</summary>
    public const string Uebung = "plan";

    /// <summary>Einsatzstatistik in Worten.</summary>
    public const string Statistik = "stats";

    /// <summary>Freie Fragen.</summary>
    public const string Frage = "chat";

    public static IReadOnlyList<string> Alle { get; } = [Review, Log, Lage, Uebung, Statistik, Frage];
}

/// <summary>Modus einer Funktion (AI-04): aus, auf Abruf (Knopf) oder begleitend (Vorschlag beim Öffnen).</summary>
public enum Assistentmodus
{
    Aus,
    AufAbruf,
    Begleitend,
}

/// <summary>Bereich «Verwaltung ohne Einsatz» in der Freigabe; sonst die Kennung des Einsatztyps.</summary>
public static class Assistentbereiche
{
    public const string Verwaltung = "adm";
}

/// <summary>Wofür die Daten gebraucht werden.</summary>
/// <param name="Akteur">Angemeldetes Konto.</param>
/// <param name="Funktion">Funktion aus <see cref="Assistentfunktionen"/>.</param>
/// <param name="EinsatzId">Einsatz, leer ohne Einsatz.</param>
/// <param name="Meine">Ansicht «Meine Einsätze» statt der Verwaltung.</param>
public sealed record Assistentkontext(Guid Akteur, string Funktion, Guid? EinsatzId, bool Meine);

/// <summary>Ein Feld, das der Assistent füllen soll (After Action Review).</summary>
/// <param name="Id">Kennung des Felds.</param>
/// <param name="Bezeichnung">Frage oder Titel.</param>
/// <param name="Hinweis">Hinweis zum Feld.</param>
public sealed record Assistentfeld(string Id, string Bezeichnung, string? Hinweis);

/// <summary>
/// Daten einer Ansicht für den Assistenten, nach den Rechten und der Anonymisierung dieser Ansicht. Beschreibungen
/// von Rettlingen gehören nie dazu (AI-05).
/// </summary>
/// <param name="Bereich">Einsatztyp-Kennung oder <see cref="Assistentbereiche.Verwaltung"/>.</param>
/// <param name="Spezialrolle">Spezialrolle der Person, nur bei Teilnahme am laufenden Einsatz.</param>
/// <param name="Daten">Strukturierte Daten; Koordinaten in Feldern <c>breite</c>/<c>laenge</c>.</param>
/// <param name="Namen">Namen von Personen in den Daten, die vor dem Senden ersetzt werden.</param>
/// <param name="Felder">Zu füllende Felder (nur After Action Review).</param>
public sealed record Assistentdaten(string Bereich, Guid? Spezialrolle, JsonObject Daten, IReadOnlyList<string> Namen, IReadOnlyList<Assistentfeld>? Felder = null);

/// <summary>Bereich eines Einsatzes und die eigene Spezialrolle, für die Modi in der Einsatz-App.</summary>
/// <param name="Bereich">Einsatztyp-Kennung.</param>
/// <param name="Spezialrolle">Spezialrolle bei Teilnahme am laufenden Einsatz.</param>
public sealed record Assistenteinsatz(string Bereich, Guid? Spezialrolle);

/// <summary>Liefert die Daten der Ansichten anderer Module für den Assistenten und prüft dabei deren Rechte.</summary>
public interface IAssistentquelle
{
    /// <summary>Funktionen, deren Daten diese Quelle liefert.</summary>
    IReadOnlyList<string> Funktionen { get; }

    /// <summary>Daten der Ansicht; Fehler, wenn die Person sie nicht sehen darf.</summary>
    Task<Result<Assistentdaten>> DatenAsync(Assistentkontext kontext, CancellationToken ct);

    /// <summary>Bereich eines Einsatzes, den die Person sieht; leer sonst.</summary>
    Task<Assistenteinsatz?> EinsatzAsync(Guid akteur, Guid einsatzId, CancellationToken ct);
}
