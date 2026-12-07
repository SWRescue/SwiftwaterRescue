using Swiftwater.SharedKernel;

namespace Swiftwater.Einsatzkonfiguration.Domain;

/// <summary>Einstellungen eines Einsatztyps, wie sie die Verwaltung speichert.</summary>
/// <param name="Name">Name, höchstens 60 Zeichen.</param>
/// <param name="Farbe">Farbe als #rrggbb.</param>
/// <param name="Kategorie">Primär, Sekundär oder freies Ereignis.</param>
/// <param name="Alarmstufe">Stufe des Alarms beim Start (bei Sekundäreinsätzen immer «Keine»).</param>
/// <param name="StufeNachrichten">Stufe neuer Nachrichten; leer = abhängig von der Alarmstufe.</param>
/// <param name="StufeEnde">Stufe der Meldung «Einsatz beendet»; leer = abhängig von der Alarmstufe.</param>
/// <param name="UebungsmodusKritisch">Im Übungsmodus trotzdem kritisch alarmieren.</param>
/// <param name="Aufzeichnung">Vorauswahl «Aufzeichnen» beim Start.</param>
/// <param name="Helikopter">Vorauswahl «Helikopter anzeigen» beim Start.</param>
/// <param name="Einzelpersonen">Einzelne Personen aufbietbar, nicht nur Gruppen.</param>
/// <param name="FuerAlleSichtbar">Alle Mitglieder der zugelassenen Gruppen sehen den Einsatz, auch ohne Aufgebot.</param>
/// <param name="Planungen">Übung: vorbereitete Übungen (Planungen) erlaubt, Einsätze gelten als Übung.</param>
/// <param name="Bezug">Bezug auf einen früheren Einsatz (nur Sekundäreinsatz und freies Ereignis).</param>
/// <param name="Ton">Ton kritischer Alarme; leer = Vorgabe der Organisation.</param>
/// <param name="FunktionenAus">Ausgeschaltete Funktionen.</param>
/// <param name="GruppenAus">Nicht aufbietbare Einsatzgruppen.</param>
/// <param name="GruppenVorauswahl">Beim Start vorausgewählte Einsatzgruppen.</param>
/// <param name="Startrollen">Benutzerrollen, die diesen Typ starten dürfen (die Systemadministration immer).</param>
/// <param name="Aktiv">Aktiv; deaktivierte Typen kann niemand starten.</param>
public sealed record EinsatztypDaten(
    string? Name,
    string? Farbe,
    Kategorie Kategorie,
    Alarmstufe Alarmstufe,
    Alarmstufe? StufeNachrichten,
    Alarmstufe? StufeEnde,
    bool UebungsmodusKritisch,
    bool Aufzeichnung,
    bool Helikopter,
    bool Einzelpersonen,
    bool FuerAlleSichtbar,
    bool Planungen,
    Bezug Bezug,
    string? Ton,
    IReadOnlyList<string> FunktionenAus,
    IReadOnlyList<Guid> GruppenAus,
    IReadOnlyList<Guid> GruppenVorauswahl,
    IReadOnlyList<Guid> Startrollen,
    bool Aktiv);

/// <summary>
/// Frei konfigurierbarer Einsatztyp (EI-03, FU-03): Alarmstufe, Ton, Funktionen, aufbietbare Gruppen und wer ihn
/// starten darf. Gelöschte Typen bleiben als «gelöscht» erhalten, damit bisherige Einsätze Name und Farbe behalten.
/// </summary>
public sealed class Einsatztyp : Entity<Guid>, IMandantGebunden
{
    public const int NameMaxLaenge = 60;

    private readonly List<string> _funktionenAus = [];
    private readonly List<Guid> _gruppenAus = [];
    private readonly List<Guid> _gruppenVorauswahl = [];
    private readonly List<Guid> _startrollen = [];

    private Einsatztyp()
        : base(Guid.CreateVersion7())
    {
        Name = string.Empty;
        Farbe = "#888888";
    }

    public MandantId TenantId { get; private set; }

    public string Name { get; private set; }

    public string Farbe { get; private set; }

    public Kategorie Kategorie { get; private set; }

    public Alarmstufe Alarmstufe { get; private set; }

    public Alarmstufe? StufeNachrichten { get; private set; }

    public Alarmstufe? StufeEnde { get; private set; }

    public bool UebungsmodusKritisch { get; private set; }

    public bool Aufzeichnung { get; private set; }

    public bool Helikopter { get; private set; }

    public bool Einzelpersonen { get; private set; }

    public bool FuerAlleSichtbar { get; private set; }

    public bool Planungen { get; private set; }

    public Bezug Bezug { get; private set; }

    public string? Ton { get; private set; }

    public IReadOnlyList<string> FunktionenAus => _funktionenAus;

    public IReadOnlyList<Guid> GruppenAus => _gruppenAus;

    public IReadOnlyList<Guid> GruppenVorauswahl => _gruppenVorauswahl;

    public IReadOnlyList<Guid> Startrollen => _startrollen;

    public int Reihenfolge { get; private set; }

    public bool Aktiv { get; private set; }

    public bool Geloescht { get; private set; }

    /// <summary>Stufe neuer Nachrichten: eingestellt oder abgeleitet (leise bei leisen Alarmen, sonst normal).</summary>
    public Alarmstufe WirksameStufeNachrichten => StufeNachrichten ?? Abgeleitet();

    public Alarmstufe WirksameStufeEnde => StufeEnde ?? Abgeleitet();

    public static Result<Einsatztyp> Anlegen(EinsatztypDaten daten, int reihenfolge)
    {
        var typ = new Einsatztyp { Reihenfolge = reihenfolge };
        var ergebnis = typ.Aendern(daten);
        return ergebnis.IstErfolg ? typ : ergebnis.Fehler;
    }

    public Result Aendern(EinsatztypDaten daten)
    {
        ArgumentNullException.ThrowIfNull(daten);
        if (Text.Pflicht(daten.Name, NameMaxLaenge) is not { } name)
        {
            return Fehler.Validierung("einsatztyp.name_ungueltig", $"Der Name ist Pflicht und höchstens {NameMaxLaenge} Zeichen lang.");
        }

        if (!Domain.Farbe.IstGueltig(daten.Farbe))
        {
            return Fehler.Validierung("einsatztyp.farbe_ungueltig", "Die Farbe muss als #rrggbb angegeben sein.");
        }

        if (!Enum.IsDefined(daten.Kategorie) || !Enum.IsDefined(daten.Alarmstufe) || !Enum.IsDefined(daten.Bezug)
            || daten.StufeNachrichten is { } sn && !Enum.IsDefined(sn) || daten.StufeEnde is { } se && !Enum.IsDefined(se))
        {
            return Fehler.Validierung("einsatztyp.stufe_ungueltig", "Unbekannte Kategorie, Stufe oder Bezug.");
        }

        var ton = string.IsNullOrWhiteSpace(daten.Ton) ? null : daten.Ton.Trim();
        if (ton is not null && !Toene.IstGueltig(ton))
        {
            return Fehler.Validierung("einsatztyp.ton_ungueltig", "Unbekannter Ton.");
        }

        var funktionen = (daten.FunktionenAus ?? []).Distinct(StringComparer.Ordinal).ToList();
        if (funktionen.Any(f => !Funktionen.IstBekannt(f)))
        {
            return Fehler.Validierung("einsatztyp.funktion_unbekannt", "Unbekannte Funktion.");
        }

        Name = name;
        Farbe = daten.Farbe!.ToLowerInvariant();
        Kategorie = daten.Kategorie;
        // Sekundäreinsätze alarmieren nie (sie folgen einem Primäreinsatz); Primäreinsätze haben keinen Bezug.
        Alarmstufe = daten.Kategorie == Kategorie.Sekundaer ? Alarmstufe.Keine : daten.Alarmstufe;
        UebungsmodusKritisch = daten.Kategorie != Kategorie.Sekundaer && daten.UebungsmodusKritisch;
        Bezug = daten.Kategorie == Kategorie.Primaer ? Bezug.Kein : daten.Bezug;
        StufeNachrichten = daten.StufeNachrichten;
        StufeEnde = daten.StufeEnde;
        Aufzeichnung = daten.Aufzeichnung;
        Helikopter = daten.Helikopter;
        Einzelpersonen = daten.Einzelpersonen;
        FuerAlleSichtbar = daten.FuerAlleSichtbar;
        Planungen = daten.Planungen;
        Ton = ton;
        Aktiv = daten.Aktiv;
        Ersetzen(_funktionenAus, funktionen);
        var aus = (daten.GruppenAus ?? []).Distinct().ToList();
        Ersetzen(_gruppenAus, aus);
        Ersetzen(_gruppenVorauswahl, (daten.GruppenVorauswahl ?? []).Distinct().Where(g => !aus.Contains(g)));
        Ersetzen(_startrollen, (daten.Startrollen ?? []).Distinct());
        return Result.Erfolg();
    }

    /// <summary>Einstellungen dieses Typs als Vorlage für einen neuen (PHP: <c>copy_from</c>).</summary>
    public EinsatztypDaten AlsDaten() => new(
        Name, Farbe, Kategorie, Alarmstufe, StufeNachrichten, StufeEnde, UebungsmodusKritisch, Aufzeichnung, Helikopter,
        Einzelpersonen, FuerAlleSichtbar, Planungen, Bezug, Ton, [.. _funktionenAus], [.. _gruppenAus], [.. _gruppenVorauswahl],
        [.. _startrollen], Aktiv);

    public bool FunktionAn(string schluessel) => !_funktionenAus.Contains(schluessel);

    public void Einreihen(int reihenfolge) => Reihenfolge = reihenfolge;

    /// <summary>Löschen: bleibt als gelöscht stehen, damit bisherige Einsätze Name und Farbe behalten.</summary>
    public void Loeschen()
    {
        Geloescht = true;
        Aktiv = false;
    }

    /// <summary>Einsatzgruppe gelöscht: aus Auswahl und Vorauswahl entfernen.</summary>
    public void GruppeEntfernen(Guid gruppeId)
    {
        _gruppenAus.Remove(gruppeId);
        _gruppenVorauswahl.Remove(gruppeId);
    }

    public void RolleEntfernen(Guid rolleId) => _startrollen.Remove(rolleId);

    private Alarmstufe Abgeleitet() => Alarmstufe is Alarmstufe.Leise or Alarmstufe.Keine ? Alarmstufe.Leise : Alarmstufe.Normal;

    private static void Ersetzen<T>(List<T> liste, IEnumerable<T> neu)
    {
        var werte = neu.ToList();
        liste.Clear();
        liste.AddRange(werte);
    }
}
