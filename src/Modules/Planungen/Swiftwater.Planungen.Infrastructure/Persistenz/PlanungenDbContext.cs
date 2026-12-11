using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Swiftwater.Infrastructure.Datenbank;
using Swiftwater.Planungen.Domain;
using Swiftwater.SharedKernel;

namespace Swiftwater.Planungen.Infrastructure.Persistenz;

/// <summary>Planungen, Anmeldungen und Übungselemente; Daten des Mandanten, Schema «planungen».</summary>
public sealed class PlanungenDbContext(DbContextOptions<PlanungenDbContext> options, IMandantKontext mandantKontext)
    : MandantDbContext(options, mandantKontext)
{
    public override string Schema => "planungen";

    public DbSet<Planung> Planungen => Set<Planung>();

    public DbSet<Anmeldung> Anmeldungen => Set<Anmeldung>();

    public DbSet<Uebungselement> Elemente => Set<Uebungselement>();
}

internal sealed class PlanungKonfiguration : IEntityTypeConfiguration<Planung>
{
    public void Configure(EntityTypeBuilder<Planung> b)
    {
        b.ToTable("Planungen");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Titel).HasMaxLength(Planung.TitelMax);
        b.Property(x => x.Meldung).HasMaxLength(Planung.MeldungMax);
        b.Property(x => x.Ort).HasMaxLength(Planung.OrtMax);
        b.Property(x => x.Angaben).HasMaxLength(Planung.AngabenMax);
        b.Ignore(x => x.IstGestartet);
        b.PrimitiveCollection(x => x.Uebungsleitung).HasField("_uebungsleitung");
        b.PrimitiveCollection(x => x.Gruppen).HasField("_gruppen");
        b.PrimitiveCollection(x => x.Personen).HasField("_personen");
        b.PrimitiveCollection(x => x.AnmeldungGruppen).HasField("_anmeldungGruppen");
        b.Property(x => x.Partner).HasField("_partner").UsePropertyAccessMode(PropertyAccessMode.Field)
            .HasConversion(
                v => JsonSerializer.Serialize(v, JsonSerializerOptions.Web),
                v => JsonSerializer.Deserialize<List<PlanungPartner>>(v, JsonSerializerOptions.Web) ?? new List<PlanungPartner>(),
                new ValueComparer<IReadOnlyList<PlanungPartner>>(
                    (a, b) => JsonSerializer.Serialize(a, JsonSerializerOptions.Web) == JsonSerializer.Serialize(b, JsonSerializerOptions.Web),
                    v => JsonSerializer.Serialize(v, JsonSerializerOptions.Web).GetHashCode(StringComparison.Ordinal),
                    v => v.ToList()))
            .HasMaxLength(20000);
        b.HasIndex(x => new { x.TenantId, x.EinsatzId });
    }
}

internal sealed class AnmeldungKonfiguration : IEntityTypeConfiguration<Anmeldung>
{
    public void Configure(EntityTypeBuilder<Anmeldung> b)
    {
        b.ToTable("Anmeldungen");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Bemerkung).HasMaxLength(Anmeldung.BemerkungMax);
        b.HasIndex(x => new { x.TenantId, x.PlanungId, x.KontoId }).IsUnique();
        b.HasIndex(x => new { x.TenantId, x.KontoId });
        b.HasOne<Planung>().WithMany().HasForeignKey(x => x.PlanungId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class UebungselementKonfiguration : IEntityTypeConfiguration<Uebungselement>
{
    public void Configure(EntityTypeBuilder<Uebungselement> b)
    {
        b.ToTable("Elemente");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Art).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.Meldung).HasMaxLength(Uebungselement.MeldungMax);
        b.Property(x => x.Name).HasMaxLength(Uebungselement.NameMax);
        b.Property(x => x.Beschreibung).HasMaxLength(Uebungselement.BeschreibungMax);
        b.Property(x => x.Kuerzel).HasMaxLength(Uebungselement.KuerzelMax);
        b.Property(x => x.Farbe).HasMaxLength(7);

        // Gleichzeitige Freigaben (von Hand und automatisch): nur eine gewinnt.
        b.Property(x => x.Freigegeben).IsConcurrencyToken();
        b.Ignore(x => x.IstFreigegeben);
        b.HasIndex(x => new { x.TenantId, x.PlanungId });
        b.HasOne<Planung>().WithMany().HasForeignKey(x => x.PlanungId).OnDelete(DeleteBehavior.Cascade);
    }
}
