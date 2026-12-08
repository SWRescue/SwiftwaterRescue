using System.Text.RegularExpressions;
using Swiftwater.SharedKernel;

namespace Swiftwater.Organisation.Domain.Einstellungen;

/// <summary>Angaben für Impressum und Datenschutz (RC-05) und Logo der Organisation (RC-06); eine Zeile je Mandant.</summary>
public sealed partial class RechtlicheAngaben : Entity<Guid>, IMandantGebunden
{
    public const int KurzMax = 200;
    public const int MittelMax = 1000;
    public const int LangMax = 8000;

    /// <summary>Höchstens 300 KB als data-URL.</summary>
    public const int LogoMax = 400_000;

    private RechtlicheAngaben()
        : base(Guid.CreateVersion7())
    {
    }

    public MandantId TenantId { get; private set; }

    /// <summary>Name der Organisation im Impressum; leer = Name des Mandanten.</summary>
    public string? Name { get; private set; }

    public string? Adresse { get; private set; }

    /// <summary>E-Mail, Telefon, Website.</summary>
    public string? Kontakt { get; private set; }

    /// <summary>Verantwortliche Person bzw. Stelle.</summary>
    public string? Verantwortlich { get; private set; }

    public string? Datenschutzkontakt { get; private set; }

    /// <summary>Hosting bzw. Ort der Daten.</summary>
    public string? Hosting { get; private set; }

    public string? ZusatzImpressum { get; private set; }

    public string? ZusatzDatenschutz { get; private set; }

    /// <summary>Logo als data-URL (PNG, JPEG oder WebP).</summary>
    public string? Logo { get; private set; }

    public DateTimeOffset? Geaendert { get; private set; }

    public static RechtlicheAngaben Standard() => new();

    public Result Aendern(RechtlicheWerte w, DateTimeOffset jetzt)
    {
        if (Zulang(w.Name, KurzMax) || Zulang(w.Verantwortlich, KurzMax) || Zulang(w.Adresse, MittelMax) || Zulang(w.Kontakt, MittelMax)
            || Zulang(w.Datenschutzkontakt, MittelMax) || Zulang(w.Hosting, MittelMax) || Zulang(w.ZusatzImpressum, LangMax)
            || Zulang(w.ZusatzDatenschutz, LangMax))
        {
            return Fehler.Validierung("rechtliches.zu_lang", "Ein Text ist zu lang.");
        }

        var logo = Leer(w.Logo);
        if (logo is not null && (logo.Length > LogoMax || !LogoMuster().IsMatch(logo)))
        {
            return Fehler.Validierung("rechtliches.logo_ungueltig", "Das Logo muss ein Bild (PNG, JPEG oder WebP) bis 300 KB sein.");
        }

        Name = Leer(w.Name);
        Adresse = Leer(w.Adresse);
        Kontakt = Leer(w.Kontakt);
        Verantwortlich = Leer(w.Verantwortlich);
        Datenschutzkontakt = Leer(w.Datenschutzkontakt);
        Hosting = Leer(w.Hosting);
        ZusatzImpressum = Leer(w.ZusatzImpressum);
        ZusatzDatenschutz = Leer(w.ZusatzDatenschutz);
        Logo = logo;
        Geaendert = jetzt;
        return Result.Erfolg();
    }

    private static bool Zulang(string? text, int max) => text is not null && text.Trim().Length > max;

    private static string? Leer(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    [GeneratedRegex("^data:image/(png|jpeg|webp);base64,[A-Za-z0-9+/]+={0,2}$")]
    private static partial Regex LogoMuster();
}

/// <summary>Eingaben der Verwaltung «Rechtliches».</summary>
public sealed record RechtlicheWerte(
    string? Name,
    string? Adresse,
    string? Kontakt,
    string? Verantwortlich,
    string? Datenschutzkontakt,
    string? Hosting,
    string? ZusatzImpressum,
    string? ZusatzDatenschutz,
    string? Logo);
