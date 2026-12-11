using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Swiftwater.Plattform.Domain.Mandanten;

namespace Swiftwater.Plattform.Infrastructure.Persistenz;

internal sealed class MandantKonfiguration : IEntityTypeConfiguration<Mandant>
{
    public void Configure(EntityTypeBuilder<Mandant> builder)
    {
        builder.ToTable("Mandanten");
        builder.HasKey(m => m.Id);
        builder.Property(m => m.Id).ValueGeneratedNever();

        builder.Property(m => m.Kennung)
            .HasConversion(k => k.Wert, wert => MandantKennung.AusDatenbank(wert))
            .HasMaxLength(MandantKennung.MaxLaenge)
            .IsUnicode(false);
        builder.HasIndex(m => m.Kennung).IsUnique();

        builder.Property(m => m.Name).HasMaxLength(Mandant.NameMaxLaenge);
        builder.Property(m => m.Status).HasConversion<byte>();
        builder.Property(m => m.EigeneVerbindung).HasMaxLength(Mandant.VerbindungsnameMaxLaenge).IsUnicode(false);
        builder.Property(m => m.LetzteVersion).HasMaxLength(Mandant.VersionMaxLaenge).IsUnicode(false);
        builder.Ignore(m => m.IstAktiv);
        builder.Ignore(m => m.Verbindungsname);
    }
}
