using System.Text.RegularExpressions;
using Swiftwater.SharedKernel;

namespace Swiftwater.Mittel.Domain;

/// <summary>Wie viele Fahrzeuge einer Art ein Fahrzeug aufnimmt bzw. zieht; <c>null</c> = unbegrenzt (FZ-02).</summary>
public sealed record Aufnahme(Guid ArtId, int? Max);

/// <summary>Frei konfigurierbare Fahrzeugart (FZ-02).</summary>
public sealed class Fahrzeugart : Entity<Guid>, IMandantGebunden
{
    private List<Aufnahme> _aufnahmen = [];

    private Fahrzeugart(Guid id)
        : base(id)
    {
    }

    // Für EF Core
    private Fahrzeugart()
        : this(Guid.Empty)
    {
    }

    public MandantId TenantId { get; private set; }

    public string Name { get; private set; } = string.Empty;

    /// <summary>Einsatzsymbol (Schlüssel) oder leer.</summary>
    public string? Symbol { get; private set; }

    public int Reihenfolge { get; private set; }

    public bool Aktiv { get; private set; } = true;

    /// <summary>Nimmt Personen auf (FZ-09).</summary>
    public bool NimmtPersonen { get; private set; }

    /// <summary>Wasserfahrzeug (Boot).</summary>
    public bool Wasserfahrzeug { get; private set; }

    public IReadOnlyList<Aufnahme> Aufnahmen => _aufnahmen;

    /// <summary>Höchstzahl über alle Arten zusammen oder leer.</summary>
    public int? GesamtMax { get; private set; }

    public static Result<Fahrzeugart> Neu(Fahrzeugartwerte w)
    {
        var a = new Fahrzeugart(Guid.CreateVersion7());
        var r = a.Aendern(w);
        return r.IstErfolg ? a : r.Fehler!;
    }

    public Result Aendern(Fahrzeugartwerte w)
    {
        var name = (w.Name ?? string.Empty).Trim();
        if (name.Length is 0 or > 60)
        {
            return Fehler.Validierung("fz.art_name", "Name: 1 bis 60 Zeichen.");
        }

        var aufnahmen = (w.Aufnahmen ?? []).DistinctBy(x => x.ArtId).ToList();
        if (aufnahmen.Any(x => x.Max is < 0 or > 99) || w.GesamtMax is < 0 or > 99 || aufnahmen.Count > 20)
        {
            return Fehler.Validierung("fz.art_max", "Höchstzahlen: 0 bis 99.");
        }

        if (w.Symbol is { Length: > 40 })
        {
            return Fehler.Validierung("fz.art_symbol", "Unbekanntes Symbol.");
        }

        Name = name;
        Symbol = string.IsNullOrWhiteSpace(w.Symbol) ? null : w.Symbol.Trim();
        Reihenfolge = w.Reihenfolge;
        Aktiv = w.Aktiv;
        NimmtPersonen = w.NimmtPersonen;
        Wasserfahrzeug = w.Wasserfahrzeug;
        _aufnahmen = aufnahmen;
        GesamtMax = w.GesamtMax;
        return Result.Erfolg();
    }
}

/// <summary>Werte einer Fahrzeugart.</summary>
public sealed record Fahrzeugartwerte(
    string? Name,
    string? Symbol,
    int Reihenfolge,
    bool Aktiv,
    bool NimmtPersonen,
    bool Wasserfahrzeug,
    IReadOnlyList<Aufnahme>? Aufnahmen,
    int? GesamtMax);

/// <summary>Ein Fahrzeug mit BLE-Beacon (FZ-01, FZ-03); der Standort ist der Ort der letzten Sichtung.</summary>
public sealed partial class Fahrzeug : Entity<Guid>, IMandantGebunden
{
    private Fahrzeug(Guid id)
        : base(id)
    {
    }

    // Für EF Core
    private Fahrzeug()
        : this(Guid.Empty)
    {
    }

    public MandantId TenantId { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public string? Beschreibung { get; private set; }

    public Guid ArtId { get; private set; }

    /// <summary>Kurzbezeichnung im Marker (bis 6 Zeichen).</summary>
    public string? Kuerzel { get; private set; }

    /// <summary>Farbe <c>#rrggbb</c>.</summary>
    public string Farbe { get; private set; } = "#1565c0";

    /// <summary>iBeacon-UUID (klein, mit Bindestrichen); leer = Standard-UUID der Organisation.</summary>
    public string? Uuid { get; private set; }

    public int? Major { get; private set; }

    public int? Minor { get; private set; }

    /// <summary>MAC-Adresse aus dem Frame «Device Info» (FZ-15) oder leer.</summary>
    public string? Mac { get; private set; }

    public int Reihenfolge { get; private set; }

    /// <summary>Übersteuert die Höchstzahlen der Art; leer = wie die Art (FZ-02).</summary>
    public int? GesamtMax { get; private set; }

    /// <summary>Gelöscht; bleibt für Replay und Einsatzlog erhalten (FZ-03).</summary>
    public bool Geloescht { get; private set; }

    public double? Breite { get; private set; }

    public double? Laenge { get; private set; }

    public double? GenauigkeitM { get; private set; }

    public DateTimeOffset? Gesehen { get; private set; }

    /// <summary>Signalstärke der Sichtung, die den Standort gesetzt hat.</summary>
    public int? Rssi { get; private set; }

    /// <summary>Batteriestand des Beacons in Prozent (FZ-15).</summary>
    public int? BatterieProzent { get; private set; }

    public DateTimeOffset? BatterieZeit { get; private set; }

    /// <summary>Fahrzeug, auf das es verladen bzw. an das es angehängt ist (FZ-08).</summary>
    public Guid? TraegerId { get; private set; }

    /// <summary>Verbund bzw. Trennung von Hand gesetzt: gilt, bis die Automatik einen klaren Widerspruch sieht.</summary>
    public bool VonHand { get; private set; }

    /// <summary>Grund, wenn nicht einsatzbereit (CL-09); leer = einsatzbereit.</summary>
    public string? NichtEinsatzbereit { get; private set; }

    public static Result<Fahrzeug> Neu(Fahrzeugwerte w)
    {
        var f = new Fahrzeug(Guid.CreateVersion7());
        var r = f.Aendern(w);
        return r.IstErfolg ? f : r.Fehler!;
    }

    public Result Aendern(Fahrzeugwerte w)
    {
        var name = (w.Name ?? string.Empty).Trim();
        if (name.Length is 0 or > 60 || (w.Beschreibung?.Length ?? 0) > 500 || (w.Kuerzel?.Trim().Length ?? 0) > 6)
        {
            return Fehler.Validierung("fz.name", "Name 1 bis 60 Zeichen, Kürzel bis 6, Beschreibung bis 500.");
        }

        var farbe = string.IsNullOrWhiteSpace(w.Farbe) ? Farbe : w.Farbe.Trim();
        if (!FarbMuster().IsMatch(farbe))
        {
            return Fehler.Validierung("fz.farbe", "Farbe als #rrggbb.");
        }

        var uuid = string.IsNullOrWhiteSpace(w.Uuid) ? null : Beacon.Uuid(w.Uuid);
        if (!string.IsNullOrWhiteSpace(w.Uuid) && uuid is null)
        {
            return Fehler.Validierung("fz.uuid", "Ungültige UUID.");
        }

        if (w.Major is < 0 or > 65535 || w.Minor is < 0 or > 65535 || (w.Major is null) != (w.Minor is null))
        {
            return Fehler.Validierung("fz.beacon", "Major und Minor: beide 0 bis 65535 oder beide leer.");
        }

        var mac = string.IsNullOrWhiteSpace(w.Mac) ? null : w.Mac.Trim().ToUpperInvariant();
        if (mac is not null && !MacMuster().IsMatch(mac))
        {
            return Fehler.Validierung("fz.mac", "MAC-Adresse als AA:BB:CC:DD:EE:FF.");
        }

        if (w.GesamtMax is < 0 or > 99)
        {
            return Fehler.Validierung("fz.art_max", "Höchstzahlen: 0 bis 99.");
        }

        Name = name;
        Beschreibung = string.IsNullOrWhiteSpace(w.Beschreibung) ? null : w.Beschreibung.Trim();
        ArtId = w.ArtId;
        Kuerzel = string.IsNullOrWhiteSpace(w.Kuerzel) ? null : w.Kuerzel.Trim();
        Farbe = farbe.ToLowerInvariant();
        Uuid = uuid;
        Major = w.Major;
        Minor = w.Minor;
        Mac = mac;
        Reihenfolge = w.Reihenfolge;
        GesamtMax = w.GesamtMax;
        return Result.Erfolg();
    }

    /// <summary>Löscht weich und löst alle Verbunde (aufgenommene Fahrzeuge löst der Aufrufer).</summary>
    public void Loeschen()
    {
        Geloescht = true;
        TraegerId = null;
        Major = null;
        Minor = null;
        Mac = null;
    }

    /// <summary>Hat das Beacon diese Kennung?</summary>
    public bool Trifft(string standardUuid, string uuid, int major, int minor) =>
        !Geloescht && Major == major && Minor == minor && string.Equals(Uuid ?? standardUuid, uuid, StringComparison.OrdinalIgnoreCase);

    /// <summary>Standort aus einer Sichtung; ein aufgenommenes Fahrzeug steht beim Träger.</summary>
    public void Sichten(double breite, double laenge, double? genauigkeitM, int? rssi, DateTimeOffset zeit)
    {
        Breite = breite;
        Laenge = laenge;
        GenauigkeitM = genauigkeitM;
        Rssi = rssi;
        Gesehen = zeit;
    }

    public void Batterie(int prozent, DateTimeOffset zeit)
    {
        BatterieProzent = Math.Clamp(prozent, 0, 100);
        BatterieZeit = zeit;
    }

    /// <summary>Standort von Hand setzen (FZ-03).</summary>
    public void StandortSetzen(double breite, double laenge, DateTimeOffset zeit) => Sichten(breite, laenge, null, null, zeit);

    /// <summary>Verbund setzen bzw. lösen.</summary>
    public void Verbinden(Guid? traegerId, bool vonHand)
    {
        TraegerId = traegerId;
        VonHand = vonHand;
    }

    public Result Bereitschaft(string? grund)
    {
        if (grund is { Length: > 200 })
        {
            return Fehler.Validierung("fz.grund", "Grund bis 200 Zeichen.");
        }

        NichtEinsatzbereit = string.IsNullOrWhiteSpace(grund) ? null : grund.Trim();
        return Result.Erfolg();
    }

    [GeneratedRegex("^#[0-9a-fA-F]{6}$")]
    private static partial Regex FarbMuster();

    [GeneratedRegex("^[0-9A-F]{2}(:[0-9A-F]{2}){5}$")]
    private static partial Regex MacMuster();
}

/// <summary>Werte eines Fahrzeugs.</summary>
public sealed record Fahrzeugwerte(
    string? Name,
    string? Beschreibung,
    Guid ArtId,
    string? Kuerzel,
    string? Farbe,
    string? Uuid,
    int? Major,
    int? Minor,
    string? Mac,
    int Reihenfolge,
    int? GesamtMax);

/// <summary>Hilfen für iBeacon-Kennungen.</summary>
public static class Beacon
{
    /// <summary>UUID normalisiert (klein, mit Bindestrichen) oder null.</summary>
    public static string? Uuid(string? wert) =>
        Guid.TryParse((wert ?? string.Empty).Trim(), out var g) && g != Guid.Empty ? g.ToString("D") : null;
}

/// <summary>Mangel an einem Fahrzeug (CL-08, CL-09).</summary>
public sealed class Mangel : Entity<Guid>, IMandantGebunden
{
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

    public Guid FahrzeugId { get; private set; }

    public string Text { get; private set; } = string.Empty;

    /// <summary>Erscheint im Einsatz beim Fahrzeug (CL-09).</summary>
    public bool Einsatzrelevant { get; private set; }

    public DateTimeOffset Erfasst { get; private set; }

    public Guid? ErfasstVon { get; private set; }

    public DateTimeOffset? Behoben { get; private set; }

    public Guid? BehobenVon { get; private set; }

    public string? Bemerkung { get; private set; }

    public static Result<Mangel> Neu(Guid fahrzeugId, string? text, bool einsatzrelevant, Guid? von, DateTimeOffset jetzt)
    {
        var m = new Mangel(Guid.CreateVersion7()) { FahrzeugId = fahrzeugId, Erfasst = jetzt, ErfasstVon = von };
        var r = m.Aendern(text, einsatzrelevant);
        return r.IstErfolg ? m : r.Fehler!;
    }

    public Result Aendern(string? text, bool einsatzrelevant)
    {
        var t = (text ?? string.Empty).Trim();
        if (t.Length is 0 or > 500)
        {
            return Fehler.Validierung("fz.mangel", "Mangel: 1 bis 500 Zeichen.");
        }

        Text = t;
        Einsatzrelevant = einsatzrelevant;
        return Result.Erfolg();
    }

    public Result Beheben(string? bemerkung, Guid? von, DateTimeOffset jetzt)
    {
        if (bemerkung is { Length: > 500 })
        {
            return Fehler.Validierung("fz.bemerkung", "Bemerkung bis 500 Zeichen.");
        }

        Behoben = jetzt;
        BehobenVon = von;
        Bemerkung = string.IsNullOrWhiteSpace(bemerkung) ? null : bemerkung.Trim();
        return Result.Erfolg();
    }

    public void Oeffnen()
    {
        Behoben = null;
        BehobenVon = null;
    }
}

/// <summary>Einstellungen der Fahrzeuge des Mandanten (FZ-04 bis FZ-09).</summary>
public sealed class Fahrzeugeinstellungen : Entity<Guid>, IMandantGebunden
{
    public const string SichtAlle = "alle";
    public const string SichtTeilnehmende = "teilnehmende";
    public const string SichtLeitung = "leitung";
    public const string SichtRecht = "recht";
    public const string SichtNiemand = "niemand";
    public const int MaxWeitereUuids = 5;

    private static readonly string[] SichtenEinsatz = [SichtAlle, SichtTeilnehmende, SichtLeitung, SichtNiemand];
    private static readonly string[] SichtenOhne = [SichtAlle, SichtRecht, SichtNiemand];

    private List<string> _weitereUuids = [];

    private Fahrzeugeinstellungen(Guid id)
        : base(id)
    {
    }

    // Für EF Core
    private Fahrzeugeinstellungen()
        : this(Guid.Empty)
    {
    }

    public MandantId TenantId { get; private set; }

    /// <summary>Standard-UUID der Organisation (FZ-03).</summary>
    public string StandardUuid { get; private set; } = string.Empty;

    public IReadOnlyList<string> WeitereUuids => _weitereUuids;

    /// <summary>Wer sie im Einsatz sieht: alle, teilnehmende, leitung, niemand (FZ-07).</summary>
    public string SichtEinsatz { get; private set; } = SichtAlle;

    /// <summary>Wer sie ohne Einsatz sieht: alle, recht (BE-12), niemand (FZ-07).</summary>
    public string SichtOhneEinsatz { get; private set; } = SichtRecht;

    /// <summary>In der öffentlichen Ansicht zeigen.</summary>
    public bool Oeffentlich { get; private set; }

    /// <summary>Blass nach so vielen Minuten ohne Sichtung (FZ-01).</summary>
    public int BlassMin { get; private set; } = 10;

    /// <summary>Kleinster Abstand zweier Meldungen je Fahrzeug im Einsatz (FZ-04).</summary>
    public int AbstandEinsatzS { get; private set; } = 30;

    /// <summary>Meldungen ausserhalb von Einsätzen erlaubt (FZ-05).</summary>
    public bool AusserhalbErlaubt { get; private set; }

    /// <summary>Kleinster Abstand ausserhalb von Einsätzen (FZ-05, Standard 15 min).</summary>
    public int AbstandAusserhalbMin { get; private set; } = 15;

    /// <summary>Automatischer Verbund (FZ-08).</summary>
    public bool Automatik { get; private set; } = true;

    /// <summary>Personen im Fahrzeug erkennen (FZ-09).</summary>
    public bool PersonenImFahrzeug { get; private set; } = true;

    /// <summary>Schwächste Signalstärke, ab der eine Person als «im Fahrzeug» gilt (dBm).</summary>
    public int InsassenRssi { get; private set; } = -70;

    public static Fahrzeugeinstellungen Neu() => new(Guid.CreateVersion7()) { StandardUuid = Guid.NewGuid().ToString("D") };

    public Result Aendern(Fahrzeugeinstellungswerte w)
    {
        var standard = Beacon.Uuid(w.StandardUuid);
        var weitere = (w.WeitereUuids ?? []).Select(Beacon.Uuid).ToList();
        if (standard is null || weitere.Any(u => u is null))
        {
            return Fehler.Validierung("fz.uuid", "Ungültige UUID.");
        }

        if (weitere.Count > MaxWeitereUuids)
        {
            return Fehler.Validierung("fz.uuids", $"Höchstens {MaxWeitereUuids} weitere UUIDs.");
        }

        if (!SichtenEinsatz.Contains(w.SichtEinsatz) || !SichtenOhne.Contains(w.SichtOhneEinsatz))
        {
            return Fehler.Validierung("fz.sicht", "Unbekannte Sichtbarkeit.");
        }

        if (w.BlassMin is < 1 or > 1440 || w.AbstandEinsatzS is < 5 or > 600 || w.AbstandAusserhalbMin is < 1 or > 1440
            || w.InsassenRssi is < -100 or > -30)
        {
            return Fehler.Validierung("fz.bereich", "Ein Wert liegt ausserhalb des erlaubten Bereichs.");
        }

        StandardUuid = standard;
        _weitereUuids = weitere.Select(u => u!).Where(u => u != standard).Distinct().ToList();
        SichtEinsatz = w.SichtEinsatz;
        SichtOhneEinsatz = w.SichtOhneEinsatz;
        Oeffentlich = w.Oeffentlich;
        BlassMin = w.BlassMin;
        AbstandEinsatzS = w.AbstandEinsatzS;
        AusserhalbErlaubt = w.AusserhalbErlaubt;
        AbstandAusserhalbMin = w.AbstandAusserhalbMin;
        Automatik = w.Automatik;
        PersonenImFahrzeug = w.PersonenImFahrzeug;
        InsassenRssi = w.InsassenRssi;
        return Result.Erfolg();
    }

    /// <summary>Darf die Person sie im Einsatz sehen (FZ-07)?</summary>
    public bool SichtbarImEinsatz(bool teilnehmend, bool leitung) => SichtEinsatz switch
    {
        SichtAlle => true,
        SichtTeilnehmende => teilnehmend || leitung,
        SichtLeitung => leitung,
        _ => false,
    };

    /// <summary>Darf die Person sie ohne Einsatz sehen (FZ-07, BE-12)?</summary>
    public bool SichtbarOhneEinsatz(bool recht) => SichtOhneEinsatz switch
    {
        SichtAlle => true,
        SichtRecht => recht,
        _ => false,
    };
}

/// <summary>Werte der Fahrzeugeinstellungen.</summary>
public sealed record Fahrzeugeinstellungswerte(
    string? StandardUuid,
    IReadOnlyList<string>? WeitereUuids,
    string SichtEinsatz,
    string SichtOhneEinsatz,
    bool Oeffentlich,
    int BlassMin,
    int AbstandEinsatzS,
    bool AusserhalbErlaubt,
    int AbstandAusserhalbMin,
    bool Automatik,
    bool PersonenImFahrzeug,
    int InsassenRssi);

/// <summary>Sichtung eines Fahrzeugs im Einsatz für Einsatzlog, Replay und Datenschutz (FZ-10).</summary>
public sealed class Fahrzeugsichtung : Entity<Guid>, IMandantGebunden
{
    private Fahrzeugsichtung(Guid id)
        : base(id)
    {
    }

    // Für EF Core
    private Fahrzeugsichtung()
        : this(Guid.Empty)
    {
    }

    public MandantId TenantId { get; private set; }

    public Guid EinsatzId { get; private set; }

    public Guid FahrzeugId { get; private set; }

    /// <summary>Meldende Person (Pseudonym nach der Anonymisierung).</summary>
    public Guid KontoId { get; private set; }

    public double Breite { get; private set; }

    public double Laenge { get; private set; }

    public int? Rssi { get; private set; }

    public DateTimeOffset Zeit { get; private set; }

    public static Fahrzeugsichtung Neu(Guid einsatzId, Guid fahrzeugId, Guid kontoId, double breite, double laenge, int? rssi, DateTimeOffset zeit) =>
        new(Guid.CreateVersion7()) { EinsatzId = einsatzId, FahrzeugId = fahrzeugId, KontoId = kontoId, Breite = breite, Laenge = laenge, Rssi = rssi, Zeit = zeit };
}

/// <summary>Person im Fahrzeug während eines Einsatzes (FZ-09); ein Eintrag je Person und Einsatz.</summary>
public sealed class Insasse : Entity<Guid>, IMandantGebunden
{
    private Insasse(Guid id)
        : base(id)
    {
    }

    // Für EF Core
    private Insasse()
        : this(Guid.Empty)
    {
    }

    public MandantId TenantId { get; private set; }

    public Guid EinsatzId { get; private set; }

    public Guid KontoId { get; private set; }

    public Guid FahrzeugId { get; set; }

    public DateTimeOffset Seit { get; set; }

    public static Insasse Neu(Guid einsatzId, Guid kontoId, Guid fahrzeugId, DateTimeOffset seit) =>
        new(Guid.CreateVersion7()) { EinsatzId = einsatzId, KontoId = kontoId, FahrzeugId = fahrzeugId, Seit = seit };
}

/// <summary>Regeln des Verbunds (FZ-08): wer wen aufnimmt, Ketten, automatische Verbindung und Trennung.</summary>
public static class Verbund
{
    /// <summary>Weiter auseinander, und ein aufgenommenes Fahrzeug gilt als getrennt.</summary>
    public const double TrennungM = 100;

    /// <summary>Kann <paramref name="traeger"/> das Fahrzeug <paramref name="fahrzeug"/> zusätzlich aufnehmen?</summary>
    public static bool KannAufnehmen(
        Fahrzeug traeger,
        Fahrzeug fahrzeug,
        IReadOnlyDictionary<Guid, Fahrzeugart> arten,
        IReadOnlyCollection<Fahrzeug> alle)
    {
        if (traeger.Id == fahrzeug.Id || traeger.Geloescht || fahrzeug.Geloescht || !arten.TryGetValue(traeger.ArtId, out var art)
            || Kette(traeger, alle).Any(f => f.Id == fahrzeug.Id))
        {
            return false;
        }

        var aufnahme = art.Aufnahmen.FirstOrDefault(a => a.ArtId == fahrzeug.ArtId);
        if (aufnahme is null)
        {
            return false;
        }

        var geladen = alle.Where(f => f.TraegerId == traeger.Id && f.Id != fahrzeug.Id && !f.Geloescht).ToList();
        var gleicheArt = geladen.Count(f => f.ArtId == fahrzeug.ArtId);
        var gesamt = traeger.GesamtMax ?? art.GesamtMax;
        return (aufnahme.Max is not { } max || gleicheArt < max) && (gesamt is not { } g || geladen.Count < g);
    }

    /// <summary>Kette vom obersten Träger bis zum Fahrzeug (ohne das Fahrzeug selbst); bricht bei Zyklen ab.</summary>
    public static IReadOnlyList<Fahrzeug> Kette(Fahrzeug fahrzeug, IReadOnlyCollection<Fahrzeug> alle)
    {
        var liste = new List<Fahrzeug>();
        var gesehen = new HashSet<Guid> { fahrzeug.Id };
        var aktuell = fahrzeug;
        while (aktuell.TraegerId is { } t && alle.FirstOrDefault(f => f.Id == t) is { } traeger && gesehen.Add(traeger.Id))
        {
            liste.Insert(0, traeger);
            aktuell = traeger;
        }

        return liste;
    }

    /// <summary>Oberster Träger der Kette (oder das Fahrzeug selbst).</summary>
    public static Fahrzeug Spitze(Fahrzeug fahrzeug, IReadOnlyCollection<Fahrzeug> alle) => Kette(fahrzeug, alle) is [var erste, ..] ? erste : fahrzeug;

    /// <summary>Änderung der Automatik.</summary>
    /// <param name="FahrzeugId">Betroffenes Fahrzeug.</param>
    /// <param name="TraegerId">Neuer Träger oder leer = getrennt.</param>
    /// <param name="BisherigerTraegerId">Träger vorher.</param>
    public sealed record Aenderung(Guid FahrzeugId, Guid? TraegerId, Guid? BisherigerTraegerId);

    /// <summary>
    /// Automatik für eine Meldung, in der die Fahrzeuge <paramref name="gesehen"/> gemeinsam gesehen wurden (FZ-08):
    /// getrennt wird, was ohne seinen Träger und mehr als <see cref="TrennungM"/> von dessen letztem Standort gesehen wird;
    /// verbunden wird, was gemeinsam gesehen wird und aufgenommen werden kann. Von Hand Gesetztes bleibt, bis die
    /// Automatik einen klaren Widerspruch sieht (allein gesehen bzw. gemeinsam gesehen, obwohl von Hand getrennt,
    /// und mehr als <see cref="TrennungM"/> vom Ort der Trennung). Volle Träger verbinden nicht (<paramref name="voll"/>).
    /// </summary>
    public static IReadOnlyList<Aenderung> Automatik(
        IReadOnlyCollection<Fahrzeug> gesehen,
        IReadOnlyCollection<Fahrzeug> alle,
        IReadOnlyDictionary<Guid, Fahrzeugart> arten,
        double breite,
        double laenge,
        out IReadOnlyList<Guid> voll)
    {
        var aenderungen = new List<Aenderung>();
        var volle = new List<Guid>();
        var ids = gesehen.Select(f => f.Id).ToHashSet();

        // Trennen: allein gesehen (Träger nicht in derselben Meldung) oder zu weit vom Standort des Trägers
        foreach (var f in gesehen.Where(f => f.TraegerId is not null))
        {
            var traeger = alle.FirstOrDefault(t => t.Id == f.TraegerId);
            var nah = traeger is { Breite: { } tb, Laenge: { } tl } && Distanz.Meter(tb, tl, breite, laenge) <= TrennungM;
            if (traeger is null || (!ids.Contains(traeger.Id) && !nah))
            {
                aenderungen.Add(new Aenderung(f.Id, null, f.TraegerId));
                f.Verbinden(null, false);
            }
        }

        // Verbinden: gemeinsam gesehen, noch nicht verbunden; von Hand Getrenntes nur, wenn es sich vom Ort der Trennung entfernt hat
        foreach (var f in gesehen.Where(f => f.TraegerId is null).OrderBy(f => f.Reihenfolge).ThenBy(f => f.Name, StringComparer.Ordinal))
        {
            if (f.VonHand && f.Breite is { } fb && f.Laenge is { } fl && Distanz.Meter(fb, fl, breite, laenge) <= TrennungM)
            {
                continue;
            }

            var kandidaten = gesehen.Where(t => t.Id != f.Id && arten.TryGetValue(t.ArtId, out var a) && a.Aufnahmen.Any(x => x.ArtId == f.ArtId)).ToList();
            var traeger = kandidaten.FirstOrDefault(t => KannAufnehmen(t, f, arten, alle));
            if (traeger is not null)
            {
                aenderungen.Add(new Aenderung(f.Id, traeger.Id, null));
                f.Verbinden(traeger.Id, false);
            }
            else if (kandidaten.Count > 0 && !kandidaten.Any(t => Kette(t, alle).Any(k => k.Id == f.Id)))
            {
                volle.AddRange(kandidaten.Select(k => k.Id));
            }
        }

        voll = volle.Distinct().ToList();
        return aenderungen;
    }
}

/// <summary>Beim ersten Zugriff angelegte Fahrzeugarten (FZ-02).</summary>
public static class Standardarten
{
    public static IReadOnlyList<Fahrzeugart> Erstellen()
    {
        var boot = Fahrzeugart.Neu(new Fahrzeugartwerte("Boot", "sw-bo", 3, true, true, true, [], null)).Wert;
        var anhaenger = Fahrzeugart.Neu(new Fahrzeugartwerte("Anhänger", null, 2, true, false, false, [new Aufnahme(boot.Id, 1)], null)).Wert;
        var zug = Fahrzeugart.Neu(new Fahrzeugartwerte("Zug-/Personenfahrzeug", null, 1, true, true, false, [new Aufnahme(anhaenger.Id, 1)], null)).Wert;
        return [zug, anhaenger, boot];
    }
}
