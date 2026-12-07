using Swiftwater.Identitaet.Domain.Konten;
using Swiftwater.SharedKernel;

namespace Swiftwater.Identitaet.Domain.Sitzungen;

public enum Geraeteart
{
    Browser = 1,
    App = 2,
}

/// <summary>
/// Anmeldung eines Kontos auf einem Gerät (ADR 0005, KO-08). Der Erneuerungstoken liegt nur als Hash vor
/// (KO-13) und wechselt bei jeder Erneuerung. Wird ein bereits ersetzter Token später nochmals verwendet,
/// war er vermutlich gestohlen: Die Sitzung endet.
/// </summary>
[Mandantenuebergreifend("Sitzung eines Kontos, gilt für alle seine Organisationen")]
public sealed class Sitzung : Entity<Guid>
{
    public const int GeraetMaxLaenge = 200;
    public const int AppVersionMaxLaenge = 50;
    public const int PushKennungMaxLaenge = 500;

    /// <summary>KO-13: Browser verfallen nach 90 Tagen ohne Verwendung.</summary>
    public static readonly TimeSpan BrowserVerfall = TimeSpan.FromDays(90);

    /// <summary>KO-13: Apps nach 180 Tagen, ausser sie sind für Push angemeldet.</summary>
    public static readonly TimeSpan AppVerfall = TimeSpan.FromDays(180);

    /// <summary>
    /// So lange gilt der eben ersetzte Token noch als «gleichzeitig erneuert» statt als gestohlen
    /// (zwei Anfragen kurz nacheinander, z. B. zwei Tabs).
    /// </summary>
    public static readonly TimeSpan Gnadenfrist = TimeSpan.FromSeconds(60);

    private Sitzung(KontoId kontoId, Geraeteart art, string? geraet, string? appVersion, byte[] tokenHash, DateTimeOffset jetzt)
        : base(Guid.CreateVersion7())
    {
        KontoId = kontoId;
        Art = art;
        Geraet = Kuerzen(geraet, GeraetMaxLaenge);
        AppVersion = Kuerzen(appVersion, AppVersionMaxLaenge);
        TokenHash = tokenHash;
        ErstelltAm = jetzt;
        ZuletztVerwendetAm = jetzt;
        ErneuertAm = jetzt;
    }

    // Für EF Core
    private Sitzung()
        : base(Guid.Empty) => TokenHash = [];

    public KontoId KontoId { get; private set; }

    public Geraeteart Art { get; private set; }

    public string? Geraet { get; private set; }

    public string? AppVersion { get; private set; }

    /// <summary>Kennung für Push (ab Etappe 4); eine Sitzung mit Push verfällt nicht (KO-13).</summary>
    public string? PushKennung { get; private set; }

    public byte[] TokenHash { get; private set; }

    public byte[]? VorherigerTokenHash { get; private set; }

    public DateTimeOffset ErstelltAm { get; private set; }

    public DateTimeOffset ZuletztVerwendetAm { get; private set; }

    public DateTimeOffset ErneuertAm { get; private set; }

    public DateTimeOffset? BeendetAm { get; private set; }

    public static Sitzung Beginnen(KontoId kontoId, Geraeteart art, string? geraet, string? appVersion, byte[] tokenHash, DateTimeOffset jetzt) =>
        new(kontoId, art, geraet, appVersion, tokenHash, jetzt);

    public bool IstGueltig(DateTimeOffset jetzt) => BeendetAm is null && !IstVerfallen(jetzt);

    public bool IstVerfallen(DateTimeOffset jetzt) => Art switch
    {
        Geraeteart.App when PushKennung is not null => false,
        Geraeteart.App => ZuletztVerwendetAm + AppVerfall <= jetzt,
        _ => ZuletztVerwendetAm + BrowserVerfall <= jetzt,
    };

    public void Erneuern(byte[] neuerHash, DateTimeOffset jetzt)
    {
        VorherigerTokenHash = TokenHash;
        TokenHash = neuerHash;
        ErneuertAm = jetzt;
        ZuletztVerwendetAm = jetzt;
    }

    /// <summary>Ob ein eben ersetzter Token noch innerhalb der Gnadenfrist vorgezeigt wurde.</summary>
    public bool InGnadenfrist(DateTimeOffset jetzt) => ErneuertAm + Gnadenfrist > jetzt;

    public void Beenden(DateTimeOffset jetzt) => BeendetAm ??= jetzt;

    public void PushKennungSetzen(string? kennung) => PushKennung = Kuerzen(kennung, PushKennungMaxLaenge);

    private static string? Kuerzen(string? wert, int laenge) =>
        string.IsNullOrWhiteSpace(wert) ? null : wert.Trim() is var w && w.Length > laenge ? w[..laenge] : wert.Trim();
}
