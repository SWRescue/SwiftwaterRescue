using Swiftwater.SharedKernel;

namespace Swiftwater.Einsatzkonfiguration.Domain;

/// <summary>
/// Einstellungen der Organisation für alle Einsätze: Vorgabe-Ton (EI-04) und wer Nachrichten senden und lesen darf.
/// Eine Zeile je Mandant; sie markiert auch, dass die Startwerte (Einsatztypen, Einrückoptionen, Spezialrollen)
/// angelegt sind, damit gelöschte Startwerte nicht wiederkommen.
/// </summary>
public sealed class Einsatzeinstellungen : Entity<Guid>, IMandantGebunden
{
    private Einsatzeinstellungen()
        : base(Guid.CreateVersion7())
    {
        StandardTon = Toene.Vorgabe;
        NachrichtenOhneRolle = true;
    }

    public MandantId TenantId { get; private set; }

    /// <summary>Ton kritischer Alarme, wenn der Einsatztyp keinen eigenen hat.</summary>
    public string StandardTon { get; private set; }

    /// <summary>Personen ohne Spezialrolle dürfen Nachrichten senden.</summary>
    public bool NachrichtenOhneRolle { get; private set; }

    /// <summary>Alle angemeldeten Personen dürfen die Nachrichten laufender Einsätze lesen, nicht nur Teilnehmende.</summary>
    public bool AlleNachrichtenLesen { get; private set; }

    /// <summary>Statusmeldungen und Eintreffzeit (ST-01 bis ST-09).</summary>
    public Statusvorgaben Status { get; private set; } = Statusvorgaben.Vorgabe;

    public static Einsatzeinstellungen Standard() => new();

    public Result Aendern(string? standardTon, bool nachrichtenOhneRolle, bool alleNachrichtenLesen)
    {
        if (!Toene.IstGueltig(standardTon))
        {
            return Fehler.Validierung("einsatzeinstellungen.ton_ungueltig", "Unbekannter Ton.");
        }

        StandardTon = standardTon!;
        NachrichtenOhneRolle = nachrichtenOhneRolle;
        AlleNachrichtenLesen = alleNachrichtenLesen;
        return Result.Erfolg();
    }

    public void StatusSetzen(Statusvorgaben status) => Status = status;
}
