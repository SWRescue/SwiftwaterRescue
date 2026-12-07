using Microsoft.Extensions.Configuration;
using Swiftwater.Identitaet.Application.Abstraktionen;

namespace Swiftwater.Identitaet.Infrastructure;

/// <summary>Liest <c>Identitaet:WebAdresse</c> und <c>Identitaet:Plattformname</c>.</summary>
internal sealed class IdentitaetEinstellungen(IConfiguration konfiguration) : IIdentitaetEinstellungen
{
    public Uri? WebAdresse { get; } =
        Uri.TryCreate(konfiguration["Identitaet:WebAdresse"], UriKind.Absolute, out var adresse)
        && (adresse.Scheme == Uri.UriSchemeHttps || adresse.Scheme == Uri.UriSchemeHttp)
            ? adresse
            : null;

    public string Plattformname { get; } = konfiguration["Identitaet:Plattformname"] is { Length: > 0 } name ? name : "Swiftwater Rescue";
}
