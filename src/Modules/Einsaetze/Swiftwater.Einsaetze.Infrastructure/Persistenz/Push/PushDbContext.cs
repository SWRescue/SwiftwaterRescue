using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Swiftwater.Einsaetze.Domain;
using Swiftwater.Infrastructure.Datenbank;

namespace Swiftwater.Einsaetze.Infrastructure.Persistenz.Push;

/// <summary>Push-Geräte der Konten; gemeinsame Datenbank, Schema «push».</summary>
public sealed class PushDbContext(DbContextOptions<PushDbContext> options) : ModulDbContext(options)
{
    public override string Schema => "push";

    public DbSet<PushGeraet> Geraete => Set<PushGeraet>();
}

internal sealed class PushGeraetKonfiguration : IEntityTypeConfiguration<PushGeraet>
{
    public void Configure(EntityTypeBuilder<PushGeraet> builder)
    {
        builder.ToTable("Geraete");
        builder.HasKey(g => g.Id);
        builder.Property(g => g.Id).ValueGeneratedNever();
        builder.Property(g => g.Token).HasMaxLength(PushGeraet.TokenMaxLaenge);
        builder.Property(g => g.Plattform).HasMaxLength(10);
        builder.HasIndex(g => g.KontoId);
        builder.HasIndex(g => g.SitzungId);
    }
}
