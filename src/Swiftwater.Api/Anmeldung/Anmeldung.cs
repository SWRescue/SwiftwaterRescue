using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Swiftwater.Api.Fehlerbehandlung;
using Swiftwater.Identitaet.Contracts;
using Swiftwater.Identitaet.Domain.Konten;
using Swiftwater.Identitaet.Infrastructure.Anmeldung;
using Swiftwater.SharedKernel;

namespace Swiftwater.Api.Anmeldung;

/// <summary>Namen der Policies. Ohne Angabe gilt <see cref="Angemeldet"/> (Fallback).</summary>
internal static class Policies
{
    /// <summary>Angemeldet und kein Passwortwechsel offen: Standard aller Endpunkte.</summary>
    public const string Angemeldet = "Angemeldet";

    /// <summary>Angemeldet, auch mit offenem Passwortwechsel (Konto-Endpunkte).</summary>
    public const string Konto = "Konto";

    public const string Plattformadministration = "Plattformadministration";

    /// <summary>Aktives Mitglied der Organisation der Route, mit Zwei-Faktor-Anmeldung falls verlangt.</summary>
    public const string Mitglied = "Mitglied";

    /// <summary>Präfix für «Mitglied und mindestens eines der Rechte», z. B. «Recht:users|uroles».</summary>
    public const string RechtPraefix = "Recht:";

    public static string Recht(params string[] rechte) => RechtPraefix + string.Join('|', rechte);
}

/// <summary>Claims, die die Prüfung der Sitzung dem angemeldeten Benutzer hinzufügt.</summary>
internal static class SwiftwaterClaims
{
    public const string PasswortWechsel = "swr_pw_wechsel";
    public const string Plattformadministration = "swr_plattform";

    public static KontoId KontoId(this ClaimsPrincipal benutzer) =>
        new(Guid.Parse(benutzer.FindFirstValue(JwtRegisteredClaimNames.Sub)!));

    public static Guid SitzungId(this ClaimsPrincipal benutzer) =>
        Guid.Parse(benutzer.FindFirstValue(ZugriffstokenEinstellungen.SitzungClaim)!);

    public static string? Ip(this HttpContext http) => http.Connection.RemoteIpAddress?.ToString();
}

internal sealed class AngemeldetAnforderung : IAuthorizationRequirement;

internal sealed class PlattformAnforderung : IAuthorizationRequirement;

internal sealed class MitgliedAnforderung : IAuthorizationRequirement;

internal sealed record RechtAnforderung(IReadOnlyList<string> Rechte) : IAuthorizationRequirement;

/// <summary>
/// Prüft die Anforderungen der Policies der Reihe nach; die erste nicht erfüllte bestimmt den Code im
/// ProblemDetails (<see cref="Antworten"/>). Rechte werden je Anfrage gelesen, Änderungen gelten sofort.
/// </summary>
// IBerechtigungen erst bei Bedarf: Sie braucht den Mandanten (DbContext der Rollen), den nicht jede Anfrage hat.
internal sealed class Pruefung(IServiceProvider dienste, IMandantKontext mandant) : IAuthorizationHandler
{
    public async Task HandleAsync(AuthorizationHandlerContext context)
    {
        var benutzer = context.User;
        // Ohne gültige Sitzung (z. B. abgemeldet oder deaktiviert) nichts prüfen: Die Anmeldung antwortet mit 401.
        if (benutzer.Identity?.IsAuthenticated != true)
        {
            return;
        }

        var ct = (context.Resource as HttpContext)?.RequestAborted ?? CancellationToken.None;
        foreach (var anforderung in context.PendingRequirements.ToList())
        {
            var fehler = anforderung switch
            {
                AngemeldetAnforderung when benutzer.HasClaim(c => c.Type == SwiftwaterClaims.PasswortWechsel) =>
                    "konto.passwort_wechsel_noetig",
                AngemeldetAnforderung => null,
                PlattformAnforderung when !benutzer.HasClaim(c => c.Type == SwiftwaterClaims.Plattformadministration) =>
                    "berechtigung.fehlt",
                PlattformAnforderung => null,
                MitgliedAnforderung => await MitgliedAsync(benutzer, ct),
                RechtAnforderung recht => await RechtAsync(benutzer, recht, ct),
                _ => string.Empty,
            };

            if (fehler is null)
            {
                context.Succeed(anforderung);
            }
            else if (fehler.Length > 0)
            {
                context.Fail(new AuthorizationFailureReason(this, fehler));
                return;
            }
        }
    }

    private async Task<string?> MitgliedAsync(ClaimsPrincipal benutzer, CancellationToken ct)
    {
        if (!mandant.IstGesetzt)
        {
            return "mandant.kein_mitglied";
        }

        var berechtigung = await dienste.GetRequiredService<IBerechtigungen>().ImMandantAsync(benutzer.KontoId().Wert, ct);
        return !berechtigung.IstMitglied ? "mandant.kein_mitglied"
            : berechtigung.ZweiFaktorFehlt ? "konto.zwei_faktor_noetig"
            : null;
    }

    private async Task<string?> RechtAsync(ClaimsPrincipal benutzer, RechtAnforderung anforderung, CancellationToken ct)
    {
        var mitglied = await MitgliedAsync(benutzer, ct);
        if (mitglied is not null)
        {
            return mitglied;
        }

        var berechtigung = await dienste.GetRequiredService<IBerechtigungen>().ImMandantAsync(benutzer.KontoId().Wert, ct);
        return anforderung.Rechte.Any(berechtigung.Hat) ? null : "berechtigung.fehlt";
    }
}

/// <summary>Baut die Policies «Recht:a|b» bei Bedarf; alle anderen kommen aus den Optionen.</summary>
internal sealed class PolicyAnbieter(IOptions<AuthorizationOptions> optionen) : DefaultAuthorizationPolicyProvider(optionen)
{
    public override async Task<AuthorizationPolicy?> GetPolicyAsync(string policyName)
    {
        ArgumentNullException.ThrowIfNull(policyName);
        if (!policyName.StartsWith(Policies.RechtPraefix, StringComparison.Ordinal))
        {
            return await base.GetPolicyAsync(policyName);
        }

        var rechte = policyName[Policies.RechtPraefix.Length..].Split('|', StringSplitOptions.RemoveEmptyEntries);
        return new AuthorizationPolicyBuilder()
            .RequireAuthenticatedUser()
            .AddRequirements(new AngemeldetAnforderung(), new RechtAnforderung(rechte))
            .Build();
    }
}

/// <summary>Antworten der Berechtigungsprüfung als ProblemDetails mit stabilem Code (wie alle Fehler der API).</summary>
internal sealed class Antworten : IAuthorizationMiddlewareResultHandler
{
    private static readonly Dictionary<string, string> Texte = new(StringComparer.Ordinal)
    {
        ["konto.passwort_wechsel_noetig"] = "Bitte zuerst ein eigenes Passwort setzen.",
        ["konto.zwei_faktor_noetig"] = "Diese Organisation verlangt die Zwei-Faktor-Anmeldung. Bitte zuerst einrichten.",
        ["mandant.kein_mitglied"] = "Kein Mitglied dieser Organisation.",
        ["berechtigung.fehlt"] = "Dafür fehlt die Berechtigung.",
    };

    private readonly AuthorizationMiddlewareResultHandler _standard = new();

    public async Task HandleAsync(RequestDelegate next, HttpContext context, AuthorizationPolicy policy, PolicyAuthorizationResult authorizeResult)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(authorizeResult);
        if (authorizeResult.Challenged)
        {
            await ResultAntworten.AlsProblem(Fehler.NichtAngemeldet("anmeldung.noetig", "Bitte anmelden.")).ExecuteAsync(context);
            return;
        }

        if (authorizeResult.Forbidden)
        {
            var code = authorizeResult.AuthorizationFailure?.FailureReasons.FirstOrDefault()?.Message ?? "berechtigung.fehlt";
            var text = Texte.GetValueOrDefault(code, Texte["berechtigung.fehlt"]);
            await ResultAntworten.AlsProblem(Fehler.Verboten(code, text)).ExecuteAsync(context);
            return;
        }

        await _standard.HandleAsync(next, context, policy, authorizeResult);
    }
}

internal static class AnmeldungRegistrierung
{
    public static IServiceCollection AddSwiftwaterAnmeldung(this IServiceCollection services)
    {
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<ZugriffstokenEinstellungen>((optionen, token) =>
            {
                optionen.MapInboundClaims = false;
                optionen.TokenValidationParameters = token.Pruefung();
                optionen.Events = new JwtBearerEvents { OnTokenValidated = SitzungPruefenAsync, OnMessageReceived = EchtzeitToken };
            });

        services.AddScoped<IAuthorizationHandler, Pruefung>();
        services.AddSingleton<IAuthorizationPolicyProvider, PolicyAnbieter>();
        services.AddSingleton<IAuthorizationMiddlewareResultHandler, Antworten>();
        services.AddAuthorizationBuilder()
            .SetFallbackPolicy(Neu().AddRequirements(new AngemeldetAnforderung()).Build())
            .AddPolicy(Policies.Angemeldet, p => p.RequireAuthenticatedUser().AddRequirements(new AngemeldetAnforderung()))
            .AddPolicy(Policies.Konto, p => p.RequireAuthenticatedUser())
            .AddPolicy(Policies.Plattformadministration, p => p.RequireAuthenticatedUser()
                .AddRequirements(new AngemeldetAnforderung(), new PlattformAnforderung()))
            .AddPolicy(Policies.Mitglied, p => p.RequireAuthenticatedUser()
                .AddRequirements(new AngemeldetAnforderung(), new MitgliedAnforderung()));
        return services;

        static AuthorizationPolicyBuilder Neu() => new AuthorizationPolicyBuilder().RequireAuthenticatedUser();
    }

    /// <summary>
    /// WebSockets und Server-Sent Events können keinen Authorization-Header senden: Für den Echtzeitkanal
    /// (…/echtzeit) liest SignalR das Zugriffstoken aus dem Parameter access_token, sonst nirgends.
    /// </summary>
    private static Task EchtzeitToken(MessageReceivedContext context)
    {
        var token = context.Request.Query["access_token"].ToString();
        if (token.Length > 0 && context.Request.Path.Value?.Contains("/echtzeit", StringComparison.Ordinal) == true)
        {
            context.Token = token;
        }

        return Task.CompletedTask;
    }

    /// <summary>
    /// KO-07/KO-03: Die Sitzung des Tokens muss noch offen sein (eine Abfrage je Anfrage). Abmelden und
    /// Zurücksetzen wirken damit sofort, nicht erst nach Ablauf des Zugriffstokens.
    /// </summary>
    private static async Task SitzungPruefenAsync(TokenValidatedContext context)
    {
        var benutzer = context.Principal;
        if (benutzer?.Identity is not ClaimsIdentity identitaet
            || !Guid.TryParse(benutzer.FindFirstValue(JwtRegisteredClaimNames.Sub), out var kontoId)
            || !Guid.TryParse(benutzer.FindFirstValue(ZugriffstokenEinstellungen.SitzungClaim), out var sitzungId))
        {
            context.Fail("Token ohne Konto oder Sitzung.");
            return;
        }

        var pruefung = context.HttpContext.RequestServices.GetRequiredService<ISitzungspruefung>();
        var konto = await pruefung.PruefenAsync(kontoId, sitzungId, context.HttpContext.RequestAborted);
        if (konto is null)
        {
            context.Fail("Sitzung beendet oder abgelaufen.");
            return;
        }

        if (konto.PasswortWechselNoetig)
        {
            identitaet.AddClaim(new Claim(SwiftwaterClaims.PasswortWechsel, "1"));
        }

        if (konto.IstPlattformAdministrator)
        {
            identitaet.AddClaim(new Claim(SwiftwaterClaims.Plattformadministration, "1"));
        }
    }
}
