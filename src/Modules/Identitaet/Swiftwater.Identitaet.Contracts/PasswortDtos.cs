namespace Swiftwater.Identitaet.Contracts;

/// <summary>Eigenes Passwort ändern; das aktuelle ist nötig (KO-02).</summary>
/// <param name="Aktuell">Aktuelles Passwort.</param>
/// <param name="Neu">Neues Passwort.</param>
/// <param name="AndereAbmelden">Alle anderen Browser und Apps abmelden (KO-08, Standard ja); die eigene Sitzung bleibt.</param>
public sealed record PasswortAendernAnfrage(string Aktuell, string Neu, bool AndereAbmelden = true);

/// <summary>«Passwort vergessen»: Link per E-Mail, falls das Konto eine Adresse hat. Die Antwort verrät nicht, ob es das Konto gibt.</summary>
/// <param name="AnmeldenameOderEmail">Anmeldename oder E-Mail-Adresse.</param>
public sealed record PasswortVergessenAnfrage(string AnmeldenameOderEmail);

/// <summary>Neues Passwort mit dem Token aus dem Link der E-Mail.</summary>
public sealed record PasswortNeuAnfrage(string Token, string Neu);

/// <summary>Administrator setzt ein Passwort zurück; die Person muss beim nächsten Anmelden ein eigenes setzen (KO-03).</summary>
/// <param name="Passwort">Vorläufiges Passwort.</param>
public sealed record PasswortZuruecksetzenAnfrage(string Passwort);

/// <summary>Geltende Passwortregeln (KO-10), ohne die verbotenen Begriffe selbst.</summary>
/// <param name="MinLaenge">Mindestlänge.</param>
/// <param name="Zeichenarten">Nötige Zeichenarten (0 bis 4).</param>
/// <param name="NichtBenutzername">Nicht der Anmeldename.</param>
/// <param name="KeinHaeufiges">Keine häufigen Passwörter.</param>
/// <param name="HatVerboteneBegriffe">Es gibt verbotene Begriffe.</param>
public sealed record PasswortregelnDto(int MinLaenge, int Zeichenarten, bool NichtBenutzername, bool KeinHaeufiges, bool HatVerboteneBegriffe);

/// <summary>Regeln einer Organisation für die Anmeldung ihrer Mitglieder (KO-10, KO-14).</summary>
/// <param name="MinLaenge">Mindestlänge (4 bis 128).</param>
/// <param name="Zeichenarten">Nötige Zeichenarten (0 bis 4).</param>
/// <param name="NichtBenutzername">Nicht der Anmeldename.</param>
/// <param name="KeinHaeufiges">Keine häufigen Passwörter.</param>
/// <param name="BeiAnmeldungPruefen">Bestehende Passwörter bei der Anmeldung prüfen und bei Bedarf Wechsel verlangen.</param>
/// <param name="VerboteneBegriffe">Eigene verbotene Begriffe (je mindestens 3 Zeichen).</param>
/// <param name="ZweiFaktorVerlangt">Mitglieder müssen die Zwei-Faktor-Anmeldung einrichten.</param>
public sealed record RichtlinieDto(
    int MinLaenge,
    int Zeichenarten,
    bool NichtBenutzername,
    bool KeinHaeufiges,
    bool BeiAnmeldungPruefen,
    IReadOnlyList<string> VerboteneBegriffe,
    bool ZweiFaktorVerlangt);
