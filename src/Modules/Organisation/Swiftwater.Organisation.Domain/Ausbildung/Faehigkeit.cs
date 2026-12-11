using Swiftwater.SharedKernel;

namespace Swiftwater.Organisation.Domain.Ausbildung;

public enum GueltigkeitArt
{
    Unbegrenzt = 0,

    /// <summary>Eine Anzahl Monate ab dem Datum der Ausbildung.</summary>
    Monate = 1,

    /// <summary>Bis Ende des Kalenderjahres plus eine Anzahl Folgejahre (0 = laufendes Jahr).</summary>
    Jahresende = 2,
}

public enum PflichtArt
{
    Nein = 0,

    /// <summary>Pflicht für alle Personen, für die die Fähigkeit gilt.</summary>
    Alle = 1,

    /// <summary>Pflicht nur für Mitglieder bestimmter Einsatzgruppen.</summary>
    Gruppen = 2,
}

/// <summary>Fähigkeit im Ausbildungskatalog der Organisation (AU-01).</summary>
public sealed class Faehigkeit : Entity<Guid>, IMandantGebunden
{
    public const int NameMaxLaenge = 100;
    public const int KategorieMaxLaenge = 60;
    public const int BeschreibungMaxLaenge = 1000;

    private readonly List<Guid> _giltFuerGruppen = [];
    private readonly List<Guid> _pflichtGruppen = [];

    private Faehigkeit()
        : base(Guid.CreateVersion7())
    {
        Name = string.Empty;
        Aktiv = true;
    }

    public MandantId TenantId { get; private set; }

    public string Name { get; private set; }

    public string? Kategorie { get; private set; }

    public string? Beschreibung { get; private set; }

    public int Reihenfolge { get; private set; }

    public GueltigkeitArt GueltigkeitArt { get; private set; }

    /// <summary>Monate bzw. Folgejahre je nach <see cref="GueltigkeitArt"/>.</summary>
    public int GueltigkeitWert { get; private set; }

    /// <summary>Tage vor dem Ablauf, ab denen der Stand «läuft bald ab» ist.</summary>
    public int VorwarnungTage { get; private set; }

    /// <summary>Gilt nur für Mitglieder dieser Gruppen; leer = für alle.</summary>
    public IReadOnlyList<Guid> GiltFuerGruppen => _giltFuerGruppen;

    public PflichtArt Pflicht { get; private set; }

    public IReadOnlyList<Guid> PflichtGruppen => _pflichtGruppen;

    /// <summary>Personen dürfen ihre eigenen Ausbildungen erfassen (AU-02).</summary>
    public bool SelbstErfassbar { get; private set; }

    public bool Aktiv { get; private set; }

    public static Result<Faehigkeit> Anlegen(FaehigkeitDaten daten)
    {
        var faehigkeit = new Faehigkeit();
        var ergebnis = faehigkeit.Aendern(daten, aktiv: true);
        return ergebnis.IstErfolg ? faehigkeit : ergebnis.Fehler;
    }

    public Result Aendern(FaehigkeitDaten daten, bool aktiv)
    {
        ArgumentNullException.ThrowIfNull(daten);
        var name = daten.Name?.Trim() ?? string.Empty;
        if (name.Length is 0 or > NameMaxLaenge)
        {
            return Fehler.Validierung("faehigkeit.name_ungueltig", $"Der Name ist Pflicht und höchstens {NameMaxLaenge} Zeichen lang.");
        }

        var kategorie = Leer(daten.Kategorie);
        var beschreibung = Leer(daten.Beschreibung);
        if (kategorie?.Length > KategorieMaxLaenge || beschreibung?.Length > BeschreibungMaxLaenge)
        {
            return Fehler.Validierung("faehigkeit.text_zu_lang", "Kategorie oder Beschreibung ist zu lang.");
        }

        if (!Enum.IsDefined(daten.GueltigkeitArt) || !Enum.IsDefined(daten.Pflicht))
        {
            return Fehler.Validierung("faehigkeit.art_ungueltig", "Unbekannte Gültigkeit oder Pflicht.");
        }

        var wertOk = daten.GueltigkeitArt switch
        {
            GueltigkeitArt.Monate => daten.GueltigkeitWert is >= 1 and <= 240,
            GueltigkeitArt.Jahresende => daten.GueltigkeitWert is >= 0 and <= 20,
            _ => true,
        };
        if (!wertOk || daten.VorwarnungTage is < 0 or > 365)
        {
            return Fehler.Validierung("faehigkeit.gueltigkeit_ungueltig", "Gültigkeit 1–240 Monate bzw. 0–20 Folgejahre, Vorwarnung 0–365 Tage.");
        }

        var pflichtGruppen = daten.PflichtGruppen?.Distinct().ToList() ?? [];
        if (daten.Pflicht == PflichtArt.Gruppen && pflichtGruppen.Count == 0)
        {
            return Fehler.Validierung("faehigkeit.pflichtgruppen_fehlen", "Für «Pflicht für Gruppen» mindestens eine Gruppe wählen.");
        }

        Name = name;
        Kategorie = kategorie;
        Beschreibung = beschreibung;
        Reihenfolge = daten.Reihenfolge;
        GueltigkeitArt = daten.GueltigkeitArt;
        GueltigkeitWert = daten.GueltigkeitArt == GueltigkeitArt.Unbegrenzt ? 0 : daten.GueltigkeitWert;
        VorwarnungTage = daten.VorwarnungTage;
        Pflicht = daten.Pflicht;
        SelbstErfassbar = daten.SelbstErfassbar;
        Aktiv = aktiv;
        _giltFuerGruppen.Clear();
        _giltFuerGruppen.AddRange(daten.GiltFuerGruppen?.Distinct() ?? []);
        _pflichtGruppen.Clear();
        if (daten.Pflicht == PflichtArt.Gruppen)
        {
            _pflichtGruppen.AddRange(pflichtGruppen);
        }

        return Result.Erfolg();
    }

    public void Deaktivieren() => Aktiv = false;

    /// <summary>Ablauf einer Ausbildung vom <paramref name="datum"/>; null = unbegrenzt. Gültig bis und mit diesem Tag.</summary>
    public DateOnly? Ablauf(DateOnly datum) => GueltigkeitArt switch
    {
        GueltigkeitArt.Monate => datum.AddMonths(GueltigkeitWert).AddDays(-1),
        GueltigkeitArt.Jahresende => new DateOnly(datum.Year + GueltigkeitWert, 12, 31),
        _ => null,
    };

    /// <summary>Ob die Fähigkeit für eine Person mit diesen Gruppen gilt.</summary>
    public bool GiltFuer(IReadOnlyCollection<Guid> gruppen) => _giltFuerGruppen.Count == 0 || _giltFuerGruppen.Any(gruppen.Contains);

    /// <summary>Ob sie für eine Person mit diesen Gruppen Pflicht ist.</summary>
    public bool IstPflicht(IReadOnlyCollection<Guid> gruppen) => GiltFuer(gruppen) && Pflicht switch
    {
        PflichtArt.Alle => true,
        PflichtArt.Gruppen => _pflichtGruppen.Any(gruppen.Contains),
        _ => false,
    };

    private static string? Leer(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}

/// <summary>Eingaben einer Fähigkeit.</summary>
public sealed record FaehigkeitDaten(
    string? Name,
    string? Kategorie,
    string? Beschreibung,
    int Reihenfolge,
    GueltigkeitArt GueltigkeitArt,
    int GueltigkeitWert,
    int VorwarnungTage,
    IReadOnlyList<Guid>? GiltFuerGruppen,
    PflichtArt Pflicht,
    IReadOnlyList<Guid>? PflichtGruppen,
    bool SelbstErfassbar);
