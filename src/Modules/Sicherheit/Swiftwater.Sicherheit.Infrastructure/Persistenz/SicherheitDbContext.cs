using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Swiftwater.Infrastructure.Datenbank;
using Swiftwater.SharedKernel;
using Swiftwater.Sicherheit.Domain;

namespace Swiftwater.Sicherheit.Infrastructure.Persistenz;

/// <summary>Notrufe, Wasserzeiten, Totmann und Einstellungen der Sicherheit; Daten des Mandanten, Schema «sicherheit».</summary>
public sealed class SicherheitDbContext(DbContextOptions<SicherheitDbContext> options, IMandantKontext mandantKontext)
    : MandantDbContext(options, mandantKontext)
{
    public override string Schema => "sicherheit";

    public DbSet<Notruf> Notrufe => Set<Notruf>();

    public DbSet<Wasserzeit> Wasserzeiten => Set<Wasserzeit>();

    public DbSet<Totmannmeldung> Totmann => Set<Totmannmeldung>();

    public DbSet<Einsatzkraftzustand> Zustaende => Set<Einsatzkraftzustand>();

    public DbSet<Einsatzsicherheit> Einsaetze => Set<Einsatzsicherheit>();

    public DbSet<Kaelteschutzvorgabe> Kaelteschutz => Set<Kaelteschutzvorgabe>();

    public DbSet<Sicherheitseinstellungen> Einstellungen => Set<Sicherheitseinstellungen>();
}

/// <summary>Ein Wert als JSON in einer Spalte.</summary>
internal static class Json
{
    private static readonly JsonSerializerOptions Optionen = new(JsonSerializerDefaults.Web);

    public static void Wert<TEntitaet, T>(EntityTypeBuilder<TEntitaet> builder, System.Linq.Expressions.Expression<Func<TEntitaet, T>> eigenschaft, T standard)
        where TEntitaet : class
        where T : class =>
        builder.Property(eigenschaft)
            .HasConversion(
                v => JsonSerializer.Serialize(v, Optionen),
                s => JsonSerializer.Deserialize<T>(s, Optionen) ?? standard,
                new ValueComparer<T>(
                    (a, b) => JsonSerializer.Serialize(a, Optionen) == JsonSerializer.Serialize(b, Optionen),
                    v => JsonSerializer.Serialize(v, Optionen).GetHashCode(StringComparison.Ordinal),
                    v => JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(v, Optionen), Optionen)!))
            .IsRequired();
}

internal sealed class NotrufKonfiguration : IEntityTypeConfiguration<Notruf>
{
    public void Configure(EntityTypeBuilder<Notruf> b)
    {
        b.ToTable("Notrufe");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.HasIndex(x => new { x.EinsatzId, x.Beendet });
        b.HasIndex(x => x.KontoId);
    }
}

internal sealed class WasserzeitKonfiguration : IEntityTypeConfiguration<Wasserzeit>
{
    public void Configure(EntityTypeBuilder<Wasserzeit> b)
    {
        b.ToTable("Wasserzeiten");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Kaelteschutz).HasMaxLength(10);
        b.HasIndex(x => new { x.EinsatzId, x.Ende });
        b.HasIndex(x => x.KontoId);
    }
}

internal sealed class TotmannKonfiguration : IEntityTypeConfiguration<Totmannmeldung>
{
    public void Configure(EntityTypeBuilder<Totmannmeldung> b)
    {
        b.ToTable("Totmann");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Art).HasConversion<string>().HasMaxLength(12);
        b.Property(x => x.Grund).HasConversion<string>().HasMaxLength(12);
        b.HasIndex(x => new { x.EinsatzId, x.Ende });
        b.HasIndex(x => x.KontoId);
    }
}

internal sealed class ZustandKonfiguration : IEntityTypeConfiguration<Einsatzkraftzustand>
{
    public void Configure(EntityTypeBuilder<Einsatzkraftzustand> b)
    {
        b.ToTable("Zustaende");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Kaelteschutz).HasMaxLength(10);
        b.HasIndex(x => new { x.EinsatzId, x.KontoId }).IsUnique();
        b.HasIndex(x => x.KontoId);
    }
}

internal sealed class EinsatzsicherheitKonfiguration : IEntityTypeConfiguration<Einsatzsicherheit>
{
    public void Configure(EntityTypeBuilder<Einsatzsicherheit> b)
    {
        b.ToTable("Einsaetze");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Station).HasMaxLength(200);
        b.Ignore(x => x.Grad);
    }
}

internal sealed class KaelteschutzKonfiguration : IEntityTypeConfiguration<Kaelteschutzvorgabe>
{
    public void Configure(EntityTypeBuilder<Kaelteschutzvorgabe> b)
    {
        b.ToTable("Kaelteschutz");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Vorgabe).HasMaxLength(10);
        b.Property(x => x.Zuletzt).HasMaxLength(10);
        b.HasIndex(x => new { x.TenantId, x.KontoId }).IsUnique();
    }
}

internal sealed class EinstellungenKonfiguration : IEntityTypeConfiguration<Sicherheitseinstellungen>
{
    public void Configure(EntityTypeBuilder<Sicherheitseinstellungen> b)
    {
        b.ToTable("Einstellungen");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.HasIndex(x => x.TenantId).IsUnique();
        Json.Wert(b, x => x.Notruf, Notrufvorgaben.Standard);
        Json.Wert(b, x => x.Wasserzeit, Wasserzeitvorgaben.Vorgabe);
        Json.Wert(b, x => x.Totmann, Totmannvorgaben.Vorgabe);
    }
}
