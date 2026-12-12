namespace Swiftwater.Einsaetze.Domain;

/// <summary>
/// Status, Ziel und Eintreffzeit einer Teilnahme (ST-01, ST-03 bis ST-09). Die Statusliste und die Regeln stehen in der
/// Einsatzkonfiguration; hier liegt nur der Zustand der Person. Der Verlauf steht im Einsatzlog (Art «status»).
/// </summary>
public sealed partial class Teilnahme
{
    /// <summary>Code des Status (z. B. «travel», «site», «c_…») oder leer, wenn die Funktion aus ist.</summary>
    public string? Status { get; private set; }

    public DateTimeOffset? StatusSeit { get; private set; }

    /// <summary>Status vor «Im Wasser»; nach dem Ende der Wasserzeit gilt er wieder (ST-07).</summary>
    public string? StatusVorher { get; private set; }

    /// <summary>pls, posten, standort, markierung, punkt oder keins.</summary>
    public string? Zielart { get; private set; }

    /// <summary>Markierung oder fester Standort; leer bei «standort» = nächster fester Standort.</summary>
    public Guid? ZielId { get; private set; }

    /// <summary>Koordinaten des Ziels: bei «punkt» fest, sonst zuletzt aufgelöst (PLS, Posten und Standorte können wandern).</summary>
    public double? ZielBreite { get; private set; }

    public double? ZielLaenge { get; private set; }

    /// <summary>Bezeichnung des Ziels (Posten, Standort, Markierung oder Punkt aus dem Navigationsabsprung).</summary>
    public string? ZielName { get; private set; }

    /// <summary>Folgeziel nach dem Stützpunkt (ST-03, ST-04).</summary>
    public string? Folgezielart { get; private set; }

    public Guid? FolgezielId { get; private set; }

    /// <summary>Geglättete Geschwindigkeit in m/s.</summary>
    public double? Tempo { get; private set; }

    /// <summary>Erwartetes Eintreffen.</summary>
    public DateTimeOffset? Eta { get; private set; }

    /// <summary>luftlinie, schaetzung (Rückfallgeschwindigkeit), routing oder manuell.</summary>
    public string? EtaQuelle { get; private set; }

    /// <summary>Letzte Anfrage an den Routingdienst und der Standort dazu.</summary>
    public DateTimeOffset? RoutingZeit { get; private set; }

    public double? RoutingBreite { get; private set; }

    public double? RoutingLaenge { get; private set; }

    /// <summary>Status, die nicht als «vor Ort» zählen (ST-11); eigene Status zählen als vor Ort.</summary>
    public static readonly IReadOnlySet<string> NichtVorOrt = new HashSet<string>(StringComparer.Ordinal) { "travel", "base", "nopos", "lost", "relieved" };

    /// <summary>Erstes Eintreffen vor Ort (Status «site»), für die Ø Eintreffzeit (ST-11).</summary>
    public DateTimeOffset? Eingetroffen { get; private set; }

    /// <summary>Abgeschlossene Zeit vor Ort in Sekunden (ST-11); der laufende Abschnitt zählt ab <see cref="StatusSeit"/>.</summary>
    public double SekundenVorOrt { get; private set; }

    /// <summary>Gilt der Status als vor Ort?</summary>
    public static bool IstVorOrt(string? code) => !string.IsNullOrEmpty(code) && !NichtVorOrt.Contains(code);

    /// <summary>Zeit vor Ort bis <paramref name="bis"/> (Ende des Einsatzes bzw. jetzt).</summary>
    public TimeSpan VorOrt(DateTimeOffset bis)
    {
        var offen = IstVorOrt(Status) && StatusSeit is { } seit && bis > seit ? bis - seit : TimeSpan.Zero;
        return TimeSpan.FromSeconds(SekundenVorOrt) + offen;
    }

    /// <summary>Zeit vom ersten Einrücken bis zum Eintreffen, falls eingetroffen.</summary>
    public TimeSpan? Eintreffzeit => Eingetroffen is { } e && ErstAngenommen is { } a && e >= a ? e - a : null;

    private void VorOrtAbschliessen(DateTimeOffset jetzt)
    {
        if (IstVorOrt(Status) && StatusSeit is { } seit && jetzt > seit)
        {
            SekundenVorOrt += (jetzt - seit).TotalSeconds;
        }
    }

    /// <summary>Setzt den Status; gibt zurück, ob er sich geändert hat.</summary>
    public bool StatusSetzen(string code, DateTimeOffset jetzt)
    {
        if (Status == code)
        {
            return false;
        }

        VorOrtAbschliessen(jetzt);
        if (code == "site" && Eingetroffen is null)
        {
            Eingetroffen = jetzt;
        }

        Status = code;
        StatusSeit = jetzt;
        if (code is "site" or "base")
        {
            Eta = null;
            EtaQuelle = null;
        }

        return true;
    }

    /// <summary>«Im Wasser» setzen und den bisherigen Status merken (ST-07).</summary>
    public bool InsWasser(DateTimeOffset jetzt)
    {
        if (Status == "water")
        {
            return false;
        }

        StatusVorher = Status;
        return StatusSetzen("water", jetzt);
    }

    /// <summary>Nach dem Ende der Wasserzeit wieder den Status davor (ST-07).</summary>
    public bool AusDemWasser(DateTimeOffset jetzt)
    {
        if (Status != "water")
        {
            return false;
        }

        var vorher = StatusVorher is null or "water" ? "site" : StatusVorher;
        StatusVorher = null;
        return StatusSetzen(vorher, jetzt);
    }

    public void ZielSetzen(string art, Guid? id, double? breite, double? laenge, string? name, string? folgeart = null, Guid? folgeId = null)
    {
        Zielart = art;
        ZielId = id;
        ZielBreite = breite;
        ZielLaenge = laenge;
        ZielName = name;
        Folgezielart = folgeart;
        FolgezielId = folgeId;
        Eta = null;
        EtaQuelle = null;
        RoutingZeit = null;
        RoutingBreite = null;
        RoutingLaenge = null;
    }

    /// <summary>Weiter zum Folgeziel (Stützpunkt verlassen, ST-04).</summary>
    public bool ZumFolgeziel()
    {
        if (Folgezielart is not { } art)
        {
            return false;
        }

        ZielSetzen(art, FolgezielId, null, null, null);
        return true;
    }

    /// <summary>Aufgelöste Lage eines wandernden Ziels nachführen; gibt zurück, ob sie sich geändert hat.</summary>
    public bool ZielOrt(double? breite, double? laenge, string? name)
    {
        if (Zielart == "punkt" || (ZielBreite == breite && ZielLaenge == laenge && ZielName == name))
        {
            return false;
        }

        ZielBreite = breite;
        ZielLaenge = laenge;
        ZielName = name;
        return true;
    }

    public void ZielEntfernen() => ZielSetzen("keins", null, null, null, null);

    /// <summary>Geschwindigkeit aus zwei Standorten glätten (exponentiell, Anteil des neuen Werts 0.4).</summary>
    public void TempoMessen(double meter, double sekunden)
    {
        if (sekunden < 2 || sekunden > 600 || !double.IsFinite(meter))
        {
            return;
        }

        var v = Math.Min(meter / sekunden, 70);
        Tempo = Tempo is { } alt ? (alt * 0.6) + (v * 0.4) : v;
    }

    public void EtaSetzen(DateTimeOffset? eta, string? quelle)
    {
        Eta = eta;
        EtaQuelle = eta is null ? null : quelle;
    }

    public void Geroutet(DateTimeOffset jetzt, double breite, double laenge)
    {
        RoutingZeit = jetzt;
        RoutingBreite = breite;
        RoutingLaenge = laenge;
    }

    /// <summary>Status und Ziel beim Austritt oder bei der Anonymisierung entfernen (ST-12).</summary>
    public void StatusLoeschen()
    {
        Status = null;
        StatusSeit = null;
        StatusVorher = null;
        Tempo = null;
        ZielSetzen("keins", null, null, null, null);
        Zielart = null;
    }
}
