using Swiftwater.SharedKernel;

namespace Swiftwater.Dokumente.Domain;

/// <summary>Vorschlag einer Einsatzkraft an die Redaktion (DO-07): neuer Eintrag, neue Version oder Hinweis.</summary>
public sealed class Vorschlag : Entity<Guid>, IMandantGebunden
{
    public const string NeuerEintrag = "neu";
    public const string Version = "version";
    public const string Hinweis = "hinweis";
    public const string Offen = "offen";
    public const string Uebernommen = "uebernommen";
    public const string Abgelehnt = "abgelehnt";
    public const string Erledigt = "erledigt";
    public const int OffenMax = 10;
    public const int TextMax = 4000;

    private Vorschlag(Guid id)
        : base(id)
    {
        Art = Hinweis;
        Titel = string.Empty;
        Text = string.Empty;
        Stand = Offen;
    }

    // Für EF Core
    private Vorschlag()
        : this(Guid.Empty)
    {
    }

    public MandantId TenantId { get; private set; }

    public Guid OrdnerId { get; private set; }

    public Guid? DokumentId { get; private set; }

    public Guid KontoId { get; private set; }

    public string Art { get; private set; }

    public string Titel { get; private set; }

    public string Text { get; private set; }

    public string? Dateiname { get; private set; }

    public string? Inhaltstyp { get; private set; }

    public long? Groesse { get; private set; }

    public string Stand { get; private set; }

    public string? Antwort { get; private set; }

    public DateTimeOffset Erstellt { get; private set; }

    public DateTimeOffset? Bearbeitet { get; private set; }

    public Guid? BearbeitetVon { get; private set; }

    public static Result<Vorschlag> Neu(Guid ordnerId, Guid? dokumentId, Guid kontoId, string art, string? titel, string? text, DateTimeOffset jetzt)
    {
        if (art is not (NeuerEintrag or Version or Hinweis) || (art != NeuerEintrag && dokumentId is null))
        {
            return Fehler.Validierung("dokumente.vorschlag_art", "Art des Vorschlags: neuer Eintrag, neue Version oder Hinweis zu einem Eintrag.");
        }

        var t = (titel ?? string.Empty).Trim();
        var x = (text ?? string.Empty).Trim();
        if (t.Length > Dokument.TitelMax || x.Length > TextMax || (t.Length == 0 && x.Length == 0))
        {
            return Fehler.Validierung("dokumente.vorschlag_text", "Titel oder Text angeben (Titel höchstens 150, Text höchstens 4000 Zeichen).");
        }

        return new Vorschlag(Guid.CreateVersion7())
        {
            OrdnerId = ordnerId,
            DokumentId = dokumentId,
            KontoId = kontoId,
            Art = art,
            Titel = t,
            Text = x,
            Erstellt = jetzt,
        };
    }

    public void DateiAnhaengen(string dateiname, string inhaltstyp, long groesse)
    {
        Dateiname = dateiname;
        Inhaltstyp = inhaltstyp;
        Groesse = groesse;
    }

    /// <summary>Die Redaktion übernimmt, lehnt (mit Begründung) ab oder markiert als erledigt.</summary>
    public Result Bearbeiten(string stand, string? antwort, Guid von, DateTimeOffset jetzt)
    {
        if (Stand != Offen)
        {
            return Fehler.Konflikt("dokumente.vorschlag_bearbeitet", "Der Vorschlag ist bereits bearbeitet.");
        }

        var a = (antwort ?? string.Empty).Trim();
        if (stand is not (Uebernommen or Abgelehnt or Erledigt) || (stand == Abgelehnt && a.Length == 0) || a.Length > TextMax)
        {
            return Fehler.Validierung("dokumente.vorschlag_antwort", "Eine Ablehnung braucht eine Begründung.");
        }

        Stand = stand;
        Antwort = a.Length == 0 ? null : a;
        Bearbeitet = jetzt;
        BearbeitetVon = von;
        return Result.Erfolg();
    }
}

/// <summary>Freigabe eines Eintrags an Externe ohne Konto im Einsatz (DO-11).</summary>
public sealed class Externfreigabe : Entity<Guid>, IMandantGebunden
{
    private Externfreigabe(Guid id)
        : base(id) => TokenHash = string.Empty;

    // Für EF Core
    private Externfreigabe()
        : this(Guid.Empty)
    {
    }

    public MandantId TenantId { get; private set; }

    public Guid EinsatzId { get; private set; }

    public Guid DokumentId { get; private set; }

    /// <summary>Hash des Link-Tokens.</summary>
    public string TokenHash { get; private set; }

    public bool Herunterladen { get; private set; }

    public int ProStunde { get; private set; }

    public int Abrufe { get; private set; }

    public DateTimeOffset Fenster { get; private set; }

    public int FensterAbrufe { get; private set; }

    public DateTimeOffset Erstellt { get; private set; }

    public Guid Von { get; private set; }

    public DateTimeOffset? Zurueckgenommen { get; private set; }

    public bool Gueltig => Zurueckgenommen is null;

    public static Result<Externfreigabe> Neu(Guid einsatzId, Guid dokumentId, string tokenHash, bool herunterladen, int proStunde, Guid von, DateTimeOffset jetzt)
    {
        if (proStunde is < 1 or > 1000)
        {
            return Fehler.Validierung("dokumente.extern_abrufe", "Abrufe je Stunde: 1 bis 1000.");
        }

        return new Externfreigabe(Guid.CreateVersion7())
        {
            EinsatzId = einsatzId,
            DokumentId = dokumentId,
            TokenHash = tokenHash,
            Herunterladen = herunterladen,
            ProStunde = proStunde,
            Von = von,
            Erstellt = jetzt,
            Fenster = jetzt,
        };
    }

    /// <summary>Zählt einen Abruf; falsch, wenn die Grenze je Stunde erreicht ist.</summary>
    public bool Abrufen(DateTimeOffset jetzt)
    {
        if (jetzt - Fenster >= TimeSpan.FromHours(1))
        {
            Fenster = jetzt;
            FensterAbrufe = 0;
        }

        if (FensterAbrufe >= ProStunde)
        {
            return false;
        }

        FensterAbrufe++;
        Abrufe++;
        return true;
    }

    public void Zuruecknehmen(DateTimeOffset jetzt) => Zurueckgenommen ??= jetzt;
}
