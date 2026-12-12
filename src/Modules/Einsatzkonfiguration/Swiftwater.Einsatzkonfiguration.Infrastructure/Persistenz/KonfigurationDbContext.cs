using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Swiftwater.Einsatzkonfiguration.Domain;
using Swiftwater.Infrastructure.Datenbank;
using Swiftwater.SharedKernel;

namespace Swiftwater.Einsatzkonfiguration.Infrastructure.Persistenz;

/// <summary>Einsatztypen, Einrückoptionen, Spezialrollen, Vorlagen und Einstellungen; Daten des Mandanten, Schema «einsatzkonfiguration».</summary>
public sealed class KonfigurationDbContext(DbContextOptions<KonfigurationDbContext> options, IMandantKontext mandantKontext)
    : MandantDbContext(options, mandantKontext)
{
    public override string Schema => "einsatzkonfiguration";

    public DbSet<Einsatztyp> Einsatztypen => Set<Einsatztyp>();

    public DbSet<Einrueckoption> Einrueckoptionen => Set<Einrueckoption>();

    public DbSet<Spezialrolle> Spezialrollen => Set<Spezialrolle>();

    public DbSet<VorlageExterne> Vorlagen => Set<VorlageExterne>();

    public DbSet<Einsatzeinstellungen> Einstellungen => Set<Einsatzeinstellungen>();
}

internal sealed class EinsatztypKonfiguration : IEntityTypeConfiguration<Einsatztyp>
{
    public void Configure(EntityTypeBuilder<Einsatztyp> builder)
    {
        builder.ToTable("Einsatztypen");
        builder.HasKey(t => t.Id);
        builder.Property(t => t.Id).ValueGeneratedNever();
        builder.Property(t => t.Name).HasMaxLength(Einsatztyp.NameMaxLaenge);
        builder.Property(t => t.Farbe).HasMaxLength(7);
        builder.Property(t => t.Ton).HasMaxLength(30);
        builder.Property(t => t.Kategorie).HasConversion<string>().HasMaxLength(20);
        builder.Property(t => t.Alarmstufe).HasConversion<string>().HasMaxLength(20);
        builder.Property(t => t.StufeNachrichten).HasConversion<string>().HasMaxLength(20);
        builder.Property(t => t.StufeEnde).HasConversion<string>().HasMaxLength(20);
        builder.Property(t => t.Bezug).HasConversion<string>().HasMaxLength(20);
        builder.PrimitiveCollection(t => t.FunktionenAus).HasField("_funktionenAus");
        builder.PrimitiveCollection(t => t.GruppenAus).HasField("_gruppenAus");
        builder.PrimitiveCollection(t => t.GruppenVorauswahl).HasField("_gruppenVorauswahl");
        builder.PrimitiveCollection(t => t.Startrollen).HasField("_startrollen");
    }
}

internal sealed class EinrueckoptionKonfiguration : IEntityTypeConfiguration<Einrueckoption>
{
    public void Configure(EntityTypeBuilder<Einrueckoption> builder)
    {
        builder.ToTable("Einrueckoptionen");
        builder.HasKey(o => o.Id);
        builder.Property(o => o.Id).ValueGeneratedNever();
        builder.Property(o => o.Code).HasMaxLength(Einrueckoption.CodeMaxLaenge);
        builder.Property(o => o.Name).HasMaxLength(Einrueckoption.NameMaxLaenge);
        builder.Property(o => o.Kategorie).HasConversion<string>().HasMaxLength(20);
        builder.HasIndex(o => new { o.TenantId, o.Code }).IsUnique();
    }
}

internal sealed class SpezialrolleKonfiguration : IEntityTypeConfiguration<Spezialrolle>
{
    public void Configure(EntityTypeBuilder<Spezialrolle> builder)
    {
        builder.ToTable("Spezialrollen");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.Property(r => r.Name).HasMaxLength(Spezialrolle.NameMaxLaenge);
        builder.Property(r => r.Farbe).HasMaxLength(7);
        builder.Property(r => r.Kategorie).HasConversion<string>().HasMaxLength(20);
    }
}

internal sealed class VorlageExterneKonfiguration : IEntityTypeConfiguration<VorlageExterne>
{
    public void Configure(EntityTypeBuilder<VorlageExterne> builder)
    {
        builder.ToTable("VorlagenExterne");
        builder.HasKey(v => v.Id);
        builder.Property(v => v.Id).ValueGeneratedNever();
        builder.Property(v => v.Name).HasMaxLength(VorlageExterne.NameMaxLaenge);
        builder.Property(v => v.Beschreibung).HasMaxLength(VorlageExterne.BeschreibungMaxLaenge);
        builder.Property(v => v.Kuerzel).HasMaxLength(VorlageExterne.KuerzelMaxLaenge);
        builder.Property(v => v.Farbe).HasMaxLength(7);
        // Spezialrollen werden nur deaktiviert, nie gelöscht; der Fremdschlüssel hält das fest.
        builder.HasOne<Spezialrolle>().WithMany().HasForeignKey(v => v.SpezialrolleId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class EinsatzeinstellungenKonfiguration : IEntityTypeConfiguration<Einsatzeinstellungen>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public void Configure(EntityTypeBuilder<Einsatzeinstellungen> builder)
    {
        builder.ToTable("Einstellungen");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();
        builder.Property(e => e.StandardTon).HasMaxLength(30);
        builder.HasIndex(e => e.TenantId).IsUnique();
        builder.Property(e => e.Status)
            .HasConversion(
                v => JsonSerializer.Serialize(v, Json),
                s => string.IsNullOrEmpty(s) ? Statusvorgaben.Vorgabe : JsonSerializer.Deserialize<Statusvorgaben>(s, Json) ?? Statusvorgaben.Vorgabe,
                new ValueComparer<Statusvorgaben>(
                    (a, b) => JsonSerializer.Serialize(a, Json) == JsonSerializer.Serialize(b, Json),
                    v => JsonSerializer.Serialize(v, Json).GetHashCode(StringComparison.Ordinal),
                    v => JsonSerializer.Deserialize<Statusvorgaben>(JsonSerializer.Serialize(v, Json), Json)!))
            .IsRequired();
    }
}
