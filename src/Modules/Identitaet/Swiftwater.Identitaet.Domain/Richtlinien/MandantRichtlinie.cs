using Swiftwater.SharedKernel;

namespace Swiftwater.Identitaet.Domain.Richtlinien;

/// <summary>
/// Regeln einer Organisation für die Anmeldung ihrer Mitglieder: Passwortregeln (KO-10) und ob die
/// Zwei-Faktor-Anmeldung verlangt ist (KO-14). Liegt im Katalog, weil für ein Konto die strengste
/// Regel aller seiner Organisationen gilt, auch solcher mit eigener Datenbank.
/// </summary>
[Mandantenuebergreifend("Regeln je Organisation, die für ein Konto über alle seine Organisationen zusammengefasst werden")]
public sealed class MandantRichtlinie : Entity<MandantId>
{
    private readonly List<string> _verboteneBegriffe = [];

    private MandantRichtlinie(MandantId mandantId)
        : base(mandantId) => RegelnSetzen(Passwortregeln.Standard);

    // Für EF Core
    private MandantRichtlinie()
        : base(default)
    {
    }

    public int MinLaenge { get; private set; }

    public int Zeichenarten { get; private set; }

    public bool NichtBenutzername { get; private set; }

    public bool KeinHaeufiges { get; private set; }

    public bool BeiAnmeldungPruefen { get; private set; }

    public IReadOnlyList<string> VerboteneBegriffe => _verboteneBegriffe;

    public bool ZweiFaktorVerlangt { get; private set; }

    public Passwortregeln Regeln =>
        new(MinLaenge, Zeichenarten, NichtBenutzername, KeinHaeufiges, BeiAnmeldungPruefen, [.. _verboteneBegriffe]);

    public static MandantRichtlinie Standard(MandantId mandantId) => new(mandantId);

    public void RegelnSetzen(Passwortregeln regeln)
    {
        ArgumentNullException.ThrowIfNull(regeln);
        var bereinigt = regeln.Bereinigt();
        MinLaenge = bereinigt.MinLaenge;
        Zeichenarten = bereinigt.Zeichenarten;
        NichtBenutzername = bereinigt.NichtBenutzername;
        KeinHaeufiges = bereinigt.KeinHaeufiges;
        BeiAnmeldungPruefen = bereinigt.BeiAnmeldungPruefen;
        _verboteneBegriffe.Clear();
        _verboteneBegriffe.AddRange(bereinigt.VerboteneBegriffe);
    }

    public void ZweiFaktorVerlangen(bool wert) => ZweiFaktorVerlangt = wert;

    /// <summary>Direktanruf (EK-10): Nummer bei den Einsatzkräften anzeigen.</summary>
    public bool TelefonAnzeigen { get; private set; }

    /// <summary>Knopf «Anrufen».</summary>
    public bool TelefonAnrufen { get; private set; } = true;

    /// <summary>Jede Person pflegt ihre Nummer selbst im Profil; sonst nur die Benutzerverwaltung.</summary>
    public bool TelefonSelbst { get; private set; } = true;

    /// <summary>Nummern nur für die Einsatzleitung statt für alle Teilnehmenden.</summary>
    public bool TelefonNurLeitung { get; private set; }

    public void DirektanrufSetzen(bool anzeigen, bool anrufen, bool selbst, bool nurLeitung)
    {
        TelefonAnzeigen = anzeigen;
        TelefonAnrufen = anrufen;
        TelefonSelbst = selbst;
        TelefonNurLeitung = nurLeitung;
    }
}
