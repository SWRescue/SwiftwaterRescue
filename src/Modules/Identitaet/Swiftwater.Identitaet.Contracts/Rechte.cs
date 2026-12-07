namespace Swiftwater.Identitaet.Contracts;

/// <summary>
/// Rechte einer Benutzerrolle (BE-02). Die Schlüssel sind die der PHP-Version (<c>PERMS</c>), damit die
/// Migration sie unverändert übernimmt. Bezeichnung und Erklärung übersetzt die Oberfläche
/// (<c>recht.&lt;schluessel&gt;</c>). Neue Rechte hier und in <see cref="Rechtekatalog"/> eintragen.
/// </summary>
public static class Rechte
{
    public const string JedenEinsatzLeiten = "inc_lead";
    public const string FahrzeugeSehen = "veh_home";
    public const string UebungenVorbereiten = "ex_plan";
    public const string EinsatzgruppenVerwalten = "groups";
    public const string AusbildungVerwalten = "skills";
    public const string AbwesenheitenVerwalten = "avail";
    public const string BenutzerVerwalten = "users";
    public const string BenutzerrollenVerwalten = "uroles";
    public const string EinsatzEinstellen = "cfg_inc";
    public const string FunktionenEinstellen = "cfg_func";
    public const string KarteEinstellen = "cfg_map";
    public const string AssistentEinstellen = "cfg_ai";
    public const string AlleEinsaetzeAuswerten = "stats";
    public const string Anonymisieren = "anon";
    public const string EinsichtEinstellen = "cfg_my";
    public const string ReviewsErstellen = "aar";
    public const string ReviewsFreigeben = "aar_rel";
    public const string ReviewEinrichten = "aar_cfg";
    public const string ImpressumEinstellen = "legal";
    public const string ReviewsGesichertAbrufen = "aar_arch";
    public const string ArchivExportieren = "archive";
    public const string KonnektivitaetEinstellen = "cfg_conn";
    public const string DokumenteVerwalten = "docs";
    public const string ChecklistenVerwalten = "checks";
    public const string EinsatzkonzepteVerwalten = "concepts";
    public const string GeodatenAbgleichen = "geo";
    public const string VersionenEinsehen = "versions";
    public const string ApplikationslogEinsehen = "applog";
    public const string DatenschutzauszugErstellen = "dsar";
    public const string EndgueltigLoeschen = "purge";
    public const string ErreichbarkeitPruefen = "reach";
    public const string DatenexportErstellen = "dsar_org";
}

/// <summary>Bereich eines Rechts, für die Gruppierung in der Oberfläche.</summary>
public enum Rechtebereich
{
    EinsatzApp,
    Uebungen,
    Verwaltung,
    Auswertung,
    System,
    Datenschutz,
}

/// <summary>Ein Recht im Katalog.</summary>
/// <param name="Schluessel">Stabiler Schlüssel, z. B. «users».</param>
/// <param name="Bereich">Gruppe in der Oberfläche.</param>
public sealed record RechtDto(string Schluessel, Rechtebereich Bereich);

/// <summary>Alle Rechte in der Reihenfolge der Oberfläche.</summary>
public static class Rechtekatalog
{
    public static IReadOnlyList<RechtDto> Alle { get; } =
    [
        new(Rechte.JedenEinsatzLeiten, Rechtebereich.EinsatzApp),
        new(Rechte.FahrzeugeSehen, Rechtebereich.EinsatzApp),
        new(Rechte.UebungenVorbereiten, Rechtebereich.Uebungen),
        new(Rechte.EinsatzgruppenVerwalten, Rechtebereich.Verwaltung),
        new(Rechte.AusbildungVerwalten, Rechtebereich.Verwaltung),
        new(Rechte.AbwesenheitenVerwalten, Rechtebereich.Verwaltung),
        new(Rechte.BenutzerVerwalten, Rechtebereich.Verwaltung),
        new(Rechte.BenutzerrollenVerwalten, Rechtebereich.Verwaltung),
        new(Rechte.EinsatzEinstellen, Rechtebereich.Verwaltung),
        new(Rechte.FunktionenEinstellen, Rechtebereich.Verwaltung),
        new(Rechte.KarteEinstellen, Rechtebereich.Verwaltung),
        new(Rechte.AssistentEinstellen, Rechtebereich.Verwaltung),
        new(Rechte.ImpressumEinstellen, Rechtebereich.Verwaltung),
        new(Rechte.KonnektivitaetEinstellen, Rechtebereich.Verwaltung),
        new(Rechte.DokumenteVerwalten, Rechtebereich.Verwaltung),
        new(Rechte.ChecklistenVerwalten, Rechtebereich.Verwaltung),
        new(Rechte.EinsatzkonzepteVerwalten, Rechtebereich.Verwaltung),
        new(Rechte.GeodatenAbgleichen, Rechtebereich.Verwaltung),
        new(Rechte.ErreichbarkeitPruefen, Rechtebereich.Verwaltung),
        new(Rechte.AlleEinsaetzeAuswerten, Rechtebereich.Auswertung),
        new(Rechte.Anonymisieren, Rechtebereich.Auswertung),
        new(Rechte.EinsichtEinstellen, Rechtebereich.Auswertung),
        new(Rechte.ReviewsErstellen, Rechtebereich.Auswertung),
        new(Rechte.ReviewsFreigeben, Rechtebereich.Auswertung),
        new(Rechte.ReviewEinrichten, Rechtebereich.Auswertung),
        new(Rechte.ReviewsGesichertAbrufen, Rechtebereich.Auswertung),
        new(Rechte.ArchivExportieren, Rechtebereich.Auswertung),
        new(Rechte.VersionenEinsehen, Rechtebereich.System),
        new(Rechte.ApplikationslogEinsehen, Rechtebereich.System),
        new(Rechte.EndgueltigLoeschen, Rechtebereich.System),
        new(Rechte.DatenschutzauszugErstellen, Rechtebereich.Datenschutz),
        new(Rechte.DatenexportErstellen, Rechtebereich.Datenschutz),
    ];

    public static IReadOnlySet<string> Schluessel { get; } = Alle.Select(r => r.Schluessel).ToHashSet(StringComparer.Ordinal);
}
