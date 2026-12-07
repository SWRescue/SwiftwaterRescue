using Swiftwater.SharedKernel;

namespace Swiftwater.Api.Fehlerbehandlung;

/// <summary>Übersetzt ein <see cref="Result"/> in eine HTTP-Antwort; Fehler als ProblemDetails mit stabilem Code.</summary>
internal static class ResultAntworten
{
    public static IResult AlsAntwort<T>(this Result<T> ergebnis) =>
        ergebnis.IstErfolg ? TypedResults.Ok(ergebnis.Wert) : AlsProblem(ergebnis.Fehler);

    public static IResult AlsAntwort(this Result<Erledigt> ergebnis) =>
        ergebnis.IstErfolg ? TypedResults.NoContent() : AlsProblem(ergebnis.Fehler);

    public static IResult AlsAntwort(this Result ergebnis) =>
        ergebnis.IstErfolg ? TypedResults.NoContent() : AlsProblem(ergebnis.Fehler);

    public static IResult AlsProblem(Fehler fehler) => TypedResults.Problem(
        statusCode: Status(fehler.Art),
        title: fehler.Beschreibung,
        extensions: new Dictionary<string, object?> { ["code"] = fehler.Code });

    internal static int Status(FehlerArt art) => art switch
    {
        FehlerArt.Validierung => StatusCodes.Status400BadRequest,
        FehlerArt.NichtAngemeldet => StatusCodes.Status401Unauthorized,
        FehlerArt.Verboten => StatusCodes.Status403Forbidden,
        FehlerArt.NichtGefunden => StatusCodes.Status404NotFound,
        FehlerArt.Konflikt => StatusCodes.Status409Conflict,
        FehlerArt.ZuViele => StatusCodes.Status429TooManyRequests,
        _ => StatusCodes.Status500InternalServerError,
    };
}
