using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Swiftwater.Plattform.Infrastructure.Persistenz;

/// <summary>Nur für «dotnet ef migrations add»: Die Verbindung wird dabei nicht geöffnet.</summary>
internal sealed class PlattformDbContextEntwurf : IDesignTimeDbContextFactory<PlattformDbContext>
{
    public PlattformDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<PlattformDbContext>().UseSqlServer("Server=entwurf").Options);
}
