using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Swiftwater.Identitaet.Domain.Einmaltokens;
using Swiftwater.Identitaet.Domain.Konten;
using Swiftwater.Identitaet.Domain.Mitgliedschaften;
using Swiftwater.Identitaet.Domain.Richtlinien;
using Swiftwater.Identitaet.Domain.Sitzungen;

namespace Swiftwater.Identitaet.Infrastructure.Persistenz.Katalog;

internal sealed class KontoKonfiguration : IEntityTypeConfiguration<Konto>
{
    public void Configure(EntityTypeBuilder<Konto> builder)
    {
        builder.ToTable("Konten");
        builder.HasKey(k => k.Id);
        builder.Property(k => k.Id).ValueGeneratedNever();
        builder.Property(k => k.Anmeldename).HasMaxLength(Konto.AnmeldenameMaxLaenge);
        builder.Property(k => k.NormalisierterAnmeldename).HasMaxLength(Konto.AnmeldenameMaxLaenge);
        builder.HasIndex(k => k.NormalisierterAnmeldename).IsUnique();
        builder.Property(k => k.Name).HasMaxLength(Konto.NameMaxLaenge);
        builder.Property(k => k.Email).HasMaxLength(Konto.EmailMaxLaenge);
        builder.Property(k => k.NormalisierteEmail).HasMaxLength(Konto.EmailMaxLaenge);
        builder.HasIndex(k => k.NormalisierteEmail).IsUnique().HasFilter("[NormalisierteEmail] IS NOT NULL");
        builder.Property(k => k.PasswortHash).HasMaxLength(500).IsUnicode(false);
        builder.Property(k => k.TotpSchluessel).HasMaxLength(64).IsUnicode(false);
        builder.Property(k => k.TotpSchluesselNeu).HasMaxLength(64).IsUnicode(false);
        builder.PrimitiveCollection(k => k.Wiederherstellungscodes).HasField("_wiederherstellungscodes");
        builder.Ignore(k => k.ZweiFaktorAktiv);
        builder.Property(k => k.Sprache).HasMaxLength(2).IsUnicode(false);
        builder.Property(k => k.Geschwindigkeit).HasMaxLength(5).IsUnicode(false);
        builder.Property(k => k.Profilbild).HasMaxLength(Profilbild.MaxLaenge).IsUnicode(false);
    }
}

internal sealed class SitzungKonfiguration : IEntityTypeConfiguration<Sitzung>
{
    public void Configure(EntityTypeBuilder<Sitzung> builder)
    {
        builder.ToTable("Sitzungen");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.Property(s => s.Art).HasConversion<byte>();
        builder.Property(s => s.Geraet).HasMaxLength(Sitzung.GeraetMaxLaenge);
        builder.Property(s => s.AppVersion).HasMaxLength(Sitzung.AppVersionMaxLaenge);
        builder.Property(s => s.PushKennung).HasMaxLength(Sitzung.PushKennungMaxLaenge);
        builder.Property(s => s.TokenHash).HasMaxLength(32).IsFixedLength();
        builder.Property(s => s.VorherigerTokenHash).HasMaxLength(32).IsFixedLength();
        builder.HasIndex(s => s.TokenHash).IsUnique();
        builder.HasIndex(s => s.VorherigerTokenHash);
        builder.HasIndex(s => s.KontoId);
        builder.HasOne<Konto>().WithMany().HasForeignKey(s => s.KontoId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class MitgliedschaftKonfiguration : IEntityTypeConfiguration<Mitgliedschaft>
{
    public void Configure(EntityTypeBuilder<Mitgliedschaft> builder)
    {
        builder.ToTable("Mitgliedschaften");
        builder.HasKey(m => m.Id);
        builder.Property(m => m.Id).ValueGeneratedNever();
        builder.Property(m => m.Status).HasConversion<byte>();
        builder.HasIndex(m => new { m.KontoId, m.MandantId }).IsUnique();
        builder.HasIndex(m => m.MandantId);
        builder.HasOne<Konto>().WithMany().HasForeignKey(m => m.KontoId).OnDelete(DeleteBehavior.Cascade);
        builder.Property(m => m.Telefon).HasMaxLength(Mitgliedschaft.TelefonMaxLaenge);
        builder.Ignore(m => m.IstAktiv);
    }
}

internal sealed class RichtlinieKonfiguration : IEntityTypeConfiguration<MandantRichtlinie>
{
    public void Configure(EntityTypeBuilder<MandantRichtlinie> builder)
    {
        builder.ToTable("Richtlinien");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).HasColumnName("MandantId").ValueGeneratedNever();
        builder.PrimitiveCollection(r => r.VerboteneBegriffe).HasField("_verboteneBegriffe");
        builder.Ignore(r => r.Regeln);
    }
}

internal sealed class EinmaltokenKonfiguration : IEntityTypeConfiguration<Einmaltoken>
{
    public void Configure(EntityTypeBuilder<Einmaltoken> builder)
    {
        builder.ToTable("Einmaltokens");
        builder.HasKey(t => t.Id);
        builder.Property(t => t.Id).ValueGeneratedNever();
        builder.Property(t => t.Zweck).HasConversion<byte>();
        builder.Property(t => t.Hash).HasMaxLength(32).IsFixedLength();
        builder.HasIndex(t => t.Hash).IsUnique();
        builder.HasIndex(t => new { t.KontoId, t.Zweck });
        builder.HasOne<Konto>().WithMany().HasForeignKey(t => t.KontoId).OnDelete(DeleteBehavior.Cascade);
    }
}
