using Swiftwater.SharedKernel;

namespace Swiftwater.Checklisten.Domain;

/// <summary>Arten eines Punkts und Zeitpunkte einer Checkliste (CL-01, CL-03).</summary>
public static class Checklistenkatalog
{
    public const string Haken = "haken";
    public const string Zahl = "zahl";
    public const string Text = "text";

    public const string Annehmen = "annehmen";
    public const string Abfahrt = "abfahrt";
    public const string Ende = "ende";

    public const string Alle = "alle";
    public const string Rollen = "rollen";

    public static IReadOnlyList<string> Arten { get; } = [Haken, Zahl, Text];

    public static IReadOnlyList<string> Zeitpunkte { get; } = [Annehmen, Abfahrt, Ende];

    public static IReadOnlyList<string> Ziele { get; } = [Alle, Rollen];
}

/// <summary>Ein Punkt einer Checkliste: Häkchen, Zahl oder Text.</summary>
/// <param name="Id">Kurze Kennung, bleibt beim Bearbeiten erhalten.</param>
/// <param name="Text">Bezeichnung.</param>
/// <param name="Art">haken, zahl oder text.</param>
public sealed record Punkt(string Id, string Text, string Art);

/// <summary>Vorlage einer Checkliste (CL-01 bis CL-03): gilt für alle oder bestimmte Spezialrollen, je Einsatztyp.</summary>
public sealed class Checkliste : Entity<Guid>, IMandantGebunden
{
    public const int NameMax = 80;
    public const int BeschreibungMax = 500;
    public const int PunktMax = 200;
    public const int PunkteMax = 100;

    private List<Punkt> _punkte = [];
    private List<Guid> _einsatztypen = [];
    private List<Guid> _rollen = [];

    private Checkliste(Guid id)
        : base(id)
    {
    }

    // Für EF Core
    private Checkliste()
        : this(Guid.Empty)
    {
    }

    public MandantId TenantId { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public string? Beschreibung { get; private set; }

    public IReadOnlyList<Punkt> Punkte => _punkte;

    /// <summary>Einsatztypen, für die die Liste gilt; leer = alle.</summary>
    public IReadOnlyList<Guid> Einsatztypen => _einsatztypen;

    /// <summary>alle oder rollen.</summary>
    public string Ziel { get; private set; } = Checklistenkatalog.Alle;

    /// <summary>Spezialrollen, wenn <see cref="Ziel"/> «rollen» ist.</summary>
    public IReadOnlyList<Guid> Rollen => _rollen;

    /// <summary>annehmen, abfahrt oder ende.</summary>
    public string Zeitpunkt { get; private set; } = Checklistenkatalog.Annehmen;

    public int Reihenfolge { get; private set; }

    public bool Aktiv { get; private set; } = true;

    public static Result<Checkliste> Neu(int reihenfolge, string name, string? beschreibung, IReadOnlyList<Punkt> punkte, IReadOnlyList<Guid> einsatztypen, string ziel, IReadOnlyList<Guid> rollen, string zeitpunkt)
    {
        var c = new Checkliste(Guid.CreateVersion7()) { Reihenfolge = reihenfolge };
        var r = c.Aendern(name, beschreibung, punkte, einsatztypen, ziel, rollen, zeitpunkt, true);
        return r.IstErfolg ? c : r.Fehler!;
    }

    public Result Aendern(string name, string? beschreibung, IReadOnlyList<Punkt> punkte, IReadOnlyList<Guid> einsatztypen, string ziel, IReadOnlyList<Guid> rollen, string zeitpunkt, bool aktiv)
    {
        var n = (name ?? string.Empty).Trim();
        if (n.Length is 0 or > NameMax)
        {
            return Fehler.Validierung("checklisten.name", $"Name: 1 bis {NameMax} Zeichen.");
        }

        var b = (beschreibung ?? string.Empty).Trim();
        if (b.Length > BeschreibungMax)
        {
            return Fehler.Validierung("checklisten.beschreibung", $"Beschreibung: höchstens {BeschreibungMax} Zeichen.");
        }

        if (!Checklistenkatalog.Ziele.Contains(ziel) || !Checklistenkatalog.Zeitpunkte.Contains(zeitpunkt))
        {
            return Fehler.Validierung("checklisten.zeitpunkt", "Unbekanntes Ziel oder unbekannter Zeitpunkt.");
        }

        if (ziel == Checklistenkatalog.Rollen && rollen.Count == 0)
        {
            return Fehler.Validierung("checklisten.rollen", "Mindestens eine Spezialrolle wählen.");
        }

        var p = PunktePruefen(punkte);
        if (!p.IstErfolg)
        {
            return p.Fehler!;
        }

        Name = n;
        Beschreibung = b.Length == 0 ? null : b;
        _punkte = [.. p.Wert];
        _einsatztypen = [.. einsatztypen.Distinct()];
        Ziel = ziel;
        _rollen = ziel == Checklistenkatalog.Rollen ? [.. rollen.Distinct()] : [];
        Zeitpunkt = zeitpunkt;
        Aktiv = aktiv;
        return Result.Erfolg();
    }

    public void Einordnen(int reihenfolge) => Reihenfolge = reihenfolge;

    public void Deaktivieren() => Aktiv = false;

    /// <summary>Gilt die Liste für eine Person mit dieser Spezialrolle in einem Einsatz dieses Typs (CL-02)?</summary>
    public bool GiltFuer(Guid einsatztypId, Guid? spezialrolleId) =>
        Aktiv
        && (_einsatztypen.Count == 0 || _einsatztypen.Contains(einsatztypId))
        && (Ziel == Checklistenkatalog.Alle || (spezialrolleId is { } r && _rollen.Contains(r)));

    private static Result<List<Punkt>> PunktePruefen(IReadOnlyList<Punkt> punkte)
    {
        if (punkte.Count is 0 or > PunkteMax)
        {
            return Fehler.Validierung("checklisten.punkte", $"1 bis {PunkteMax} Punkte.");
        }

        var ergebnis = new List<Punkt>();
        var ids = new HashSet<string>();
        foreach (var p in punkte)
        {
            var t = (p.Text ?? string.Empty).Trim();
            if (t.Length is 0 or > PunktMax || !Checklistenkatalog.Arten.Contains(p.Art))
            {
                return Fehler.Validierung("checklisten.punkt", $"Jeder Punkt braucht einen Text (höchstens {PunktMax} Zeichen) und eine Art.");
            }

            var id = string.IsNullOrWhiteSpace(p.Id) || p.Id.Length > 12 || !p.Id.All(char.IsAsciiLetterOrDigit) || ids.Contains(p.Id)
                ? NeueId(ids)
                : p.Id;
            ids.Add(id);
            ergebnis.Add(new Punkt(id, t, p.Art));
        }

        return ergebnis;
    }

    private static string NeueId(HashSet<string> vergeben)
    {
        string id;
        do
        {
            id = Guid.NewGuid().ToString("N")[..8];
        }
        while (vergeben.Contains(id));
        return id;
    }
}

/// <summary>Wert eines Punkts in einer ausgefüllten Liste.</summary>
/// <param name="PunktId">Punkt.</param>
/// <param name="Wert">«1» für ein Häkchen, Zahl oder Text; leer = nicht ausgefüllt.</param>
/// <param name="Zeit">Letzte Änderung.</param>
/// <param name="KontoId">Wer geändert hat.</param>
public sealed record Punktwert(string PunktId, string Wert, DateTimeOffset Zeit, Guid KontoId);

/// <summary>
/// Eine ausgefüllte Checkliste einer Person in einem Einsatz (CL-04): Name und Punkte als Stand der Vorlage beim
/// ersten Ausfüllen, jede Änderung wird sofort gespeichert; «Erledigt» schliesst ab.
/// </summary>
public sealed class Checklistenlauf : Entity<Guid>, IMandantGebunden
{
    public const int WertMax = 500;

    private List<Punkt> _punkte = [];
    private readonly List<Punktwert> _werte = [];

    private Checklistenlauf(Guid id)
        : base(id)
    {
    }

    // Für EF Core
    private Checklistenlauf()
        : this(Guid.Empty)
    {
    }

    public MandantId TenantId { get; private set; }

    public Guid ChecklisteId { get; private set; }

    public Guid EinsatzId { get; private set; }

    public Guid KontoId { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public string Zeitpunkt { get; private set; } = Checklistenkatalog.Annehmen;

    public IReadOnlyList<Punkt> Punkte => _punkte;

    public IReadOnlyList<Punktwert> Werte => _werte;

    public DateTimeOffset Erstellt { get; private set; }

    public DateTimeOffset? Erledigt { get; private set; }

    public Guid? ErledigtVon { get; private set; }

    public static Checklistenlauf Neu(Checkliste vorlage, Guid einsatzId, Guid kontoId, DateTimeOffset jetzt) =>
        new(Guid.CreateVersion7())
        {
            ChecklisteId = vorlage.Id,
            EinsatzId = einsatzId,
            KontoId = kontoId,
            Name = vorlage.Name,
            Zeitpunkt = vorlage.Zeitpunkt,
            _punkte = [.. vorlage.Punkte],
            Erstellt = jetzt,
        };

    public static Fehler AbgeschlossenFehler() => Fehler.Konflikt("checklisten.erledigt", "Die Liste ist erledigt; zuerst wieder öffnen.");

    public Result Setzen(string punktId, string? wert, Guid von, DateTimeOffset jetzt)
    {
        if (Erledigt is not null)
        {
            return AbgeschlossenFehler();
        }

        if (_punkte.FirstOrDefault(p => p.Id == punktId) is not { } p)
        {
            return Fehler.NichtGefunden("checklisten.punkt_fehlt", "Diesen Punkt gibt es nicht.");
        }

        var w = (wert ?? string.Empty).Trim();
        if (w.Length > WertMax)
        {
            return Fehler.Validierung("checklisten.wert", $"Wert: höchstens {WertMax} Zeichen.");
        }

        if (p.Art == Checklistenkatalog.Haken)
        {
            w = w is "1" or "true" ? "1" : string.Empty;
        }
        else if (p.Art == Checklistenkatalog.Zahl && w.Length > 0
            && !decimal.TryParse(w, System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out _))
        {
            return Fehler.Validierung("checklisten.zahl", "Bitte eine Zahl eingeben.");
        }

        _werte.RemoveAll(x => x.PunktId == punktId);
        if (w.Length > 0)
        {
            _werte.Add(new Punktwert(punktId, w, jetzt, von));
        }

        return Result.Erfolg();
    }

    public void Abschliessen(Guid von, DateTimeOffset jetzt)
    {
        Erledigt = jetzt;
        ErledigtVon = von;
    }

    public void WiederOeffnen()
    {
        Erledigt = null;
        ErledigtVon = null;
    }
}

/// <summary>Gemeldeter Mangel zu einem Punkt (CL-05); bleibt nach dem Einsatz für Log und Auswertung (CL-10).</summary>
public sealed class Mangel : Entity<Guid>, IMandantGebunden
{
    public const int BemerkungMax = 500;

    private Mangel(Guid id)
        : base(id)
    {
    }

    // Für EF Core
    private Mangel()
        : this(Guid.Empty)
    {
    }

    public MandantId TenantId { get; private set; }

    public Guid LaufId { get; private set; }

    public Guid EinsatzId { get; private set; }

    public string PunktId { get; private set; } = string.Empty;

    /// <summary>Name der Liste beim Melden.</summary>
    public string Liste { get; private set; } = string.Empty;

    /// <summary>Text des Punkts beim Melden.</summary>
    public string Punkt { get; private set; } = string.Empty;

    public string Bemerkung { get; private set; } = string.Empty;

    /// <summary>Für den Einsatz relevant (CL-09).</summary>
    public bool Einsatzrelevant { get; private set; }

    public Guid KontoId { get; private set; }

    public DateTimeOffset Gemeldet { get; private set; }

    public static Result<Mangel> Melden(Checklistenlauf lauf, string punktId, string? bemerkung, bool einsatzrelevant, Guid von, DateTimeOffset jetzt)
    {
        if (lauf.Erledigt is not null)
        {
            return Checklistenlauf.AbgeschlossenFehler();
        }

        if (lauf.Punkte.FirstOrDefault(p => p.Id == punktId) is not { } p)
        {
            return Fehler.NichtGefunden("checklisten.punkt_fehlt", "Diesen Punkt gibt es nicht.");
        }

        var b = (bemerkung ?? string.Empty).Trim();
        if (b.Length is 0 or > BemerkungMax)
        {
            return Fehler.Validierung("checklisten.bemerkung", $"Bemerkung: 1 bis {BemerkungMax} Zeichen.");
        }

        return new Mangel(Guid.CreateVersion7())
        {
            LaufId = lauf.Id,
            EinsatzId = lauf.EinsatzId,
            PunktId = punktId,
            Liste = lauf.Name,
            Punkt = p.Text,
            Bemerkung = b,
            Einsatzrelevant = einsatzrelevant,
            KontoId = von,
            Gemeldet = jetzt,
        };
    }
}
