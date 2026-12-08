using Swiftwater.SharedKernel;

namespace Swiftwater.Konzepte.Domain;

/// <summary>Stand eines Konzepts in einem Einsatz (KZ-04 bis KZ-09).</summary>
public enum Ladezustand
{
    /// <summary>Der Einsatzleitung vorgeschlagen (Hinweis auf der Karte).</summary>
    Vorschlag,

    /// <summary>Vorschlag weggeklickt; wird nicht erneut vorgeschlagen.</summary>
    Verworfen,

    Geladen,

    /// <summary>Geladen und wieder entfernt; kann erneut geladen werden.</summary>
    Entfernt,
}

/// <summary>Objekt im Einsatz, das ein Element erzeugt hat (Markierung oder externe Einsatzkraft).</summary>
public sealed record Ladeobjekt(Guid ElementId, Guid ObjektId, bool Extern);

/// <summary>Auftrag eines Postens, der an eine Person gesendet wurde (KZ-07).</summary>
public sealed record Zuteilung(Guid ElementId, Guid KontoId);

/// <summary>
/// Konzept in einem Einsatz: je Einsatz und Konzept höchstens eine Zeile, damit jedes Konzept höchstens einmal
/// vorgeschlagen bzw. automatisch geladen wird (KZ-04). Gleichzeitige Änderungen schützt <see cref="Version"/>.
/// </summary>
public sealed class Konzeptladung : Entity<Guid>, IMandantGebunden
{
    private List<Ladeobjekt> _objekte = [];
    private List<Guid> _offen = [];
    private List<Zuteilung> _gesendet = [];

    private Konzeptladung(Guid id)
        : base(id)
    {
    }

    // Für EF Core
    private Konzeptladung()
        : this(Guid.Empty)
    {
    }

    public MandantId TenantId { get; private set; }

    public Guid EinsatzId { get; private set; }

    public Guid KonzeptId { get; private set; }

    /// <summary>Bezeichnung des Konzepts beim ersten Vorschlag bzw. Laden.</summary>
    public string Name { get; private set; } = string.Empty;

    public Ladezustand Zustand { get; private set; }

    /// <summary>Vorgeschlagen, weil das Suchgebiet den Geltungsbereich erreicht (KZ-08).</summary>
    public bool Anschluss { get; private set; }

    /// <summary>Automatisch geladen (ohne Person).</summary>
    public bool Automatisch { get; private set; }

    /// <summary>Person, die geladen hat; leer = automatisch.</summary>
    public Guid? Von { get; private set; }

    public DateTimeOffset Zeit { get; private set; }

    public IReadOnlyList<Ladeobjekt> Objekte => _objekte;

    /// <summary>Elemente, die eine Person noch auslösen oder verwerfen muss (KZ-07).</summary>
    public IReadOnlyList<Guid> Offen => _offen;

    public IReadOnlyList<Zuteilung> Gesendet => _gesendet;

    /// <summary>Person, deren Namen Aufträge an später eintreffende Personen tragen.</summary>
    public Guid? Ausloeser { get; private set; }

    public int Version { get; private set; }

    public static Konzeptladung Vorschlagen(Guid einsatzId, Guid konzeptId, string name, bool anschluss, DateTimeOffset jetzt) =>
        new(Guid.CreateVersion7())
        {
            EinsatzId = einsatzId,
            KonzeptId = konzeptId,
            Name = name,
            Zustand = Ladezustand.Vorschlag,
            Anschluss = anschluss,
            Zeit = jetzt,
        };

    public bool IstGeladen => Zustand == Ladezustand.Geladen;

    /// <summary>Elemente, die schon im Einsatz sind (kommen beim erneuten Laden nicht doppelt, KZ-05).</summary>
    public bool Enthaelt(Guid elementId) => _objekte.Any(o => o.ElementId == elementId) || _offen.Contains(elementId);

    public void Verwerfen()
    {
        Zustand = Ladezustand.Verworfen;
        Version++;
    }

    /// <summary>Beginnt das Laden: Zustand «Geladen», ohne Person automatisch.</summary>
    public void Laden(string name, Guid? von, DateTimeOffset jetzt)
    {
        if (Zustand != Ladezustand.Geladen)
        {
            _objekte = [];
            _offen = [];
            _gesendet = [];
        }

        Name = name;
        Zustand = Ladezustand.Geladen;
        Automatisch = von is null;
        Von = von;
        Ausloeser ??= von;
        Zeit = jetzt;
        Version++;
    }

    public void ObjektHinzufuegen(Guid elementId, Guid objektId, bool aussen) => _objekte.Add(new Ladeobjekt(elementId, objektId, aussen));

    public void OffenHinzufuegen(Guid elementId)
    {
        if (!_offen.Contains(elementId))
        {
            _offen.Add(elementId);
        }
    }

    /// <summary>Offenes Element ausgelöst oder verworfen.</summary>
    public void Erledigt(Guid elementId, Guid? person)
    {
        _offen.Remove(elementId);
        if (person is { } p)
        {
            Ausloeser = p;
        }

        Version++;
    }

    /// <summary>Zugeteilte Personen erhalten den Auftrag des Postens (geladen und nicht mehr offen, KZ-07).</summary>
    public bool AuftragAktiv(Guid elementId) => IstGeladen && !_offen.Contains(elementId) && _objekte.Any(o => o.ElementId == elementId);

    public bool IstGesendet(Guid elementId, Guid kontoId) => _gesendet.Contains(new Zuteilung(elementId, kontoId));

    public void Senden(Guid elementId, Guid kontoId)
    {
        _gesendet.Add(new Zuteilung(elementId, kontoId));
        Version++;
    }

    /// <summary>Entfernt das Konzept; Nachrichten und Nachbieten bleiben (KZ-09).</summary>
    public void Entfernen()
    {
        Zustand = Ladezustand.Entfernt;
        _offen = [];
        Version++;
    }
}

/// <summary>Verhalten der Einsatzkonzepte je Einsatztyp (KZ-04, KZ-08).</summary>
public sealed class Typverhalten : Entity<Guid>, IMandantGebunden
{
    private Typverhalten(Guid id)
        : base(id)
    {
    }

    // Für EF Core
    private Typverhalten()
        : this(Guid.Empty)
    {
    }

    public MandantId TenantId { get; private set; }

    public Guid EinsatztypId { get; private set; }

    public Konzeptverhalten Verhalten { get; private set; }

    /// <summary>Anschlusskonzepte vorschlagen.</summary>
    public bool Anschluss { get; private set; }

    public static Typverhalten Neu(Guid einsatztypId, Konzeptverhalten verhalten, bool anschluss) =>
        new(Guid.CreateVersion7()) { EinsatztypId = einsatztypId, Verhalten = verhalten, Anschluss = anschluss };

    public void Setzen(Konzeptverhalten verhalten, bool anschluss)
    {
        Verhalten = verhalten;
        Anschluss = anschluss;
    }

    /// <summary>Standard ohne Einstellung: Typen mit vorbereiteten Übungen nur von Hand, sonst vorschlagen.</summary>
    public static Konzeptverhalten Standard(bool planungen) => planungen ? Konzeptverhalten.Hand : Konzeptverhalten.Vorschlagen;
}
