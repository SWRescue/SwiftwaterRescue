namespace Swiftwater.Api.Sicherheit;

/// <summary>
/// Sicherheits-Header für alle Antworten der API und der mitgelieferten Oberfläche (RB-14):
/// kein Einbetten in fremde Seiten, kein Erraten des Inhaltstyps, Referrer nur mit dem Host,
/// eingeschränkte Gerätefunktionen. HSTS setzt <c>UseHsts</c> ausserhalb der Entwicklung.
/// </summary>
internal sealed class SicherheitsHeader(RequestDelegate weiter)
{
    // Standort für die Einsatz-App, Kamera für Profilbilder und Fotos, Mikrofon für den Funk.
    internal const string Geraetefunktionen = "geolocation=(self), camera=(self), microphone=(self), payment=(), usb=(), serial=(), bluetooth=(), interest-cohort=()";

    public Task InvokeAsync(HttpContext http)
    {
        http.Response.OnStarting(() =>
        {
            var h = http.Response.Headers;
            h["X-Content-Type-Options"] = "nosniff";
            h["X-Frame-Options"] = "DENY";
            // Endpunkte mit eigener, strengerer Richtlinie (z. B. hochgeladene Dateien) behalten diese
            if (!h.ContainsKey("Content-Security-Policy"))
            {
                h["Content-Security-Policy"] = "frame-ancestors 'none'";
            }

            h["Referrer-Policy"] = "strict-origin";
            h["Permissions-Policy"] = Geraetefunktionen;
            h["Cross-Origin-Opener-Policy"] = "same-origin";
            return Task.CompletedTask;
        });
        return weiter(http);
    }
}
