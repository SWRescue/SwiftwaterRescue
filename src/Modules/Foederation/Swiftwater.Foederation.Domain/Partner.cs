using System.Text.RegularExpressions;
using Swiftwater.SharedKernel;

namespace Swiftwater.Foederation.Domain;

/// <summary>Wo der Partner läuft (ADR 0006): auf einer anderen Instanz (HTTP, signiert) oder als Mandant derselben Plattform.</summary>
public enum Partnerart
{
    /// <summary>Andere Instanz, erreichbar über ihre Adresse; Anfragen sind mit dem gemeinsamen Schlüssel signiert.</summary>
    Extern = 0,

    /// <summary>Anderer Mandant derselben Plattform; Aufruf im Prozess, ohne Schlüssel.</summary>
    Intern = 1,
}

/// <summary>Eigener Einsatztyp, der auf einen Einsatztyp des Partners folgt (PO-03).</summary>
/// <param name="PartnerTyp">Kennung des Einsatztyps beim Partner.</param>
/// <param name="EigenerTyp">Eigener Einsatztyp.</param>
public sealed record Typzuordnung(string PartnerTyp, Guid EigenerTyp);

/// <summary>Eintrag aus der Antwort des Partners (Einsatztyp oder Einsatzgruppe).</summary>
public sealed record Partnereintrag(string Id, string Name);

/// <summary>Stand des Partners aus dem letzten erfolgreichen Test.</summary>
/// <param name="Name">Name der Organisation beim Partner.</param>
/// <param name="Version">Version der Software des Partners.</param>
/// <param name="Typen">Einsatztypen des Partners (für die Zuordnung).</param>
/// <param name="Gruppen">Einsatzgruppen, die der Partner uns freigegeben hat.</param>
/// <param name="Stand">Zeitpunkt der Antwort.</param>
/// <param name="Zuordnungen">Anzahl unserer Einsatztypen, die der Partner zugeordnet hat (ältere Versionen: null).</param>
public sealed record Partnerinfo(string Name, string Version, IReadOnlyList<Partnereintrag> Typen, IReadOnlyList<Partnereintrag> Gruppen, DateTimeOffset Stand, int? Zuordnungen = null);

/// <summary>Ampel des stillen Tests (ER-10).</summary>
public enum Partnerampel
{
    /// <summary>Ohne Schlüssel oder Verbindung (auch Schlüssel abgelehnt oder Uhrzeit weicht ab).</summary>
    Rot,

    /// <summary>Noch nicht geprüft, oder der Partner hat keinen unserer Einsatztypen zugeordnet.</summary>
    Gelb,

    /// <summary>In Ordnung.</summary>
    Gruen,
}

/// <summary>
/// Vereinbarung mit einer Partnerorganisation (PO-01, PO-03). Jede Seite legt selbst fest, was der Partner bei ihr darf:
/// welche Einsatzgruppen er aufbieten darf und welcher eigene Einsatztyp auf welchen Typ des Partners folgt.
/// </summary>
public sealed partial class Partner : Entity<Guid>, IMandantGebunden
{
    public const int NameMax = 100;
    public const int AdresseMax = 300;
    public const string SchluesselPraefix = "swf1_";

    private List<Guid> _gruppen = [];
    private List<Typzuordnung> _typen = [];

    private Partner(Guid id)
        : base(id)
    {
    }

    // Für EF Core
    private Partner()
        : this(Guid.Empty)
    {
    }

    public MandantId TenantId { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public Partnerart Art { get; private set; }

    /// <summary>Basisadresse der Instanz des Partners (nur extern), z. B. <c>https://swiftwater.example.ch</c>.</summary>
    public string Adresse { get; private set; } = string.Empty;

    /// <summary>Kennung der Organisation beim Partner (Mandant in seiner Instanz bzw. auf dieser Plattform).</summary>
    public string Kennung { get; private set; } = string.Empty;

    /// <summary>Gemeinsamer Schlüssel, geschützt gespeichert (nur extern); nie an Geräte, nie ins Log.</summary>
    public string? Schluessel { get; private set; }

    /// <summary>Öffentliche Kennung des Schlüssels (erste 16 Hex-Zeichen von SHA-256), steht im Kopf jeder Anfrage.</summary>
    public string? Kid { get; private set; }

    /// <summary>Gesperrte Partner erhalten sofort keine Antwort mehr (PO-03).</summary>
    public bool Aktiv { get; private set; } = true;

    /// <summary>Der Partner darf alle aktiven Einsatzgruppen aufbieten.</summary>
    public bool AlleGruppen { get; private set; }

    /// <summary>Einsatzgruppen, die der Partner aufbieten darf (wenn nicht alle).</summary>
    public IReadOnlyList<Guid> Gruppen => _gruppen;

    /// <summary>Zuordnung der Einsatztypen; ohne Eintrag löst ein Typ des Partners nichts aus.</summary>
    public IReadOnlyList<Typzuordnung> Typen => _typen;

    /// <summary>Stand des Partners aus dem letzten erfolgreichen Test.</summary>
    public Partnerinfo? Info { get; private set; }

    /// <summary>Zeitpunkt des letzten Tests oder Aufrufs.</summary>
    public DateTimeOffset? Geprueft { get; private set; }

    /// <summary>Fehlercode des letzten Tests; leer bei Erfolg.</summary>
    public string? Fehler { get; private set; }

    public bool SchluesselGesetzt => !string.IsNullOrEmpty(Schluessel);

    /// <summary>
    /// Ampel des stillen Tests (ER-10); null bei gesperrten Partnern. Rot ohne Schlüssel oder mit Fehler beim letzten Test,
    /// gelb ohne Test oder wenn der Partner keinen unserer Einsatztypen zugeordnet hat (ein Aufgebot käme nicht an), sonst grün.
    /// </summary>
    public Partnerampel? Ampel => !Aktiv ? null
        : !Bereit || Fehler is not null ? Partnerampel.Rot
        : Geprueft is null || Info?.Zuordnungen == 0 ? Partnerampel.Gelb
        : Partnerampel.Gruen;

    /// <summary>Kann der Partner Anfragen senden und empfangen?</summary>
    public bool Bereit => Aktiv && (Art == Partnerart.Intern || SchluesselGesetzt);

    public static Result<Partner> Neu(string name, Partnerart art, string adresse, string kennung, string eigeneKennung)
    {
        var p = new Partner(Guid.CreateVersion7()) { Art = art };
        var r = p.Grunddaten(name, adresse, kennung, eigeneKennung);
        if (!r.IstErfolg)
        {
            return r.Fehler!;
        }

        return p;
    }

    public Result Aendern(string name, string adresse, string kennung, string eigeneKennung, bool aktiv)
    {
        var r = Grunddaten(name, adresse, kennung, eigeneKennung);
        if (r.IstErfolg)
        {
            Aktiv = aktiv;
        }

        return r;
    }

    /// <summary>Freigaben setzen: Einsatzgruppen (alle oder ausgewählte) und Zuordnung der Einsatztypen.</summary>
    public Result FreigabenSetzen(bool alleGruppen, IEnumerable<Guid> gruppen, IEnumerable<Typzuordnung> typen, IReadOnlyCollection<Guid> eigeneTypen)
    {
        var liste = typen.Where(t => !string.IsNullOrWhiteSpace(t.PartnerTyp)).ToList();
        if (liste.Any(t => t.PartnerTyp.Length > 64 || !eigeneTypen.Contains(t.EigenerTyp)))
        {
            return SharedKernel.Fehler.Validierung("foederation.typ", "Ein zugeordneter Einsatztyp ist unbekannt.");
        }

        AlleGruppen = alleGruppen;
        _gruppen = alleGruppen ? [] : gruppen.Distinct().ToList();
        _typen = liste.GroupBy(t => t.PartnerTyp, StringComparer.Ordinal).Select(g => g.Last()).ToList();
        return Result.Erfolg();
    }

    /// <summary>Darf der Partner die Einsatzgruppe aufbieten?</summary>
    public bool DarfAufbieten(Guid gruppe) => AlleGruppen || _gruppen.Contains(gruppe);

    /// <summary>Eigener Einsatztyp für den Typ des Partners oder null (dann löst der Typ nichts aus).</summary>
    public Guid? EigenerTyp(string partnerTyp) => _typen.FirstOrDefault(t => t.PartnerTyp == partnerTyp)?.EigenerTyp;

    /// <summary>Neuen oder erhaltenen Schlüssel setzen (nur extern); null entfernt ihn.</summary>
    public Result SchluesselSetzen(string? geschuetzt, string? kid)
    {
        if (Art == Partnerart.Intern && geschuetzt is not null)
        {
            return SharedKernel.Fehler.Validierung("foederation.schluessel_intern", "Partner auf derselben Plattform brauchen keinen Schlüssel.");
        }

        Schluessel = geschuetzt;
        Kid = geschuetzt is null ? null : kid;
        return Result.Erfolg();
    }

    public void Ergebnis(DateTimeOffset zeit, string? fehler, Partnerinfo? info)
    {
        Geprueft = zeit;
        Fehler = fehler;
        if (info is not null)
        {
            Info = info;
        }
    }

    /// <summary>Gültige Adresse einer externen Instanz: https, http nur zwischen lokalen Installationen (PO-13).</summary>
    public static bool AdresseGueltig(string adresse) =>
        Uri.TryCreate(adresse, UriKind.Absolute, out var u)
        && string.IsNullOrEmpty(u.Query) && string.IsNullOrEmpty(u.Fragment) && string.IsNullOrEmpty(u.UserInfo)
        && (u.Scheme == Uri.UriSchemeHttps || (u.Scheme == Uri.UriSchemeHttp && u.IsLoopback));

    private Result Grunddaten(string name, string adresse, string kennung, string eigeneKennung)
    {
        name = (name ?? string.Empty).Trim();
        adresse = (adresse ?? string.Empty).Trim().TrimEnd('/');
        kennung = (kennung ?? string.Empty).Trim().ToLowerInvariant();
        if (name.Length is 0 or > NameMax)
        {
            return SharedKernel.Fehler.Validierung("foederation.name", "Der Name fehlt oder ist zu lang.");
        }

        if (!KennungMuster().IsMatch(kennung))
        {
            return SharedKernel.Fehler.Validierung("foederation.kennung", "Die Kennung der Organisation beim Partner ist ungültig.");
        }

        if (Art == Partnerart.Extern && (adresse.Length > AdresseMax || !AdresseGueltig(adresse)))
        {
            return SharedKernel.Fehler.Validierung("foederation.adresse", "Die Adresse muss mit https:// beginnen (http nur für lokale Installationen).");
        }

        if (Art == Partnerart.Intern && kennung == eigeneKennung)
        {
            return SharedKernel.Fehler.Validierung("foederation.selbst", "Die eigene Organisation kann nicht Partner sein.");
        }

        Name = name;
        Adresse = Art == Partnerart.Extern ? adresse : string.Empty;
        Kennung = kennung;
        return Result.Erfolg();
    }

    [GeneratedRegex("^[a-z0-9](?:[a-z0-9-]{0,38}[a-z0-9])?$")]
    private static partial Regex KennungMuster();
}

/// <summary>Einmalwert einer empfangenen Anfrage (PO-13): jede signierte Anfrage gilt nur einmal.</summary>
public sealed class Einmalwert : Entity<Guid>, IMandantGebunden
{
    private Einmalwert(Guid id)
        : base(id)
    {
    }

    // Für EF Core
    private Einmalwert()
        : this(Guid.Empty)
    {
    }

    public MandantId TenantId { get; private set; }

    public string Kid { get; private set; } = string.Empty;

    public string Wert { get; private set; } = string.Empty;

    public DateTimeOffset Zeit { get; private set; }

    public static Einmalwert Neu(string kid, string wert, DateTimeOffset zeit) =>
        new(Guid.CreateVersion7()) { Kid = kid, Wert = wert, Zeit = zeit };
}

/// <summary>Einstellungen der Föderation je Mandant: stiller Test der Partner (ER-10).</summary>
public sealed class Foederationseinstellung : Entity<Guid>, IMandantGebunden
{
    private Foederationseinstellung(Guid id)
        : base(id)
    {
    }

    // Für EF Core
    private Foederationseinstellung()
        : this(Guid.Empty)
    {
    }

    public MandantId TenantId { get; private set; }

    /// <summary>Einmal am Tag alle aktiven Partner prüfen (Standard ein).</summary>
    public bool TaeglichTesten { get; private set; } = true;

    /// <summary>Letzter stiller Test.</summary>
    public DateTimeOffset? LetzterTest { get; private set; }

    public static Foederationseinstellung Neu() => new(Guid.CreateVersion7());

    public void Setzen(bool taeglich) => TaeglichTesten = taeglich;

    /// <summary>Ist der tägliche Test fällig (eingeschaltet und seit 24 Stunden nicht gelaufen)?</summary>
    public bool Faellig(DateTimeOffset jetzt) => TaeglichTesten && (LetzterTest is null || jetzt - LetzterTest.Value >= TimeSpan.FromHours(24));

    public void Getestet(DateTimeOffset jetzt) => LetzterTest = jetzt;
}
