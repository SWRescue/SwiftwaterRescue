using Testcontainers.MsSql;

[assembly: AssemblyFixture(typeof(Swiftwater.Api.IntegrationTests.SqlServerContainer))]

namespace Swiftwater.Api.IntegrationTests;

/// <summary>Ein SQL Server für alle Tests der Assembly; jede Testklasse nimmt eine eigene Datenbank.</summary>
public sealed class SqlServerContainer : IAsyncLifetime
{
    private readonly MsSqlContainer _container = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build();

    /// <summary>Verbindung zu einer eigenen Datenbank; SQL Server legt sie bei der ersten Migration an.</summary>
    public string Verbindung(string datenbank) =>
        $"{_container.GetConnectionString()};Database={datenbank}";

    public async ValueTask InitializeAsync() => await _container.StartAsync();

    public async ValueTask DisposeAsync() => await _container.DisposeAsync();
}
