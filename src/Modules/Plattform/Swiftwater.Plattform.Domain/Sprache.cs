using Swiftwater.SharedKernel;

namespace Swiftwater.Plattform.Domain;

/// <summary>Sprache der Oberfläche. Deutsch ist die Quellsprache, dazu Englisch, Französisch und Italienisch.</summary>
public sealed record Sprache
{
    public static readonly Sprache Deutsch = new("de");
    public static readonly Sprache Englisch = new("en");
    public static readonly Sprache Franzoesisch = new("fr");
    public static readonly Sprache Italienisch = new("it");

    /// <summary>Alle unterstützten Sprachen; die erste ist die Standardsprache.</summary>
    public static readonly IReadOnlyList<Sprache> Alle = [Deutsch, Englisch, Franzoesisch, Italienisch];

    private Sprache(string code) => Code = code;

    /// <summary>Zweistelliger Code nach ISO 639-1.</summary>
    public string Code { get; }

    /// <summary>Liest einen Code wie «de» oder «fr-CH»; unbekannte Sprachen sind ein Validierungsfehler.</summary>
    public static Result<Sprache> Lesen(string? code)
    {
        var basis = code?.Split('-', 2)[0].Trim().ToLowerInvariant();
        var sprache = Alle.FirstOrDefault(s => s.Code == basis);
        return sprache is null
            ? Fehler.Validierung("sprache.unbekannt", $"Die Sprache «{code}» wird nicht unterstützt.")
            : sprache;
    }

    public override string ToString() => Code;
}
