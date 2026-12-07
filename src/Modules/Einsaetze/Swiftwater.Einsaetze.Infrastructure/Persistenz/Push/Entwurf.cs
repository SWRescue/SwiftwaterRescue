using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Swiftwater.Einsaetze.Infrastructure.Persistenz.Push;

/// <summary>Nur für «dotnet ef migrations add»: Die Verbindung wird dabei nicht geöffnet.</summary>
internal sealed class PushDbContextEntwurf : IDesignTimeDbContextFactory<PushDbContext>
{
    public PushDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<PushDbContext>().UseSqlServer("Server=entwurf").Options);
}
