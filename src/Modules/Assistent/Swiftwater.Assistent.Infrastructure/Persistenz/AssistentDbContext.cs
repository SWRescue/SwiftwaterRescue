using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Swiftwater.Assistent.Domain;
using Swiftwater.Infrastructure.Datenbank;
using Swiftwater.SharedKernel;

namespace Swiftwater.Assistent.Infrastructure.Persistenz;

/// <summary>Einstellungen, Nutzung und eigene Wahl des AI-Assistenten; Daten des Mandanten, Schema «assistent».</summary>
public sealed class AssistentDbContext(DbContextOptions<AssistentDbContext> options, IMandantKontext mandantKontext)
    : MandantDbContext(options, mandantKontext)
{
    public override string Schema => "assistent";

    public DbSet<Assistenteinstellungen> Einstellungen => Set<Assistenteinstellungen>();

    public DbSet<Assistentnutzung> Nutzungen => Set<Assistentnutzung>();

    public DbSet<Assistentwahl> Wahlen => Set<Assistentwahl>();
}

internal static class Json
{
    public static readonly JsonSerializerOptions Optionen = new(JsonSerializerDefaults.Web);

    public static ValueComparer<T> Vergleich<T>()
        where T : class =>
        new((a, b) => JsonSerializer.Serialize(a, Optionen) == JsonSerializer.Serialize(b, Optionen), v => JsonSerializer.Serialize(v, Optionen).GetHashCode(StringComparison.Ordinal), v => JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(v, Optionen), Optionen)!);
}

internal sealed class AssistenteinstellungenKonfiguration : IEntityTypeConfiguration<Assistenteinstellungen>
{
    public void Configure(EntityTypeBuilder<Assistenteinstellungen> b)
    {
        b.ToTable("Einstellungen");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.HasIndex(x => x.TenantId).IsUnique();
        b.Property(x => x.Anbieter).HasMaxLength(20);
        b.Property(x => x.BasisUrl).HasMaxLength(300);
        b.Property(x => x.Modell).HasMaxLength(120);
        b.Property(x => x.Schluessel).HasMaxLength(2000);
        b.Ignore(x => x.Freigaben);
        b.Ignore(x => x.Datenschutzliste);
        b.Property<List<Freigabe>>("_freigaben")
            .HasColumnName("Freigaben")
            .HasConversion(v => JsonSerializer.Serialize(v, Json.Optionen), s => JsonSerializer.Deserialize<List<Freigabe>>(s, Json.Optionen) ?? new List<Freigabe>(), Json.Vergleich<List<Freigabe>>())
            .UsePropertyAccessMode(PropertyAccessMode.Field)
            .IsRequired();
        b.Property<List<Datenschutz>>("_datenschutz")
            .HasColumnName("Datenschutz")
            .HasConversion(v => JsonSerializer.Serialize(v, Json.Optionen), s => JsonSerializer.Deserialize<List<Datenschutz>>(s, Json.Optionen) ?? new List<Datenschutz>(), Json.Vergleich<List<Datenschutz>>())
            .UsePropertyAccessMode(PropertyAccessMode.Field)
            .IsRequired();
    }
}

internal sealed class AssistentnutzungKonfiguration : IEntityTypeConfiguration<Assistentnutzung>
{
    public void Configure(EntityTypeBuilder<Assistentnutzung> b)
    {
        b.ToTable("Nutzungen");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Funktion).HasMaxLength(10);
        b.HasIndex(x => new { x.TenantId, x.Zeit });
        b.HasIndex(x => new { x.TenantId, x.KontoId, x.Zeit });
    }
}

internal sealed class AssistentwahlKonfiguration : IEntityTypeConfiguration<Assistentwahl>
{
    public void Configure(EntityTypeBuilder<Assistentwahl> b)
    {
        b.ToTable("Wahlen");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.HasIndex(x => new { x.TenantId, x.KontoId }).IsUnique();
        b.Ignore(x => x.Wahl);
        b.Property<Dictionary<string, Modus>>("_wahl")
            .HasColumnName("Wahl")
            .HasConversion(v => JsonSerializer.Serialize(v, Json.Optionen), s => JsonSerializer.Deserialize<Dictionary<string, Modus>>(s, Json.Optionen) ?? new Dictionary<string, Modus>(), Json.Vergleich<Dictionary<string, Modus>>())
            .UsePropertyAccessMode(PropertyAccessMode.Field)
            .HasMaxLength(400)
            .IsRequired();
    }
}
