using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Swiftwater.Infrastructure.Datenbank;
using Swiftwater.Organisation.Domain.Verfuegbarkeit;

namespace Swiftwater.Organisation.Infrastructure.Persistenz.Verfuegbarkeit;

/// <summary>
/// Abwesenheiten und Einsatzzeiten; gehören dem Konto und gelten in allen oder gewählten Organisationen,
/// darum in der gemeinsamen Datenbank, Schema «verfuegbarkeit» (ADR 0017).
/// </summary>
public sealed class VerfuegbarkeitDbContext(DbContextOptions<VerfuegbarkeitDbContext> options) : ModulDbContext(options)
{
    public override string Schema => "verfuegbarkeit";

    public DbSet<Abwesenheit> Abwesenheiten => Set<Abwesenheit>();

    public DbSet<Einsatzzeitregel> Regeln => Set<Einsatzzeitregel>();
}

internal sealed class AbwesenheitKonfiguration : IEntityTypeConfiguration<Abwesenheit>
{
    public void Configure(EntityTypeBuilder<Abwesenheit> builder)
    {
        builder.ToTable("Abwesenheiten");
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).ValueGeneratedNever();
        builder.Property(a => a.Bemerkung).HasMaxLength(Abwesenheit.BemerkungMaxLaenge);
        builder.PrimitiveCollection(a => a.Mandanten).HasField("_mandanten");
        builder.HasIndex(a => new { a.KontoId, a.Bis });
    }
}

internal sealed class EinsatzzeitregelKonfiguration : IEntityTypeConfiguration<Einsatzzeitregel>
{
    public void Configure(EntityTypeBuilder<Einsatzzeitregel> builder)
    {
        builder.ToTable("Regeln");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.Property(r => r.Bemerkung).HasMaxLength(Einsatzzeitregel.BemerkungMaxLaenge);
        builder.PrimitiveCollection(r => r.Mandanten).HasField("_mandanten");
        builder.HasIndex(r => r.KontoId);
    }
}
