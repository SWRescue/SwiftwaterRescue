using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Swiftwater.Infrastructure.Datenbank;
using Swiftwater.SharedKernel;
using Swiftwater.Umwelt.Domain;

namespace Swiftwater.Umwelt.Infrastructure.Persistenz;

/// <summary>Einstellungen, persönliche Stationen, Messwerte der Einsätze und gemeldete Unwetterwarnungen; Daten des Mandanten, Schema «umwelt».</summary>
public sealed class UmweltDbContext(DbContextOptions<UmweltDbContext> options, IMandantKontext mandantKontext)
    : MandantDbContext(options, mandantKontext)
{
    public override string Schema => "umwelt";

    public DbSet<Umwelteinstellungen> Einstellungen => Set<Umwelteinstellungen>();

    public DbSet<PersoenlicheStationen> Meine => Set<PersoenlicheStationen>();

    public DbSet<Einsatzmessung> Messungen => Set<Einsatzmessung>();

    public DbSet<Unwettereinstellungen> Unwettereinstellungen => Set<Unwettereinstellungen>();

    public DbSet<Unwettermeldung> Unwettermeldungen => Set<Unwettermeldung>();

    public DbSet<Pegelueberwachung> Pegelueberwachungen => Set<Pegelueberwachung>();

    public DbSet<Kennlinie> Kennlinien => Set<Kennlinie>();

    public DbSet<Fliessueberwachung> Fliessueberwachungen => Set<Fliessueberwachung>();
}

/// <summary>Wert als JSON mit Vergleich über das JSON (erkennt Änderungen innerhalb von Listen).</summary>
internal static class Json
{
    private static readonly JsonSerializerOptions Optionen = new(JsonSerializerDefaults.Web);

    public static PropertyBuilder<T> AlsJson<T>(this PropertyBuilder<T> p, Func<T> leer)
        where T : class =>
        p.HasConversion(
            v => JsonSerializer.Serialize(v, Optionen),
            s => JsonSerializer.Deserialize<T>(s, Optionen) ?? leer(),
            new ValueComparer<T>(
                (a, c) => JsonSerializer.Serialize(a, Optionen) == JsonSerializer.Serialize(c, Optionen),
                v => JsonSerializer.Serialize(v, Optionen).GetHashCode(StringComparison.Ordinal),
                v => JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(v, Optionen), Optionen)!));
}

internal sealed class KennlinieKonfiguration : IEntityTypeConfiguration<Kennlinie>
{
    public void Configure(EntityTypeBuilder<Kennlinie> b)
    {
        b.ToTable("Kennlinien");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.StationId).HasMaxLength(12);
        b.Property(x => x.Name).HasMaxLength(80);
        b.Property(x => x.Gewaesser).HasMaxLength(80);
        b.HasIndex(x => new { x.TenantId, x.StationId }).IsUnique();
        b.Property(x => x.Daten).AlsJson(() => Kennliniendaten.Ohne("berechnung")).IsRequired();
    }
}

internal sealed class FliessueberwachungKonfiguration : IEntityTypeConfiguration<Fliessueberwachung>
{
    public void Configure(EntityTypeBuilder<Fliessueberwachung> b)
    {
        b.ToTable("Fliessueberwachungen");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.HasIndex(x => x.EinsatzId).IsUnique();
        b.Property(x => x.Zustand).AlsJson(() => new Fliesszustand()).IsRequired();
    }
}

internal sealed class PegelueberwachungKonfiguration : IEntityTypeConfiguration<Pegelueberwachung>
{
    private static readonly JsonSerializerOptions Optionen = new(JsonSerializerDefaults.Web);

    public void Configure(EntityTypeBuilder<Pegelueberwachung> b)
    {
        b.ToTable("Pegelueberwachungen");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.HasIndex(x => x.EinsatzId).IsUnique();

        // Zustand als JSON; der Vergleich über das JSON erkennt Änderungen innerhalb der Listen
        b.Property(x => x.Zustand)
            .HasConversion(
                v => JsonSerializer.Serialize(v, Optionen),
                s => JsonSerializer.Deserialize<Pegelzustand>(s, Optionen) ?? new Pegelzustand(),
                new ValueComparer<Pegelzustand>(
                    (a, c) => JsonSerializer.Serialize(a, Optionen) == JsonSerializer.Serialize(c, Optionen),
                    v => JsonSerializer.Serialize(v, Optionen).GetHashCode(StringComparison.Ordinal),
                    v => JsonSerializer.Deserialize<Pegelzustand>(JsonSerializer.Serialize(v, Optionen), Optionen)!))
            .IsRequired();
    }
}

internal sealed class UnwettereinstellungenKonfiguration : IEntityTypeConfiguration<Unwettereinstellungen>
{
    private static readonly JsonSerializerOptions Optionen = new(JsonSerializerDefaults.Web);

    public void Configure(EntityTypeBuilder<Unwettereinstellungen> b)
    {
        b.ToTable("Unwettereinstellungen");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.HasIndex(x => x.TenantId).IsUnique();
        b.Ignore(x => x.Typen);
        b.Property<List<string>>("_typen")
            .HasColumnName("Typen")
            .HasConversion(
                v => JsonSerializer.Serialize(v, Optionen),
                s => JsonSerializer.Deserialize<List<string>>(s, Optionen) ?? new List<string>(),
                new ValueComparer<List<string>>((a, c) => a!.SequenceEqual(c!), v => string.Join(',', v).GetHashCode(StringComparison.Ordinal), v => v.ToList()))
            .UsePropertyAccessMode(PropertyAccessMode.Field)
            .HasMaxLength(400)
            .IsRequired();
    }
}

internal sealed class UnwettermeldungKonfiguration : IEntityTypeConfiguration<Unwettermeldung>
{
    public void Configure(EntityTypeBuilder<Unwettermeldung> b)
    {
        b.ToTable("Unwettermeldungen");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Schluessel).HasMaxLength(250);
        b.HasIndex(x => x.EinsatzId);
    }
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
