using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Swiftwater.Api.IntegrationTests;

/// <summary>Die API mit eigener Datenbank im Test-Container und einem Start-Mandanten «test».</summary>
public class SwiftwaterApi(SqlServerContainer sql) : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string TestMandant = "test";

    private readonly string _datenbank = "swr_" + Guid.NewGuid().ToString("N")[..12];

    public string Verbindung => sql.Verbindung(_datenbank);

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Test");
        builder.UseSetting("ConnectionStrings:System", Verbindung);
        builder.UseSetting("Plattform:StartMandanten:0:Kennung", TestMandant);
        builder.UseSetting("Plattform:StartMandanten:0:Name", "Testorganisation");
    }

    // Startet den Host (Migrationen, Start-Mandanten) vor dem ersten Test.
    public ValueTask InitializeAsync()
    {
        _ = Server;
        return ValueTask.CompletedTask;
    }
}
