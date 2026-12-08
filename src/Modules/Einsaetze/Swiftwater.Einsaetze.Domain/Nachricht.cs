using Swiftwater.SharedKernel;

namespace Swiftwater.Einsaetze.Domain;

/// <summary>
/// Nachricht im Einsatz (NA-01): alle Teilnehmenden sehen sie, benachrichtigt werden die Empfänger (leer = alle).
/// Speichert den Standort der sendenden Person (NA-05).
/// </summary>
public sealed class Nachricht : Entity<Guid>, IMandantGebunden
{
    public const int TextMaxLaenge = 2000;

    private readonly List<Guid> _empfaenger = [];

    private Nachricht(Guid id)
        : base(id)
    {
        Text = string.Empty;
    }

    // Für EF Core
    private Nachricht()
        : this(Guid.Empty)
    {
    }

    public MandantId TenantId { get; private set; }

    public Guid EinsatzId { get; private set; }

    public Guid KontoId { get; private set; }

    public string Text { get; private set; }

    public IReadOnlyList<Guid> Empfaenger => _empfaenger;

    public DateTimeOffset Zeit { get; private set; }

    public double? Breite { get; private set; }

    public double? Laenge { get; private set; }

    public static Result<Nachricht> Senden(Guid einsatzId, Guid kontoId, string? text, IEnumerable<Guid> empfaenger, double? breite, double? laenge, DateTimeOffset jetzt)
    {
        if (Pruefen.Pflicht(text, TextMaxLaenge) is not { } wert)
        {
            return Fehler.Validierung("nachricht.text_ungueltig", $"Der Text ist Pflicht und höchstens {TextMaxLaenge} Zeichen lang.");
        }

        if (!Pruefen.Koordinaten(breite, laenge))
        {
            breite = laenge = null;
        }

        var nachricht = new Nachricht(Guid.CreateVersion7()) { EinsatzId = einsatzId, KontoId = kontoId, Text = wert, Zeit = jetzt, Breite = breite, Laenge = laenge };
        nachricht._empfaenger.AddRange(empfaenger.Distinct());
        return nachricht;
    }

    /// <summary>Konten durch Pseudonyme und Namen im Text ersetzen (Stufe «Einsatzprotokoll pseudonymisieren»).</summary>
    public void Anonymisieren(Func<Guid, Guid> pseudonym, Func<string, string> text)
    {
        ArgumentNullException.ThrowIfNull(pseudonym);
        ArgumentNullException.ThrowIfNull(text);
        KontoId = pseudonym(KontoId);
        var empfaenger = _empfaenger.Select(pseudonym).Distinct().ToList();
        _empfaenger.Clear();
        _empfaenger.AddRange(empfaenger);
        var neu = text(Text);
        Text = neu.Length > TextMaxLaenge ? neu[..TextMaxLaenge] : neu;
    }

    /// <summary>Text entfernen (Stufe «Personenangaben und Freitexte entfernen»).</summary>
    public void TextEntfernen(string ersatz) => Text = ersatz;
}

/// <summary>Bis wann eine Person die Nachrichten eines Einsatzes gelesen hat (NA-04).</summary>
public sealed class Lesestand : Entity<Guid>, IMandantGebunden
{
    private Lesestand(Guid id)
        : base(id)
    {
    }

    // Für EF Core
    private Lesestand()
        : this(Guid.Empty)
    {
    }

    public MandantId TenantId { get; private set; }

    public Guid EinsatzId { get; private set; }

    public Guid KontoId { get; private set; }

    public DateTimeOffset GelesenBis { get; private set; }

    public static Lesestand Anlegen(Guid einsatzId, Guid kontoId) => new(Guid.CreateVersion7()) { EinsatzId = einsatzId, KontoId = kontoId };

    /// <summary>Nur vorwärts: ein älterer Stand eines anderen Geräts setzt nicht zurück.</summary>
    public void Setzen(DateTimeOffset bis)
    {
        if (bis > GelesenBis)
        {
            GelesenBis = bis;
        }
    }

    /// <summary>Konto durch Pseudonym ersetzen.</summary>
    public void KontoErsetzen(Guid pseudonym) => KontoId = pseudonym;
}
