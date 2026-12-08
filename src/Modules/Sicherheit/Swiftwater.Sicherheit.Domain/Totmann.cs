using Swiftwater.SharedKernel;

namespace Swiftwater.Sicherheit.Domain;

/// <summary>Art der Totmann-Meldung.</summary>
public enum Totmannart
{
    /// <summary>Keine Bewegung (TM-02).</summary>
    Stillstand,

    /// <summary>Kein Standort mehr (TM-05).</summary>
    Verloren,
}

/// <summary>Warum eine Totmann-Meldung endet (TM-06).</summary>
public enum Totmannende
{
    Ok,
    Leitung,
    Bewegung,
    Kontakt,
    Notruf,
    Aus,
    Austritt,
}

/// <summary>Eine Totmann-Meldung mit letztem Standort (TM-01 bis TM-09).</summary>
public sealed class Totmannmeldung : Entity<Guid>, IMandantGebunden
{
    private Totmannmeldung(Guid id, Guid einsatzId, Guid kontoId, Totmannart art, DateTimeOffset beginn, double? breite, double? laenge, DateTimeOffset? standortZeit)
        : base(id)
    {
        EinsatzId = einsatzId;
        KontoId = kontoId;
        Art = art;
        Beginn = beginn;
        Breite = breite;
        Laenge = laenge;
        StandortZeit = standortZeit;
    }

    // Für EF Core
    private Totmannmeldung()
        : this(Guid.Empty, Guid.Empty, Guid.Empty, Totmannart.Stillstand, default, null, null, null)
    {
    }

    public MandantId TenantId { get; private set; }

    public Guid EinsatzId { get; private set; }

    public Guid KontoId { get; private set; }

    public Totmannart Art { get; private set; }

    public DateTimeOffset Beginn { get; private set; }

    public double? Breite { get; private set; }

    public double? Laenge { get; private set; }

    public DateTimeOffset? StandortZeit { get; private set; }

    /// <summary>Ohne Antwort an die Einsatzleitung gemeldet (TM-03).</summary>
    public DateTimeOffset? Eskaliert { get; private set; }

    /// <summary>Ausgelöster Notruf (TM-04).</summary>
    public Guid? NotrufId { get; private set; }

    public DateTimeOffset? Ende { get; private set; }

    public Guid? BeendetVon { get; private set; }

    public Totmannende? Grund { get; private set; }

    public bool Offen => Ende is null;

    public static Totmannmeldung Neu(Guid einsatzId, Guid kontoId, Totmannart art, DateTimeOffset jetzt, double? breite, double? laenge, DateTimeOffset? standortZeit) =>
        new(Guid.CreateVersion7(), einsatzId, kontoId, art, jetzt, breite, laenge, standortZeit);

    public void StandortNachfuehren(double breite, double laenge, DateTimeOffset zeit)
    {
        Breite = breite;
        Laenge = laenge;
        StandortZeit = zeit;
    }

    public void Eskalieren(DateTimeOffset jetzt) => Eskaliert ??= jetzt;

    public void NotrufSetzen(Guid notrufId) => NotrufId = notrufId;

    public bool Beenden(Guid? kontoId, Totmannende grund, DateTimeOffset jetzt)
    {
        if (!Offen)
        {
            return false;
        }

        Ende = jetzt;
        BeendetVon = kontoId;
        Grund = grund;
        return true;
    }
}

/// <summary>Zustand einer Einsatzkraft für Totmann und automatische Wasserzeit; eine Zeile je Einsatz und Person.</summary>
public sealed class Einsatzkraftzustand : Entity<Guid>, IMandantGebunden
{
    private Einsatzkraftzustand(Guid id, Guid einsatzId, Guid kontoId)
        : base(id)
    {
        EinsatzId = einsatzId;
        KontoId = kontoId;
    }

    // Für EF Core
    private Einsatzkraftzustand()
        : this(Guid.Empty, Guid.Empty, Guid.Empty)
    {
    }

    public MandantId TenantId { get; private set; }

    public Guid EinsatzId { get; private set; }

    public Guid KontoId { get; private set; }

    /// <summary>Im Einsatz gesetzter Kälteschutz (durch die Person oder die Einsatzleitung, WZT-10).</summary>
    public string? Kaelteschutz { get; private set; }

    /// <summary>Ort und Zeit der letzten Bewegung (Anker des Stillstands).</summary>
    public double? AnkerBreite { get; private set; }

    public double? AnkerLaenge { get; private set; }

    public DateTimeOffset? AnkerZeit { get; private set; }

    /// <summary>Überwacht seit (Totmann).</summary>
    public DateTimeOffset? UeberwachtSeit { get; private set; }

    /// <summary>Seit wann nahe am Wasser ohne Fahrzeug (automatische Wasserzeit).</summary>
    public DateTimeOffset? NahSeit { get; private set; }

    /// <summary>Seit wann weg vom Wasser während einer automatischen Wasserzeit.</summary>
    public DateTimeOffset? WegSeit { get; private set; }

    public static Einsatzkraftzustand Neu(Guid einsatzId, Guid kontoId) => new(Guid.CreateVersion7(), einsatzId, kontoId);

    public void KaelteschutzSetzen(string wert) => Kaelteschutz = wert;

    /// <summary>Standort verarbeiten; true = Bewegung über dem Schwellwert (oder erste Meldung).</summary>
    public bool Standort(double breite, double laenge, double? genauigkeit, bool bewegungGemeldet, Totmannvorgaben v, DateTimeOffset jetzt)
    {
        var schwelle = Math.Max(v.StillM, Math.Min(genauigkeit ?? 0, 100));
        var bewegt = AnkerZeit is null || AnkerBreite is not { } b || AnkerLaenge is not { } l
            || Ort.Distanz(b, l, breite, laenge) > schwelle || (v.Bewegung && bewegungGemeldet);
        if (bewegt)
        {
            AnkerBreite = breite;
            AnkerLaenge = laenge;
            AnkerZeit = jetzt;
        }

        return bewegt;
    }

    /// <summary>Stillstand beginnt neu (nach «OK» oder Kontakt durch die Einsatzleitung).</summary>
    public void Bewegt(DateTimeOffset jetzt) => AnkerZeit = jetzt;

    public void Ueberwachung(bool an, DateTimeOffset jetzt) => UeberwachtSeit = an ? UeberwachtSeit ?? jetzt : null;

    /// <summary>Nähe zum Wasser nachführen (WZT-07). Gibt «start», «stopp» oder null zurück.</summary>
    public string? Wasser(bool nahe, bool laeuftAutomatisch, bool laeuft, Wasserzeitvorgaben v, DateTimeOffset jetzt)
    {
        if (nahe)
        {
            WegSeit = null;
            NahSeit ??= jetzt;
            return !laeuft && jetzt - NahSeit.Value >= TimeSpan.FromSeconds(v.AutomatischS) ? "start" : null;
        }

        NahSeit = null;
        if (!laeuftAutomatisch)
        {
            WegSeit = null;
            return null;
        }

        WegSeit ??= jetzt;
        return jetzt - WegSeit.Value >= TimeSpan.FromSeconds(v.StoppS) ? "stopp" : null;
    }

    public void WasserZuruecksetzen()
    {
        NahSeit = null;
        WegSeit = null;
    }
}

/// <summary>Wassertemperatur und Prüfstand je Einsatz.</summary>
public sealed class Einsatzsicherheit : Entity<Guid>, IMandantGebunden
{
    private Einsatzsicherheit(Guid einsatzId)
        : base(einsatzId)
    {
    }

    // Für EF Core
    private Einsatzsicherheit()
        : this(Guid.Empty)
    {
    }

    public MandantId TenantId { get; private set; }

    /// <summary>Von der Einsatzleitung gesetzt (WZT-04).</summary>
    public double? GradManuell { get; private set; }

    public DateTimeOffset? GradManuellZeit { get; private set; }

    /// <summary>Von der nächsten Messstation (WZT-11).</summary>
    public double? GradGemessen { get; private set; }

    public string? Station { get; private set; }

    public DateTimeOffset? Messzeit { get; private set; }

    /// <summary>Letzter erfolgreicher Abruf der Messstation.</summary>
    public DateTimeOffset? Abgerufen { get; private set; }

    /// <summary>Letzter Versuch (auch ohne Erfolg).</summary>
    public DateTimeOffset? Versucht { get; private set; }

    /// <summary>Letzte Prüfung von Warnungen und Totmann (Sperre gegen gleichzeitige Prüfungen).</summary>
    public DateTimeOffset? Geprueft { get; private set; }

    /// <summary>Geltende Temperatur: von Hand vor gemessen.</summary>
    public double? Grad => GradManuell ?? GradGemessen;

    public static Einsatzsicherheit Neu(Guid einsatzId) => new(einsatzId);

    public Result GradSetzen(double? grad, DateTimeOffset jetzt)
    {
        if (grad is { } g && (!double.IsFinite(g) || g is < -2 or > 35))
        {
            return Fehler.Validierung("sicherheit.temperatur", "Die Wassertemperatur muss zwischen −2 und 35 °C liegen.");
        }

        GradManuell = grad is { } x ? Math.Round(x, 1) : null;
        GradManuellZeit = grad is null ? null : jetzt;
        return Result.Erfolg();
    }

    /// <summary>Abruf fällig: erfolgreich nach 10 Minuten, nach einem Fehlschlag nach einer Minute.</summary>
    public bool AbrufFaellig(DateTimeOffset jetzt) =>
        (Abgerufen is null || jetzt - Abgerufen.Value >= TimeSpan.FromMinutes(10)) && (Versucht is null || jetzt - Versucht.Value >= TimeSpan.FromMinutes(1));

    /// <summary>Messwert übernehmen; true, wenn sich die Temperatur geändert hat.</summary>
    public bool Gemessen(bool erreichbar, double? grad, string? station, DateTimeOffset? messzeit, DateTimeOffset jetzt)
    {
        Versucht = jetzt;
        if (!erreichbar)
        {
            return false;
        }

        Abgerufen = jetzt;
        var geaendert = grad != GradGemessen;
        GradGemessen = grad;
        Station = station;
        Messzeit = messzeit;
        return geaendert;
    }

    /// <summary>Prüfung höchstens alle 5 Sekunden.</summary>
    public bool PruefungFaellig(DateTimeOffset jetzt)
    {
        if (Geprueft is { } g && jetzt - g < TimeSpan.FromSeconds(5))
        {
            return false;
        }

        Geprueft = jetzt;
        return true;
    }
}
