using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Swiftwater.Infrastructure.Datenbank;
using Swiftwater.Planungen.Domain;
using Swiftwater.SharedKernel;

namespace Swiftwater.Planungen.Infrastructure.Persistenz;

/// <summary>Planungen und Anmeldungen; Daten des Mandanten, Schema «planungen».</summary>
public sealed class PlanungenDbContext(DbContextOptions<PlanungenDbContext> options, IMandantKontext mandantKontext)
    : MandantDbContext(options, mandantKontext)
{
    public override string Schema => "planungen";

    public DbSet<Planung> Planungen => Set<Planung>();

    public DbSet<Anmeldung> Anmeldungen => Set<Anmeldung>();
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
