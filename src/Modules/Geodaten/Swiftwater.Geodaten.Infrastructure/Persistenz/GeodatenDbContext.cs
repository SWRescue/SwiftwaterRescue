using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Swiftwater.Geodaten.Domain;
using Swiftwater.Infrastructure.Datenbank;

namespace Swiftwater.Geodaten.Infrastructure.Persistenz;

/// <summary>Zwischenspeicher und Einstellungen der Geodaten; immer in der gemeinsamen Datenbank, Schema «geodaten».</summary>
public sealed class GeodatenDbContext(DbContextOptions<GeodatenDbContext> options) : ModulDbContext(options)
{
    public override string Schema => "geodaten";

    public DbSet<Netzeintrag> Netze => Set<Netzeintrag>();

    public DbSet<Objektkachel> Kacheln => Set<Objektkachel>();

    public DbSet<Quellenstatistik> Statistiken => Set<Quellenstatistik>();

    public DbSet<Geodateneinstellungen> Einstellungen => Set<Geodateneinstellungen>();
}

internal sealed class NetzeintragKonfiguration : IEntityTypeConfiguration<Netzeintrag>
{
    public void Configure(EntityTypeBuilder<Netzeintrag> b)
    {
        b.ToTable("Netze");
        b.Property(x => x.Id).HasMaxLength(64);
        b.Property(x => x.Quelle).HasConversion<string>().HasMaxLength(20);
        b.HasIndex(x => x.Zeit);
    }
}

internal sealed class ObjektkachelKonfiguration : IEntityTypeConfiguration<Objektkachel>
{
    public void Configure(EntityTypeBuilder<Objektkachel> b)
    {
        b.ToTable("Objektkacheln");
        b.Property(x => x.Id).HasMaxLength(20);
        b.Property(x => x.Quelle).HasConversion<string>().HasMaxLength(20);
        b.HasIndex(x => x.Zeit);
    }
}

internal sealed class QuellenstatistikKonfiguration : IEntityTypeConfiguration<Quellenstatistik>
{
    public void Configure(EntityTypeBuilder<Quellenstatistik> b)
    {
        b.ToTable("Quellenstatistik");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Adresse).HasMaxLength(300);
        b.Property(x => x.Herkunft).HasConversion<string>().HasMaxLength(10);
        b.Property(x => x.Fehlertext).HasMaxLength(Quellenstatistik.FehlertextMax);
        b.HasIndex(x => new { x.Adresse, x.Herkunft }).IsUnique();
    }
}

internal sealed class GeodateneinstellungenKonfiguration : IEntityTypeConfiguration<Geodateneinstellungen>
{
    public void Configure(EntityTypeBuilder<Geodateneinstellungen> b)
    {
        b.ToTable("Einstellungen");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.PrimitiveCollection(x => x.Reihenfolge);
        b.PrimitiveCollection(x => x.OverpassServer);
        b.PrimitiveCollection(x => x.OverpassAus);
    }
}

/// <summary>Nur für «dotnet ef migrations add»: Die Verbindung wird dabei nicht geöffnet.</summary>
internal sealed class GeodatenDbContextEntwurf : IDesignTimeDbContextFactory<GeodatenDbContext>
{
    public GeodatenDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<GeodatenDbContext>().UseSqlServer("Server=entwurf").Options);
}
