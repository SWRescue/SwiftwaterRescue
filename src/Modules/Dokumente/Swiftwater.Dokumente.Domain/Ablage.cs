using Swiftwater.SharedKernel;

namespace Swiftwater.Dokumente.Domain;

/// <summary>Wer einen Ordner liest, redigiert oder Vorschläge macht (DO-03): alle Angemeldeten, Einsatzgruppen, Benutzerrollen.</summary>
/// <param name="Alle">Alle angemeldeten Mitglieder.</param>
/// <param name="Gruppen">Einsatzgruppen.</param>
/// <param name="Rollen">Benutzerrollen.</param>
public sealed record Zugriff(bool Alle, IReadOnlyList<Guid> Gruppen, IReadOnlyList<Guid> Rollen)
{
    public static readonly Zugriff Jede = new(true, [], []);

    public static readonly Zugriff Niemand = new(false, [], []);

    public bool Leer => !Alle && Gruppen.Count == 0 && Rollen.Count == 0;

    public bool Trifft(Leser p) => Alle || Gruppen.Any(p.Gruppen.Contains) || Rollen.Any(p.Rollen.Contains);

    public Zugriff Bereinigt() => this with { Gruppen = [.. Gruppen.Distinct()], Rollen = [.. Rollen.Distinct()] };
}

/// <summary>Die lesende Person mit ihren Einsatzgruppen, Benutzerrollen und dem Recht «Dokumentenablage verwalten».</summary>
/// <param name="KontoId">Person.</param>
/// <param name="Gruppen">Einsatzgruppen.</param>
/// <param name="Rollen">Benutzerrollen.</param>
/// <param name="Verwalten">Recht «Dokumentenablage verwalten» (sieht und darf alles).</param>
public sealed record Leser(Guid KontoId, IReadOnlyCollection<Guid> Gruppen, IReadOnlyCollection<Guid> Rollen, bool Verwalten);

/// <summary>Ein Ordner der Ablage, beliebig tief (DO-01).</summary>
public sealed class Ordner : Entity<Guid>, IMandantGebunden
{
    public const int NameMax = 80;

    private Ordner(Guid id)
        : base(id)
    {
        Name = string.Empty;
        Lesen = Zugriff.Jede;
        Redaktion = Zugriff.Niemand;
        Vorschlagen = Zugriff.Jede;
    }

    // Für EF Core
    private Ordner()
        : this(Guid.Empty)
    {
    }

    public MandantId TenantId { get; private set; }

    public Guid? ElternId { get; private set; }

    public string Name { get; private set; }

    public int Reihenfolge { get; private set; }

    /// <summary>Wer liest; Unterordner schränken nur weiter ein.</summary>
    public Zugriff Lesen { get; private set; }

    /// <summary>Wer die Einträge pflegt (gilt auch für Unterordner).</summary>
    public Zugriff Redaktion { get; private set; }

    /// <summary>Wer der Redaktion Vorschläge macht (DO-07).</summary>
    public Zugriff Vorschlagen { get; private set; }

    /// <summary>Einträge dürfen an Externe weitergegeben werden (DO-11; gilt auch für Unterordner).</summary>
    public bool Teilbar { get; private set; }

    public static Result<Ordner> Neu(Guid? elternId, string? name, Zugriff lesen, Zugriff redaktion, Zugriff vorschlagen, bool teilbar, int reihenfolge)
    {
        var o = new Ordner(Guid.CreateVersion7()) { ElternId = elternId, Reihenfolge = reihenfolge };
        var r = o.Aendern(name, lesen, redaktion, vorschlagen, teilbar);
        return r.IstErfolg ? o : r.Fehler!;
    }

    public Result Aendern(string? name, Zugriff lesen, Zugriff redaktion, Zugriff vorschlagen, bool teilbar)
    {
        var n = (name ?? string.Empty).Trim();
        if (n.Length is 0 or > NameMax)
        {
            return Fehler.Validierung("dokumente.ordner_name", $"Name des Ordners: 1 bis {NameMax} Zeichen.");
        }

        if (lesen.Leer)
        {
            return Fehler.Validierung("dokumente.ordner_lesen", "Mindestens eine Gruppe muss den Ordner lesen.");
        }

        Name = n;
        Lesen = lesen.Bereinigt();
        Redaktion = redaktion.Bereinigt();
        Vorschlagen = vorschlagen.Bereinigt();
        Teilbar = teilbar;
        return Result.Erfolg();
    }

    public void Verschieben(Guid? elternId, int reihenfolge)
    {
        ElternId = elternId;
        Reihenfolge = reihenfolge;
    }
}

/// <summary>Der Ordnerbaum mit den Regeln für Lesen, Redaktion und Vorschläge (DO-03).</summary>
public sealed class Ablagebaum
{
    private readonly Dictionary<Guid, Ordner> _ordner;

    public Ablagebaum(IEnumerable<Ordner> ordner) => _ordner = ordner.ToDictionary(o => o.Id);

    public IReadOnlyCollection<Ordner> Alle => _ordner.Values;

    public Ordner? Ordner(Guid id) => _ordner.GetValueOrDefault(id);

    /// <summary>Ordner von der Wurzel bis zum genannten; leer, wenn es ihn nicht gibt.</summary>
    public IReadOnlyList<Ordner> Pfad(Guid id)
    {
        var pfad = new List<Ordner>();
        var gesehen = new HashSet<Guid>();
        Guid? aktuell = id;
        while (aktuell is { } a && _ordner.TryGetValue(a, out var o) && gesehen.Add(a))
        {
            pfad.Insert(0, o);
            aktuell = o.ElternId;
        }

        return pfad;
    }

    public bool Lesen(Guid ordnerId, Leser p)
    {
        var pfad = Pfad(ordnerId);
        return pfad.Count > 0 && (p.Verwalten || pfad.All(o => o.Lesen.Trifft(p)));
    }

    public bool Redigieren(Guid ordnerId, Leser p) =>
        p.Verwalten || (Lesen(ordnerId, p) && Pfad(ordnerId).Any(o => o.Redaktion.Trifft(p)));

    public bool Vorschlagen(Guid ordnerId, Leser p) =>
        Lesen(ordnerId, p) && (Redigieren(ordnerId, p) || Pfad(ordnerId)[^1].Vorschlagen.Trifft(p));

    /// <summary>Lesen ist nicht für alle offen (Kennzeichen im Ordnerbaum, DO-14).</summary>
    public bool Eingeschraenkt(Guid ordnerId) => Pfad(ordnerId).Any(o => !o.Lesen.Alle);

    public bool Teilbar(Guid ordnerId) => Pfad(ordnerId).Any(o => o.Teilbar);

    /// <summary>Der Ordner und alle darunter.</summary>
    public IReadOnlyList<Guid> Teilbaum(Guid ordnerId) =>
        [.. _ordner.Values.Where(o => Pfad(o.Id).Any(x => x.Id == ordnerId)).Select(o => o.Id)];

    /// <summary>Verschieben ohne Kreis: das Ziel darf nicht im Teilbaum liegen.</summary>
    public bool DarfVerschieben(Guid ordnerId, Guid? ziel) =>
        ziel is null || (_ordner.ContainsKey(ziel.Value) && !Teilbaum(ordnerId).Contains(ziel.Value));
}
