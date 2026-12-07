using Swiftwater.Identitaet.Domain.Konten;
using Swiftwater.SharedKernel;

namespace Swiftwater.Identitaet.Domain.Einmaltokens;

public enum EinmaltokenZweck
{
    PasswortZuruecksetzen = 1,
}

/// <summary>Einmal gültiger Token mit Ablauf, z. B. im Link «Passwort vergessen»; nur als Hash gespeichert.</summary>
[Mandantenuebergreifend("Gehört zu einem Konto, nicht zu einer Organisation")]
public sealed class Einmaltoken : Entity<Guid>
{
    public static readonly TimeSpan PasswortGueltigkeit = TimeSpan.FromHours(1);

    private Einmaltoken(KontoId kontoId, EinmaltokenZweck zweck, byte[] hash, DateTimeOffset jetzt, TimeSpan gueltigkeit)
        : base(Guid.CreateVersion7())
    {
        KontoId = kontoId;
        Zweck = zweck;
        Hash = hash;
        ErstelltAm = jetzt;
        GueltigBis = jetzt + gueltigkeit;
    }

    // Für EF Core
    private Einmaltoken()
        : base(Guid.Empty) => Hash = [];

    public KontoId KontoId { get; private set; }

    public EinmaltokenZweck Zweck { get; private set; }

    public byte[] Hash { get; private set; }

    public DateTimeOffset ErstelltAm { get; private set; }

    public DateTimeOffset GueltigBis { get; private set; }

    public DateTimeOffset? VerwendetAm { get; private set; }

    public static Einmaltoken PasswortZuruecksetzen(KontoId kontoId, byte[] hash, DateTimeOffset jetzt) =>
        new(kontoId, EinmaltokenZweck.PasswortZuruecksetzen, hash, jetzt, PasswortGueltigkeit);

    public bool IstGueltig(DateTimeOffset jetzt) => VerwendetAm is null && GueltigBis > jetzt;

    public void Verwenden(DateTimeOffset jetzt) => VerwendetAm ??= jetzt;
}
