using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Swiftwater.Identitaet.Domain.Konten;
using Swiftwater.Identitaet.Domain.Rollen;
using Swiftwater.Infrastructure.Datenbank;
using Swiftwater.SharedKernel;

namespace Swiftwater.Identitaet.Infrastructure.Persistenz.Organisation;

/// <summary>Benutzerrollen und Zuweisungen; Daten des Mandanten (gemeinsame oder eigene Datenbank), Schema «berechtigung».</summary>
public sealed class RollenDbContext(DbContextOptions<RollenDbContext> options, IMandantKontext mandantKontext)
    : MandantDbContext(options, mandantKontext)
{
    public override string Schema => "berechtigung";

    public DbSet<Benutzerrolle> Rollen => Set<Benutzerrolle>();

    public DbSet<Rollenzuweisung> Zuweisungen => Set<Rollenzuweisung>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        base.ConfigureConventions(configurationBuilder);
        configurationBuilder.Properties<KontoId>().HaveConversion<KontoIdKonverter>();
    }
}

internal sealed class BenutzerrolleKonfiguration : IEntityTypeConfiguration<Benutzerrolle>
{
    public void Configure(EntityTypeBuilder<Benutzerrolle> builder)
    {
        builder.ToTable("Rollen");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.Property(r => r.Name).HasMaxLength(Benutzerrolle.NameMaxLaenge);
        builder.PrimitiveCollection(r => r.Rechte).HasField("_rechte");
        builder.PrimitiveCollection(r => r.AufbietbareGruppen).HasField("_aufbietbareGruppen");
        builder.Ignore(r => r.AlleGruppenAufbieten);

        // BE-03: genau eine feste Rolle Systemadministrator je Mandant
        builder.HasIndex(r => new { r.TenantId, r.IstSystemadministrator }).IsUnique().HasFilter("[IstSystemadministrator] = 1");
    }
}

internal sealed class RollenzuweisungKonfiguration : IEntityTypeConfiguration<Rollenzuweisung>
{
    public void Configure(EntityTypeBuilder<Rollenzuweisung> builder)
    {
        builder.ToTable("Zuweisungen");
        builder.HasKey(z => z.Id);
        builder.Property(z => z.Id).ValueGeneratedNever();
        builder.HasIndex(z => new { z.TenantId, z.KontoId, z.RolleId }).IsUnique();
        builder.HasOne<Benutzerrolle>().WithMany().HasForeignKey(z => z.RolleId).OnDelete(DeleteBehavior.Cascade);
    }
}
