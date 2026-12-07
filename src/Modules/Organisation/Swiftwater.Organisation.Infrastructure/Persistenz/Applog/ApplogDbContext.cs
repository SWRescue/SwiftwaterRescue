using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Swiftwater.Infrastructure.Datenbank;
using Swiftwater.Organisation.Domain.Applog;
using Swiftwater.SharedKernel;

namespace Swiftwater.Organisation.Infrastructure.Persistenz.Applog;

/// <summary>
/// Applikationslog; Daten des Mandanten, Schema «applog». Eigener DbContext, damit ein Logeintrag nie
/// ungespeicherte Änderungen eines Anwendungsfalls mitspeichert.
/// </summary>
public sealed class ApplogDbContext(DbContextOptions<ApplogDbContext> options, IMandantKontext mandantKontext)
    : MandantDbContext(options, mandantKontext)
{
    public override string Schema => "applog";

    public DbSet<Logeintrag> Eintraege => Set<Logeintrag>();
}

internal sealed class LogeintragKonfiguration : IEntityTypeConfiguration<Logeintrag>
{
    public void Configure(EntityTypeBuilder<Logeintrag> builder)
    {
        builder.ToTable("Eintraege");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedOnAdd();
        builder.Property(e => e.Bereich).HasMaxLength(Logeintrag.BereichMaxLaenge);
        builder.Property(e => e.Text).HasMaxLength(Logeintrag.TextMaxLaenge);
        builder.HasIndex(e => new { e.TenantId, e.Zeit });
    }
}
