using Swiftwater.SharedKernel;

namespace Swiftwater.Einsaetze.Domain;

/// <summary>Gerät bzw. Browser, das Push-Nachrichten über Firebase Cloud Messaging erhält (EI-03, ADR 0019).</summary>
[Mandantenuebergreifend("Ein Gerät gehört dem Konto und erhält Meldungen aus allen Organisationen der Person")]
public sealed class PushGeraet : Entity<Guid>
{
    public const int TokenMaxLaenge = 4096;

    private PushGeraet(Guid id)
        : base(id)
    {
        Token = string.Empty;
        Plattform = string.Empty;
    }

    // Für EF Core
    private PushGeraet()
        : this(Guid.Empty)
    {
    }

    public Guid KontoId { get; private set; }

    public Guid? SitzungId { get; private set; }

    public string Token { get; private set; }

    /// <summary>Web, Android oder Ios.</summary>
    public string Plattform { get; private set; }

    public DateTimeOffset Aktualisiert { get; private set; }

    public static Result<PushGeraet> Anmelden(Guid kontoId, Guid? sitzungId, string? token, string? plattform, DateTimeOffset jetzt)
    {
        if (Pruefen.Pflicht(token, TokenMaxLaenge) is not { } t)
        {
            return Fehler.Validierung("push.token_ungueltig", "Ungültiges Push-Token.");
        }

        if (plattform is not ("Web" or "Android" or "Ios"))
        {
            return Fehler.Validierung("push.plattform_ungueltig", "Plattform Web, Android oder Ios.");
        }

        return new PushGeraet(Guid.CreateVersion7()) { KontoId = kontoId, SitzungId = sitzungId, Token = t, Plattform = plattform, Aktualisiert = jetzt };
    }

    /// <summary>Das Token wechselt das Konto (anderer Benutzer am selben Gerät) oder wird aufgefrischt.</summary>
    public void Uebernehmen(Guid kontoId, Guid? sitzungId, DateTimeOffset jetzt)
    {
        KontoId = kontoId;
        SitzungId = sitzungId;
        Aktualisiert = jetzt;
    }
}
