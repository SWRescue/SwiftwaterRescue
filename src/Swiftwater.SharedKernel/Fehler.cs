namespace Swiftwater.SharedKernel;

/// <summary>Art eines fachlichen Fehlers. Die API leitet daraus den HTTP-Status ab.</summary>
public enum FehlerArt
{
    Validierung,
    NichtGefunden,
    Konflikt,
    NichtAngemeldet,
    Verboten,
    ZuViele,
    Unerwartet,
}

/// <summary>
/// Fachlicher Fehler als Wert statt Ausnahme. <see cref="Code"/> ist stabil und dient
/// der Übersetzung in der Oberfläche (z. B. <c>einsatz.nicht_gefunden</c>).
/// </summary>
public sealed record Fehler(string Code, string Beschreibung, FehlerArt Art)
{
    public static Fehler Validierung(string code, string beschreibung) => new(code, beschreibung, FehlerArt.Validierung);

    public static Fehler NichtGefunden(string code, string beschreibung) => new(code, beschreibung, FehlerArt.NichtGefunden);

    public static Fehler Konflikt(string code, string beschreibung) => new(code, beschreibung, FehlerArt.Konflikt);

    public static Fehler NichtAngemeldet(string code, string beschreibung) => new(code, beschreibung, FehlerArt.NichtAngemeldet);

    public static Fehler Verboten(string code, string beschreibung) => new(code, beschreibung, FehlerArt.Verboten);

    public static Fehler ZuViele(string code, string beschreibung) => new(code, beschreibung, FehlerArt.ZuViele);

    public static Fehler Unerwartet(string code, string beschreibung) => new(code, beschreibung, FehlerArt.Unerwartet);
}
