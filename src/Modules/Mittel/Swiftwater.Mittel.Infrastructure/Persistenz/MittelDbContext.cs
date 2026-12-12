using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Swiftwater.Infrastructure.Datenbank;
using Swiftwater.Mittel.Domain;
using Swiftwater.SharedKernel;

namespace Swiftwater.Mittel.Infrastructure.Persistenz;

/// <summary>Helikopter-Anzeige und Fahrzeuge; Daten des Mandanten, Schema «mittel».</summary>
public sealed class MittelDbContext(DbContextOptions<MittelDbContext> options, IMandantKontext mandantKontext)
    : MandantDbContext(options, mandantKontext)
{
    public override string Schema => "mittel";

    public DbSet<Helikoptereinstellungen> Helikoptereinstellungen => Set<Helikoptereinstellungen>();

    public DbSet<EinsatzHelikopter> EinsatzHelikopter => Set<EinsatzHelikopter>();

    public DbSet<Fahrzeugeinstellungen> Fahrzeugeinstellungen => Set<Fahrzeugeinstellungen>();

    public DbSet<Fahrzeugart> Fahrzeugarten => Set<Fahrzeugart>();

    public DbSet<Fahrzeug> Fahrzeuge => Set<Fahrzeug>();

    public DbSet<Mangel> Maengel => Set<Mangel>();

    public DbSet<Fahrzeugsichtung> Fahrzeugsichtungen => Set<Fahrzeugsichtung>();

    public DbSet<Insasse> Insassen => Set<Insasse>();
}

internal sealed class HelikoptereinstellungenKonfiguration : IEntityTypeConfiguration<Helikoptereinstellungen>
{
    public void Configure(EntityTypeBuilder<Helikoptereinstellungen> b)
    {
        b.ToTable("Helikoptereinstellungen");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.HasIndex(x => x.TenantId).IsUnique();
        b.Property(x => x.Filter).HasMaxLength(10);
        b.Property(x => x.Sichtbarkeit).HasMaxLength(15);
        b.Ignore(x => x.Quellen);
        b.Ignore(x => x.Rettungsliste);
        b.Ignore(x => x.EinsatztypenAus);
        Json<string>(b, "_quellen", "Quellen", 200);
        Json<Rettungskennung>(b, "_rettungsliste", "Rettungsliste", null);
        Json<Guid>(b, "_einsatztypenAus", "EinsatztypenAus", null);
    }

    private static void Json<T>(EntityTypeBuilder<Helikoptereinstellungen> b, string feld, string spalte, int? laenge) =>
        JsonListe.Spalte<Helikoptereinstellungen, T>(b, feld, spalte, laenge);
}

/// <summary>Listen als JSON-Spalte.</summary>
internal static class JsonListe
{
    private static readonly JsonSerializerOptions Optionen = new(JsonSerializerDefaults.Web);

    public static void Spalte<TEntity, T>(EntityTypeBuilder<TEntity> b, string feld, string spalte, int? laenge)
        where TEntity : class
    {
        var p = b.Property<List<T>>(feld)
            .HasColumnName(spalte)
            .HasConversion(
                v => JsonSerializer.Serialize(v, Optionen),
                s => JsonSerializer.Deserialize<List<T>>(s, Optionen) ?? new List<T>(),
                new ValueComparer<List<T>>((a, c) => a!.SequenceEqual(c!), v => v.Count, v => v.ToList()))
            .UsePropertyAccessMode(PropertyAccessMode.Field)
            .IsRequired();
        if (laenge is { } l)
        {
            p.HasMaxLength(l);
        }
    }
}

internal sealed class EinsatzHelikopterKonfiguration : IEntityTypeConfiguration<EinsatzHelikopter>
{
    public void Configure(EntityTypeBuilder<EinsatzHelikopter> b)
    {
        b.ToTable("EinsatzHelikopter");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.HasIndex(x => new { x.TenantId, x.EinsatzId }).IsUnique();
    }
}

internal sealed class FahrzeugeinstellungenKonfiguration : IEntityTypeConfiguration<Fahrzeugeinstellungen>
{
    public void Configure(EntityTypeBuilder<Fahrzeugeinstellungen> b)
    {
        b.ToTable("Fahrzeugeinstellungen");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.HasIndex(x => x.TenantId).IsUnique();
        b.Property(x => x.StandardUuid).HasMaxLength(36);
        b.Property(x => x.SichtEinsatz).HasMaxLength(15);
        b.Property(x => x.SichtOhneEinsatz).HasMaxLength(15);
        b.Ignore(x => x.WeitereUuids);
        JsonListe.Spalte<Fahrzeugeinstellungen, string>(b, "_weitereUuids", "WeitereUuids", 400);
    }
}

internal sealed class FahrzeugartKonfiguration : IEntityTypeConfiguration<Fahrzeugart>
{
    public void Configure(EntityTypeBuilder<Fahrzeugart> b)
    {
        b.ToTable("Fahrzeugarten");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.HasIndex(x => x.TenantId);
        b.Property(x => x.Name).HasMaxLength(60);
        b.Property(x => x.Symbol).HasMaxLength(40);
        b.Ignore(x => x.Aufnahmen);
        JsonListe.Spalte<Fahrzeugart, Aufnahme>(b, "_aufnahmen", "Aufnahmen", null);
    }
}

internal sealed class FahrzeugKonfiguration : IEntityTypeConfiguration<Fahrzeug>
{
    public void Configure(EntityTypeBuilder<Fahrzeug> b)
    {
        b.ToTable("Fahrzeuge");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.HasIndex(x => x.TenantId);
        b.Property(x => x.Name).HasMaxLength(60);
        b.Property(x => x.Beschreibung).HasMaxLength(500);
        b.Property(x => x.Kuerzel).HasMaxLength(6);
        b.Property(x => x.Farbe).HasMaxLength(7);
        b.Property(x => x.Uuid).HasMaxLength(36);
        b.Property(x => x.Mac).HasMaxLength(17);
        b.Property(x => x.NichtEinsatzbereit).HasMaxLength(200);
    }
}

internal sealed class MangelKonfiguration : IEntityTypeConfiguration<Mangel>
{
    public void Configure(EntityTypeBuilder<Mangel> b)
    {
        b.ToTable("Maengel");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.HasIndex(x => new { x.TenantId, x.FahrzeugId });
        b.Property(x => x.Text).HasMaxLength(500);
        b.Property(x => x.Bemerkung).HasMaxLength(500);
    }
}

internal sealed class FahrzeugsichtungKonfiguration : IEntityTypeConfiguration<Fahrzeugsichtung>
{
    public void Configure(EntityTypeBuilder<Fahrzeugsichtung> b)
    {
        b.ToTable("Fahrzeugsichtungen");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.HasIndex(x => new { x.TenantId, x.EinsatzId, x.FahrzeugId, x.Zeit });
    }
}

internal sealed class InsasseKonfiguration : IEntityTypeConfiguration<Insasse>
{
    public void Configure(EntityTypeBuilder<Insasse> b)
    {
        b.ToTable("Insassen");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.HasIndex(x => new { x.TenantId, x.EinsatzId, x.KontoId }).IsUnique();
    }
}
