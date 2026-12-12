using System.Reflection;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.OpenApi;
using Swiftwater.Api.Anmeldung;
using Swiftwater.Api.Endpunkte;
using Swiftwater.Api.Fehlerbehandlung;
using Swiftwater.Api.Mandanten;
using Swiftwater.Api.Sicherheit;
using Swiftwater.Assistent.Infrastructure;
using Swiftwater.Checklisten.Infrastructure;
using Swiftwater.Dokumente.Infrastructure;
using Swiftwater.Einsaetze.Infrastructure;
using Swiftwater.Einsatzkonfiguration.Infrastructure;
using Swiftwater.Foederation.Infrastructure;
using Swiftwater.Geodaten.Infrastructure;
using Swiftwater.Identitaet.Infrastructure;
using Swiftwater.Infrastructure;
using Swiftwater.Kommunikation.Infrastructure;
using Swiftwater.Konzepte.Infrastructure;
using Swiftwater.Lage.Infrastructure;
using Swiftwater.Mittel.Infrastructure;
using Swiftwater.Organisation.Infrastructure;
using Swiftwater.Planungen.Infrastructure;
using Swiftwater.Plattform.Infrastructure;
using Swiftwater.Plattform.Infrastructure.Persistenz;
using Swiftwater.Sicherheit.Infrastructure;
using Swiftwater.Umwelt.Infrastructure;

const string BereitTag = "bereit";

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSwiftwaterInfrastruktur(builder.Configuration);
builder.Services.AddPlattformModul();
builder.Services.AddIdentitaetModul();
builder.Services.AddOrganisationModul();
builder.Services.AddEinsatzkonfigurationModul(builder.Configuration);
builder.Services.AddEinsaetzeModul(builder.Configuration);
builder.Services.AddGeodatenModul(builder.Configuration);
builder.Services.AddLageModul(builder.Configuration);
builder.Services.AddSicherheitModul();
builder.Services.AddUmweltModul(builder.Configuration);
builder.Services.AddMittelModul();
builder.Services.AddKommunikationModul(builder.Configuration);
builder.Services.AddDokumenteModul(builder.Configuration);
builder.Services.AddChecklistenModul();
builder.Services.AddPlanungenModul();
builder.Services.AddKonzepteModul();
builder.Services.AddAssistentModul(builder.Configuration);
builder.Services.AddFoederationModul(builder.Configuration);
builder.Services.AddSwiftwaterAnmeldung();

// Aufzählungen als Text («Browser», «App»), nicht als Zahl: lesbarer und stabil gegen Umsortieren.
builder.Services.ConfigureHttpJsonOptions(optionen => optionen.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<UnerwarteterFehlerHandler>();
// /api/health prüft nur den Prozess und berührt die Datenbank nie: Azure ruft ihn jede Minute auf,
// sonst pausiert die Serverless-Datenbank nie (ADR 0013). /api/health/bereit prüft auch die Datenbank.
builder.Services.AddHealthChecks()
    .AddDbContextCheck<PlattformDbContext>("datenbank", tags: [BereitTag]);
builder.Services.AddOpenApi(optionen => optionen.AddDocumentTransformer((dokument, _, _) =>
{
    dokument.Info.Title = "Swiftwater Rescue API";
    dokument.Info.Description = "Vertrag für die Angular-Weboberfläche und die Flutter-App (ADR 0009).";
    return Task.CompletedTask;
}).AddOperationTransformer((operation, kontext, _) =>
{
    // Die Gruppe /api/t/{mandant} wertet den Parameter in der Middleware aus, nicht im Handler; ohne diesen
    // Eintrag fehlte er im Vertrag, und der erzeugte Client könnte die Organisation nicht einsetzen.
    var pfad = kontext.Description.RelativePath ?? "";
    if (pfad.Contains($"{{{MandantAufloesung.RoutenParameter}}}", StringComparison.Ordinal)
        && operation.Parameters?.Any(p => p.Name == MandantAufloesung.RoutenParameter) != true)
    {
        operation.Parameters ??= [];
        operation.Parameters.Insert(0, new OpenApiParameter
        {
            Name = MandantAufloesung.RoutenParameter,
            In = ParameterLocation.Path,
            Required = true,
            Schema = new OpenApiSchema { Type = JsonSchemaType.String },
        });
    }
    return Task.CompletedTask;
}));

// Die Angular-Oberfläche liegt auf Azure unter einer eigenen Adresse (Static Web Apps).
var erlaubteUrspruenge = builder.Configuration.GetSection("Cors:Urspruenge").Get<string[]>() ?? [];
builder.Services.AddCors(optionen => optionen.AddDefaultPolicy(policy => policy
    .WithOrigins(erlaubteUrspruenge)
    .AllowAnyHeader()
    .AllowAnyMethod()));

// Beim Erzeugen des OpenAPI-Vertrags im Build startet die Anwendung ohne Datenbank:
// Migrationen und andere Hintergrunddienste dann nicht starten.
if (Assembly.GetEntryAssembly()?.GetName().Name == "GetDocument.Insider")
{
    builder.Services.RemoveAll<IHostedService>();
}

var app = builder.Build();

app.UseMiddleware<SicherheitsHeader>();
if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}

app.UseExceptionHandler();
app.UseStatusCodePages();

// On-Premise (IIS) liefert dieselbe Anwendung auch die Angular-Oberfläche aus wwwroot aus.
// UseStaticFiles statt MapStaticAssets: Die Angular-Dateien und config.json kommen erst
// beim Paketieren bzw. vor Ort dazu und sind beim Build der API noch nicht bekannt.
// Vor Routing und Berechtigung: Die Oberfläche ist öffentlich; sonst verlangt die Fallback-Policy
// auch für index.html, Skripte, Stylesheets und config.json eine Anmeldung (401).
app.UseDefaultFiles();
var dateitypen = new Microsoft.AspNetCore.StaticFiles.FileExtensionContentTypeProvider();
dateitypen.Mappings[".md"] = "text/markdown; charset=utf-8"; // Kapitel der Bedienungsanleitung (BA-02)
// RB-08: Dateien mit Hash im Namen bleiben lange im Zwischenspeicher, alle übrigen (index.html,
// config.json, Wörterbücher, Hilfe) fragt der Browser jedes Mal nach, damit kein Mischstand entsteht.
var statischeDateien = new StaticFileOptions
{
    ContentTypeProvider = dateitypen,
    OnPrepareResponse = d => d.Context.Response.Headers.CacheControl = Swiftwater.Api.Zwischenspeicher.Fuer(d.File.Name),
};
app.UseStaticFiles(statischeDateien);

app.UseRouting();
app.UseCors();
// Mandant vor Anmeldung und Berechtigung: Die Policies prüfen Mitgliedschaft und Rechte im Mandanten der Route.
app.UseMiddleware<MandantAufloesung>();
app.UseAuthentication();
app.UseAuthorization();

// Ohne Angabe verlangt jeder Endpunkt eine Anmeldung (Fallback-Policy); offene Endpunkte sind ausdrücklich markiert.
app.MapOpenApi("/api/openapi/{documentName}.json").AllowAnonymous();
app.MapHealthChecks("/api/health", new HealthCheckOptions { Predicate = _ => false }).AllowAnonymous();
app.MapHealthChecks("/api/health/bereit", new HealthCheckOptions { Predicate = check => check.Tags.Contains(BereitTag) }).AllowAnonymous();
app.MapPlattformEndpunkte();
app.MapKontoEndpunkte();
app.MapOrganisationEndpunkte();
app.MapVerwaltungEndpunkte();
app.MapEinsatzkonfigurationEndpunkte();
app.MapEinsaetzeEndpunkte();
app.MapGeodatenEndpunkte();
app.MapLageEndpunkte();
app.MapSicherheitEndpunkte();
app.MapMittelEndpunkte();
app.MapKommunikationEndpunkte();
app.MapDokumenteEndpunkte();
app.MapChecklistenEndpunkte();
app.MapPlanungenEndpunkte();
app.MapKonzepteEndpunkte();
app.MapAssistentEndpunkte();
app.MapFoederationEndpunkte();
app.MapPlattformVerwaltungEndpunkte();

// Alles unter /api, das keine Route trifft, ist ein 404 als ProblemDetails, nie die Angular-Seite.
app.Map("/api/{**rest}", () => Results.Problem(statusCode: StatusCodes.Status404NotFound))
    .AllowAnonymous()
    .ExcludeFromDescription();

// Routen der Angular-Oberfläche (z. B. /anmelden) liefern index.html.
app.MapFallbackToFile("index.html", statischeDateien).AllowAnonymous();

await app.RunAsync();
