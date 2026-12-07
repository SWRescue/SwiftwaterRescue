using Microsoft.AspNetCore.Diagnostics;

namespace Swiftwater.Api.Fehlerbehandlung;

/// <summary>
/// Fängt unerwartete Ausnahmen ab: Protokoll mit Details, Antwort ohne Details (ProblemDetails 500).
/// Fachliche Fehler laufen nie über Ausnahmen, sondern über <c>Result</c>.
/// </summary>
internal sealed partial class UnerwarteterFehlerHandler(
    IProblemDetailsService problemDetails,
    ILogger<UnerwarteterFehlerHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        LogUnerwartet(logger, exception, httpContext.Request.Method, httpContext.Request.Path);

        httpContext.Response.StatusCode = StatusCodes.Status500InternalServerError;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails =
            {
                Title = "Unerwarteter Fehler",
                Status = StatusCodes.Status500InternalServerError,
                Extensions = { ["code"] = "allgemein.unerwartet" },
            },
        });
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Unerwarteter Fehler bei {Methode} {Pfad}")]
    private static partial void LogUnerwartet(ILogger logger, Exception exception, string methode, string pfad);
}
