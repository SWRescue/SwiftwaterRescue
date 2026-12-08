using System.Text.Json;
using Swiftwater.SharedKernel;

namespace Swiftwater.Einsaetze.Domain;

/// <summary>Frist einer Stufe für einen Einsatztyp in Tagen nach dem Ende; <c>null</c> = nie automatisch.</summary>
public sealed record Typfrist(Guid TypId, int? Einsatz, int? Uebung);

/// <summary>Einstellung einer Stufe: angeboten (von Hand und automatisch) und eigene Fristen je Einsatztyp.</summary>
public sealed record Stufeneinstellung(string Stufe, bool Angeboten, IReadOnlyList<Typfrist> Fristen);

/// <summary>
/// Einstellung der Anonymisierung je Organisation (LO-07, LO-10, LO-23): je Stufe angeboten ja/nein und Fristen je
/// Einsatztyp; ohne eigene Frist gilt die Vorgabe. Dazu die Einsatztypen ohne Sicherung vor dem Anonymisieren.
/// </summary>
public sealed class Anonymisierungseinstellung : Entity<Guid>, IMandantGebunden
{
    public const int TageMax = 36500;

    /// <summary>Höchstens so oft läuft die automatische Anonymisierung (LO-09).</summary>
    public static readonly TimeSpan Abstand = TimeSpan.FromMinutes(10);

    /// <summary>Vorgegebene Fristen (Einsatz, Übung) in Tagen nach dem Ende (LO-10).</summary>
    public static readonly IReadOnlyDictionary<string, (int Einsatz, int Uebung)> Vorgaben = new Dictionary<string, (int, int)>
    {
        [Anonymisierungsstufen.Anzeige] = (90, 30),
        [Anonymisierungsstufen.Sprache] = (90, 30),
        [Anonymisierungsstufen.Replay] = (180, 90),
        [Anonymisierungsstufen.Protokoll] = (365, 180),
        [Anonymisierungsstufen.Freitexte] = (730, 365),
        [Anonymisierungsstufen.Teilnahmen] = (730, 365),
        [Anonymisierungsstufen.Fotos] = (365, 180),
        [Anonymisierungsstufen.Aufzeichnung] = (365, 180),
    };

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private Anonymisierungseinstellung()
        : base(Guid.CreateVersion7())
    {
        StufenJson = "[]";
    }

    public MandantId TenantId { get; private set; }

    /// <summary>Gespeicherte Stufen als JSON; fehlende Stufen sind angeboten und nutzen die Vorgaben.</summary>
    public string StufenJson { get; private set; }

    /// <summary>Einsatztypen, deren Einsätze vor dem Anonymisieren nicht gesichert werden (LO-23, Standard: alle gesichert).</summary>
    public IReadOnlyList<Guid> OhneSicherung => _ohneSicherung;

    /// <summary>Letzter Lauf der automatischen Anonymisierung.</summary>
    public DateTimeOffset? LetzterLauf { get; private set; }

    private readonly List<Guid> _ohneSicherung = [];

    public static Anonymisierungseinstellung Standard() => new();

    public IReadOnlyList<Stufeneinstellung> Stufen
    {
        get
        {
            var gespeichert = JsonSerializer.Deserialize<List<Stufeneinstellung>>(StufenJson, Json) ?? [];
            return [.. Anonymisierungsstufen.Alle.Select(s => gespeichert.FirstOrDefault(g => g.Stufe == s) ?? new Stufeneinstellung(s, true, []))];
        }
    }

    public bool Angeboten(string stufe) => Stufen.First(s => s.Stufe == stufe).Angeboten;

    /// <summary>Wirksame Frist; ohne eigene Einstellung die Vorgabe.</summary>
    public int? Frist(string stufe, Guid typId, bool uebung)
    {
        var eigene = Stufen.First(s => s.Stufe == stufe).Fristen.FirstOrDefault(f => f.TypId == typId);
        if (eigene is not null)
        {
            return uebung ? eigene.Uebung : eigene.Einsatz;
        }

        var v = Vorgaben[stufe];
        return uebung ? v.Uebung : v.Einsatz;
    }

    public bool Sichern(Guid typId) => !_ohneSicherung.Contains(typId);

    public Result Setzen(IReadOnlyList<Stufeneinstellung> stufen, IEnumerable<Guid> ohneSicherung)
    {
        ArgumentNullException.ThrowIfNull(stufen);
        if (stufen.Any(s => !Anonymisierungsstufen.Alle.Contains(s.Stufe)) || stufen.DistinctBy(s => s.Stufe).Count() != stufen.Count)
        {
            return Fehler.Validierung("anonymisierung.stufe_ungueltig", "Unbekannte oder doppelte Stufe der Anonymisierung.");
        }

        if (stufen.SelectMany(s => s.Fristen).Any(f => f.Einsatz is < 0 or > TageMax || f.Uebung is < 0 or > TageMax))
        {
            return Fehler.Validierung("anonymisierung.frist_ungueltig", $"Fristen liegen zwischen 0 und {TageMax} Tagen.");
        }

        var bereinigt = stufen
            .Select(s => s with { Fristen = [.. s.Fristen.DistinctBy(f => f.TypId)] })
            .OrderBy(s => Anonymisierungsstufen.Alle.ToList().IndexOf(s.Stufe))
            .ToList();
        StufenJson = JsonSerializer.Serialize(bereinigt, Json);
        _ohneSicherung.Clear();
        _ohneSicherung.AddRange(ohneSicherung.Distinct());
        return Result.Erfolg();
    }

    /// <summary>Ob die automatische Anonymisierung laufen soll; vermerkt den Lauf.</summary>
    public bool LaufBeginnen(DateTimeOffset jetzt)
    {
        if (LetzterLauf is { } l && jetzt - l < Abstand && jetzt >= l)
        {
            return false;
        }

        LetzterLauf = jetzt;
        return true;
    }
}
