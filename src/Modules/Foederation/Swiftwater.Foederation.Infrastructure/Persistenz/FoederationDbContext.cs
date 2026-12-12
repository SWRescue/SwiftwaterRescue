using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Swiftwater.Foederation.Domain;
using Swiftwater.Infrastructure.Datenbank;
using Swiftwater.SharedKernel;

namespace Swiftwater.Foederation.Infrastructure.Persistenz;

/// <summary>Vereinbarungen mit Partnerorganisationen und empfangene Einmalwerte; Daten des Mandanten, Schema «foederation».</summary>
public sealed class FoederationDbContext(DbContextOptions<FoederationDbContext> options, IMandantKontext mandantKontext)
    : MandantDbContext(options, mandantKontext)
{
    public override string Schema => "foederation";

    public DbSet<Partner> Partner => Set<Partner>();

    public DbSet<Einmalwert> Einmalwerte => Set<Einmalwert>();

    public DbSet<Foederationseinstellung> Einstellungen => Set<Foederationseinstellung>();
}

internal static class Json
{
    public static readonly JsonSerializerOptions Optionen = new(JsonSerializerDefaults.Web);

    public static ValueComparer<T> Vergleich<T>()
        where T : class =>
        new((a, b) => JsonSerializer.Serialize(a, Optionen) == JsonSerializer.Serialize(b, Optionen), v => JsonSerializer.Serialize(v, Optionen).GetHashCode(StringComparison.Ordinal), v => JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(v, Optionen), Optionen)!);
}

internal sealed class PartnerKonfiguration : IEntityTypeConfiguration<Partner>
{
    public void Configure(EntityTypeBuilder<Partner> b)
    {
        b.ToTable("Partner");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Name).HasMaxLength(Domain.Partner.NameMax);
        b.Property(x => x.Adresse).HasMaxLength(Domain.Partner.AdresseMax);
        b.Property(x => x.Kennung).HasMaxLength(40);
        b.Property(x => x.Schluessel).HasMaxLength(2000);
        b.Property(x => x.Kid).HasMaxLength(16);
        b.Property(x => x.Fehler).HasMaxLength(80);
        b.HasIndex(x => new { x.TenantId, x.Kid });
        b.Ignore(x => x.Gruppen);
        b.Ignore(x => x.Typen);
        b.Property<List<Guid>>("_gruppen")
            .HasColumnName("Gruppen")
            .HasConversion(v => JsonSerializer.Serialize(v, Json.Optionen), s => JsonSerializer.Deserialize<List<Guid>>(s, Json.Optionen) ?? new List<Guid>(), Json.Vergleich<List<Guid>>())
            .UsePropertyAccessMode(PropertyAccessMode.Field)
            .IsRequired();
        b.Property<List<Typzuordnung>>("_typen")
            .HasColumnName("Typen")
            .HasConversion(v => JsonSerializer.Serialize(v, Json.Optionen), s => JsonSerializer.Deserialize<List<Typzuordnung>>(s, Json.Optionen) ?? new List<Typzuordnung>(), Json.Vergleich<List<Typzuordnung>>())
            .UsePropertyAccessMode(PropertyAccessMode.Field)
            .IsRequired();
        b.Property(x => x.Info)
            .HasConversion(v => v == null ? null : JsonSerializer.Serialize(v, Json.Optionen), s => s == null ? null : JsonSerializer.Deserialize<Partnerinfo>(s, Json.Optionen), Json.Vergleich<Partnerinfo>());
    }
}

internal sealed class EinmalwertKonfiguration : IEntityTypeConfiguration<Einmalwert>
{
    public void Configure(EntityTypeBuilder<Einmalwert> b)
    {
        b.ToTable("Einmalwerte");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Kid).HasMaxLength(16);
        b.Property(x => x.Wert).HasMaxLength(32);
        b.HasIndex(x => new { x.TenantId, x.Kid, x.Wert }).IsUnique();
        b.HasIndex(x => new { x.TenantId, x.Zeit });
    }
}

internal sealed class FoederationseinstellungKonfiguration : IEntityTypeConfiguration<Foederationseinstellung>
{
    public void Configure(EntityTypeBuilder<Foederationseinstellung> b)
    {
        b.ToTable("Einstellungen");
        b.Property(x => x.Id).ValueGeneratedNever();
    }
}
