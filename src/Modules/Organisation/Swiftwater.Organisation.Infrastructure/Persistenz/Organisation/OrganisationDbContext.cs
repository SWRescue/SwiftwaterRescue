using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Swiftwater.Infrastructure.Datenbank;
using Swiftwater.Organisation.Domain.Ausbildung;
using Swiftwater.Organisation.Domain.Einstellungen;
using Swiftwater.Organisation.Domain.Gruppen;
using Swiftwater.SharedKernel;

namespace Swiftwater.Organisation.Infrastructure.Persistenz.Organisation;

/// <summary>Einsatzgruppen, Ausbildung und Einstellungen; Daten des Mandanten, Schema «organisation».</summary>
public sealed class OrganisationDbContext(DbContextOptions<OrganisationDbContext> options, IMandantKontext mandantKontext)
    : MandantDbContext(options, mandantKontext)
{
    public override string Schema => "organisation";

    public DbSet<Einsatzgruppe> Gruppen => Set<Einsatzgruppe>();

    public DbSet<Faehigkeit> Faehigkeiten => Set<Faehigkeit>();

    public DbSet<Ausbildungseintrag> Ausbildungen => Set<Ausbildungseintrag>();

    public DbSet<Organisationseinstellungen> Einstellungen => Set<Organisationseinstellungen>();

    public DbSet<RechtlicheAngaben> Rechtliches => Set<RechtlicheAngaben>();

    public DbSet<Datenschutzauszug> Datenschutzauszuege => Set<Datenschutzauszug>();

    public DbSet<Einsatzsicherung> Einsatzsicherungen => Set<Einsatzsicherung>();
}

internal sealed class EinsatzsicherungKonfiguration : IEntityTypeConfiguration<Einsatzsicherung>
{
    public void Configure(EntityTypeBuilder<Einsatzsicherung> builder)
    {
        builder.ToTable("Einsatzsicherungen");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.HasIndex(s => s.EinsatzId);
    }
}

internal sealed class EinsatzgruppeKonfiguration : IEntityTypeConfiguration<Einsatzgruppe>
{
    public void Configure(EntityTypeBuilder<Einsatzgruppe> builder)
    {
        builder.ToTable("Gruppen");
        builder.HasKey(g => g.Id);
        builder.Property(g => g.Id).ValueGeneratedNever();
        builder.Property(g => g.Name).HasMaxLength(Einsatzgruppe.NameMaxLaenge);
        builder.Property(g => g.Farbe).HasMaxLength(7);
        builder.PrimitiveCollection(g => g.Mitglieder).HasField("_mitglieder");
    }
}

internal sealed class FaehigkeitKonfiguration : IEntityTypeConfiguration<Faehigkeit>
{
    public void Configure(EntityTypeBuilder<Faehigkeit> builder)
    {
        builder.ToTable("Faehigkeiten");
        builder.HasKey(f => f.Id);
        builder.Property(f => f.Id).ValueGeneratedNever();
        builder.Property(f => f.Name).HasMaxLength(Faehigkeit.NameMaxLaenge);
        builder.Property(f => f.Kategorie).HasMaxLength(Faehigkeit.KategorieMaxLaenge);
        builder.Property(f => f.Beschreibung).HasMaxLength(Faehigkeit.BeschreibungMaxLaenge);
        builder.PrimitiveCollection(f => f.GiltFuerGruppen).HasField("_giltFuerGruppen");
        builder.PrimitiveCollection(f => f.PflichtGruppen).HasField("_pflichtGruppen");
    }
}

internal sealed class AusbildungseintragKonfiguration : IEntityTypeConfiguration<Ausbildungseintrag>
{
    public void Configure(EntityTypeBuilder<Ausbildungseintrag> builder)
    {
        builder.ToTable("Ausbildungen");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();
        builder.Property(e => e.Bemerkung).HasMaxLength(Ausbildungseintrag.BemerkungMaxLaenge);
        builder.HasIndex(e => new { e.TenantId, e.KontoId });
        builder.HasOne<Faehigkeit>().WithMany().HasForeignKey(e => e.FaehigkeitId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class EinstellungenKonfiguration : IEntityTypeConfiguration<Organisationseinstellungen>
{
    public void Configure(EntityTypeBuilder<Organisationseinstellungen> builder)
    {
        builder.ToTable("Einstellungen");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();
        builder.Property(e => e.Vorgabesprache).HasMaxLength(2);
        builder.HasIndex(e => e.TenantId).IsUnique();
    }
}

internal sealed class RechtlichesKonfiguration : IEntityTypeConfiguration<RechtlicheAngaben>
{
    public void Configure(EntityTypeBuilder<RechtlicheAngaben> builder)
    {
        builder.ToTable("Rechtliches");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();
        builder.Property(e => e.Name).HasMaxLength(RechtlicheAngaben.KurzMax);
        builder.Property(e => e.Verantwortlich).HasMaxLength(RechtlicheAngaben.KurzMax);
        builder.Property(e => e.Adresse).HasMaxLength(RechtlicheAngaben.MittelMax);
        builder.Property(e => e.Kontakt).HasMaxLength(RechtlicheAngaben.MittelMax);
        builder.Property(e => e.Datenschutzkontakt).HasMaxLength(RechtlicheAngaben.MittelMax);
        builder.Property(e => e.Hosting).HasMaxLength(RechtlicheAngaben.MittelMax);
        builder.Property(e => e.ZusatzImpressum).HasMaxLength(RechtlicheAngaben.LangMax);
        builder.Property(e => e.ZusatzDatenschutz).HasMaxLength(RechtlicheAngaben.LangMax);
        builder.HasIndex(e => e.TenantId).IsUnique();
    }
}

internal sealed class DatenschutzauszugKonfiguration : IEntityTypeConfiguration<Datenschutzauszug>
{
    public void Configure(EntityTypeBuilder<Datenschutzauszug> builder)
    {
        builder.ToTable("Datenschutzauszuege");
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).ValueGeneratedNever();
        builder.Property(a => a.Art).HasMaxLength(20);
        builder.Property(a => a.Format).HasMaxLength(10);
        builder.Property(a => a.ErstelltVonName).HasMaxLength(Datenschutzauszug.NameMax);
        builder.Property(a => a.BetroffenName).HasMaxLength(Datenschutzauszug.NameMax);
        builder.HasIndex(a => a.Zeit);
    }
}
