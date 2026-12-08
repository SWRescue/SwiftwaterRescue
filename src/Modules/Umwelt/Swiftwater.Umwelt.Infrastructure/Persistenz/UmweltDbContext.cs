using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Swiftwater.Infrastructure.Datenbank;
using Swiftwater.SharedKernel;
using Swiftwater.Umwelt.Domain;

namespace Swiftwater.Umwelt.Infrastructure.Persistenz;

/// <summary>Einstellungen, persönliche Stationen und Messwerte der Einsätze; Daten des Mandanten, Schema «umwelt».</summary>
public sealed class UmweltDbContext(DbContextOptions<UmweltDbContext> options, IMandantKontext mandantKontext)
    : MandantDbContext(options, mandantKontext)
{
    public override string Schema => "umwelt";

    public DbSet<Umwelteinstellungen> Einstellungen => Set<Umwelteinstellungen>();

    public DbSet<PersoenlicheStationen> Meine => Set<PersoenlicheStationen>();

    public DbSet<Einsatzmessung> Messungen => Set<Einsatzmessung>();
}

internal sealed class UmwelteinstellungenKonfiguration : IEntityTypeConfiguration<Umwelteinstellungen>
{
    public void Configure(EntityTypeBuilder<Umwelteinstellungen> b)
    {
        b.ToTable("Einstellungen");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.HasIndex(x => x.TenantId).IsUnique();
    }
}

internal sealed class PersoenlicheStationenKonfiguration : IEntityTypeConfiguration<PersoenlicheStationen>
{
    private static readonly JsonSerializerOptions Optionen = new(JsonSerializerDefaults.Web);

    public void Configure(EntityTypeBuilder<PersoenlicheStationen> b)
    {
        b.ToTable("PersoenlicheStationen");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.HasIndex(x => new { x.TenantId, x.KontoId }).IsUnique();
        b.Ignore(x => x.Stationen);
        b.Property<List<string>>("_stationen")
            .HasColumnName("Stationen")
            .HasConversion(
                v => JsonSerializer.Serialize(v, Optionen),
                s => JsonSerializer.Deserialize<List<string>>(s, Optionen) ?? new List<string>(),
                new ValueComparer<List<string>>((a, c) => a!.SequenceEqual(c!), v => string.Join(',', v).GetHashCode(StringComparison.Ordinal), v => v.ToList()))
            .UsePropertyAccessMode(PropertyAccessMode.Field)
            .HasMaxLength(400)
            .IsRequired();
    }
}

internal sealed class EinsatzmessungKonfiguration : IEntityTypeConfiguration<Einsatzmessung>
{
    public void Configure(EntityTypeBuilder<Einsatzmessung> b)
    {
        b.ToTable("Einsatzmessungen");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Phase).HasMaxLength(10);
        b.Property(x => x.StationId).HasMaxLength(12);
        b.Property(x => x.Name).HasMaxLength(170);
        b.Ignore(x => x.Werte);
        b.HasIndex(x => x.EinsatzId);
    }
}
