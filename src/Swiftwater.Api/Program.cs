using Swiftwater.Api.Endpunkte;
using Swiftwater.Api.Fehlerbehandlung;
using Swiftwater.Infrastructure;
using Swiftwater.Plattform.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSwiftwaterInfrastruktur(builder.Configuration);
builder.Services.AddPlattformModul();

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<UnerwarteterFehlerHandler>();
builder.Services.AddHealthChecks();
builder.Services.AddOpenApi(optionen => optionen.AddDocumentTransformer((dokument, _, _) =>
{
    dokument.Info.Title = "Swiftwater Rescue API";
    dokument.Info.Description = "Vertrag für die Angular-Weboberfläche und die Flutter-App (ADR 0009).";
    return Task.CompletedTask;
}));

// Die Angular-Oberfläche liegt auf Azure unter einer eigenen Adresse (Static Web Apps).
var erlaubteUrspruenge = builder.Configuration.GetSection("Cors:Urspruenge").Get<string[]>() ?? [];
builder.Services.AddCors(optionen => optionen.AddDefaultPolicy(policy => policy
    .WithOrigins(erlaubteUrspruenge)
    .AllowAnyHeader()
    .AllowAnyMethod()));

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseCors();

app.MapOpenApi("/api/openapi/{documentName}.json");
app.MapHealthChecks("/api/health");
app.MapPlattformEndpunkte();

// Alles unter /api, das keine Route trifft, ist ein 404 als ProblemDetails, nie die Angular-Seite.
app.Map("/api/{**rest}", () => Results.Problem(statusCode: StatusCodes.Status404NotFound))
    .ExcludeFromDescription();

// On-Premise (IIS) liefert dieselbe Anwendung auch die Angular-Oberfläche aus wwwroot aus.
// UseStaticFiles statt MapStaticAssets: Die Angular-Dateien und config.json kommen erst
// beim Paketieren bzw. vor Ort dazu und sind beim Build der API noch nicht bekannt.
app.UseDefaultFiles();
app.UseStaticFiles();
app.MapFallbackToFile("index.html");

await app.RunAsync();
