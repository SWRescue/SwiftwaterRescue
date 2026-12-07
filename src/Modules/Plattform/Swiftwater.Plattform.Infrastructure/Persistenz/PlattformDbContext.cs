using Microsoft.EntityFrameworkCore;
using Swiftwater.Infrastructure.Datenbank;
using Swiftwater.Plattform.Domain.Mandanten;

namespace Swiftwater.Plattform.Infrastructure.Persistenz;

/// <summary>Katalog der Plattform; immer in der gemeinsamen Datenbank, Schema «plattform».</summary>
public sealed class PlattformDbContext(DbContextOptions<PlattformDbContext> options) : ModulDbContext(options)
{
    public override string Schema => "plattform";

    public DbSet<Mandant> Mandanten => Set<Mandant>();
}
