using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Swiftwater.Einsaetze.Domain;
using Swiftwater.Infrastructure.Datenbank;
using Swiftwater.SharedKernel;

namespace Swiftwater.Einsaetze.Infrastructure.Persistenz;

/// <summary>Einsätze mit Teilnahmen, Nachrichten, Rettlingen, Externen und Log; Daten des Mandanten, Schema «einsatz».</summary>
public sealed class EinsatzDbContext(DbContextOptions<EinsatzDbContext> options, IMandantKontext mandantKontext)
    : MandantDbContext(options, mandantKontext)
{
    public override string Schema => "einsatz";

    public DbSet<Einsatz> Einsaetze => Set<Einsatz>();

    public DbSet<Teilnahme> Teilnahmen => Set<Teilnahme>();

    public DbSet<Nachricht> Nachrichten => Set<Nachricht>();

    public DbSet<Lesestand> Lesestaende => Set<Lesestand>();

    public DbSet<Rettling> Rettlinge => Set<Rettling>();

    public DbSet<Externe> Externe => Set<Externe>();

    public DbSet<Logeintrag> Log => Set<Logeintrag>();

    public DbSet<Aufzeichnungsabschnitt> Aufzeichnungsabschnitte => Set<Aufzeichnungsabschnitt>();

    public DbSet<Spurpunkt> Spurpunkte => Set<Spurpunkt>();

    public DbSet<Einsichtseinstellung> Einsichtseinstellungen => Set<Einsichtseinstellung>();

    public DbSet<Anonymisierungseinstellung> Anonymisierungseinstellungen => Set<Anonymisierungseinstellung>();

    public DbSet<Revieweinrichtung> Revieweinrichtungen => Set<Revieweinrichtung>();

    public DbSet<Review> Reviews => Set<Review>();

    public DbSet<Reviewbild> Reviewbilder => Set<Reviewbild>();

    public DbSet<Reviewsicherung> Reviewsicherungen => Set<Reviewsicherung>();

    public DbSet<Feedbackanfrage> Feedbackanfragen => Set<Feedbackanfrage>();

    public DbSet<Feedbackantwort> Feedbackantworten => Set<Feedbackantwort>();

    public DbSet<OeffentlicherLink> OeffentlicheLinks => Set<OeffentlicherLink>();

    public DbSet<Verbund> Verbuende => Set<Verbund>();

    public DbSet<Verbundnachricht> Verbundnachrichten => Set<Verbundnachricht>();

    /// <summary>Die Push-Geräte liegen im Unterordner Push mit eigenem DbContext.</summary>
    protected override bool KonfigurationGehoertZu(Type konfiguration) =>
        base.KonfigurationGehoertZu(konfiguration) && konfiguration.Namespace?.EndsWith(".Push", StringComparison.Ordinal) != true;
}

internal sealed class EinsatzKonfiguration : IEntityTypeConfiguration<Einsatz>
{
    public void Configure(EntityTypeBuilder<Einsatz> builder)
    {
        builder.ToTable("Einsaetze");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();
        builder.Property(e => e.Typname).HasMaxLength(100);
        builder.Property(e => e.Typfarbe).HasMaxLength(7);
        builder.Property(e => e.Kategorie).HasMaxLength(20);
        builder.Property(e => e.Meldung).HasMaxLength(Einsatz.MeldungMaxLaenge);
        builder.PrimitiveCollection(e => e.Gruppen).HasField("_gruppen");
        builder.PrimitiveCollection(e => e.Personen).HasField("_personen");
        builder.PrimitiveCollection(e => e.Uebungsleitung).HasField("_uebungsleitung");
        builder.PrimitiveCollection(e => e.Anonymisiert).HasField("_anonymisiert");
        builder.HasIndex(e => e.Beendet);
        builder.HasIndex(e => e.PlanungId);
        builder.Property(e => e.Aufzeichnung).HasMaxLength(20).HasDefaultValue(Aufzeichnungszustand.Aus);
        builder.Ignore(e => e.ZeichnetAuf);
    }
}

internal sealed class TeilnahmeKonfiguration : IEntityTypeConfiguration<Teilnahme>
{
    public void Configure(EntityTypeBuilder<Teilnahme> builder)
    {
        builder.ToTable("Teilnahmen");
        builder.HasKey(t => t.Id);
        builder.Property(t => t.Id).ValueGeneratedNever();
        builder.HasOne<Einsatz>().WithMany().HasForeignKey(t => t.EinsatzId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(t => new { t.EinsatzId, t.KontoId }).IsUnique();
        builder.HasIndex(t => new { t.KontoId, t.Ausgetreten });
        builder.Property(t => t.Status).HasMaxLength(20);
        builder.Property(t => t.StatusVorher).HasMaxLength(20);
        builder.Property(t => t.Zielart).HasMaxLength(20);
        builder.Property(t => t.ZielName).HasMaxLength(200);
        builder.Property(t => t.Folgezielart).HasMaxLength(20);
        builder.Property(t => t.EtaQuelle).HasMaxLength(20);
    }
}

internal sealed class EinsichtseinstellungKonfiguration : IEntityTypeConfiguration<Einsichtseinstellung>
{
    public void Configure(EntityTypeBuilder<Einsichtseinstellung> builder)
    {
        builder.ToTable("Einsichtseinstellungen");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();
        builder.Property(e => e.Art).HasMaxLength(20);
        builder.PrimitiveCollection(e => e.Knoepfe).HasField("_knoepfe");
    }
}

internal sealed class NachrichtKonfiguration : IEntityTypeConfiguration<Nachricht>
{
    public void Configure(EntityTypeBuilder<Nachricht> builder)
    {
        builder.ToTable("Nachrichten");
        builder.HasKey(n => n.Id);
        builder.Property(n => n.Id).ValueGeneratedNever();
        builder.Property(n => n.Text).HasMaxLength(Nachricht.TextMaxLaenge);
        builder.PrimitiveCollection(n => n.Empfaenger).HasField("_empfaenger");
        builder.HasOne<Einsatz>().WithMany().HasForeignKey(n => n.EinsatzId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(n => n.KontoId);
    }
}

internal sealed class LesestandKonfiguration : IEntityTypeConfiguration<Lesestand>
{
    public void Configure(EntityTypeBuilder<Lesestand> builder)
    {
        builder.ToTable("Lesestaende");
        builder.HasKey(l => l.Id);
        builder.Property(l => l.Id).ValueGeneratedNever();
        builder.HasOne<Einsatz>().WithMany().HasForeignKey(l => l.EinsatzId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(l => new { l.EinsatzId, l.KontoId }).IsUnique();
    }
}

internal sealed class RettlingKonfiguration : IEntityTypeConfiguration<Rettling>
{
    public void Configure(EntityTypeBuilder<Rettling> builder)
    {
        builder.ToTable("Rettlinge");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.Property(r => r.Name).HasMaxLength(Rettling.NameMaxLaenge);
        builder.Property(r => r.Beschreibung).HasMaxLength(Rettling.BeschreibungMaxLaenge);
        builder.Ignore(r => r.Stand);
        builder.HasOne<Einsatz>().WithMany().HasForeignKey(r => r.EinsatzId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class ExterneKonfiguration : IEntityTypeConfiguration<Externe>
{
    public void Configure(EntityTypeBuilder<Externe> builder)
    {
        builder.ToTable("Externe");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.Name).HasMaxLength(Externe.NameMaxLaenge);
        builder.Property(x => x.Beschreibung).HasMaxLength(Externe.BeschreibungMaxLaenge);
        builder.Property(x => x.Kuerzel).HasMaxLength(Externe.KuerzelMaxLaenge);
        builder.Property(x => x.Farbe).HasMaxLength(7);
        builder.HasOne<Einsatz>().WithMany().HasForeignKey(x => x.EinsatzId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class LogeintragKonfiguration : IEntityTypeConfiguration<Logeintrag>
{
    public void Configure(EntityTypeBuilder<Logeintrag> builder)
    {
        builder.ToTable("Log");
        builder.HasKey(l => l.Id);
        builder.Property(l => l.Id).ValueGeneratedOnAdd();
        builder.Property(l => l.Art).HasMaxLength(40);
        builder.Property(l => l.Daten).HasMaxLength(Logeintrag.DatenMaxLaenge);
        builder.HasOne<Einsatz>().WithMany().HasForeignKey(l => l.EinsatzId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(l => l.KontoId);
    }
}

internal sealed class AufzeichnungsabschnittKonfiguration : IEntityTypeConfiguration<Aufzeichnungsabschnitt>
{
    public void Configure(EntityTypeBuilder<Aufzeichnungsabschnitt> builder)
    {
        builder.ToTable("Aufzeichnungsabschnitte");
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).ValueGeneratedNever();
        builder.HasOne<Einsatz>().WithMany().HasForeignKey(a => a.EinsatzId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(a => new { a.EinsatzId, a.Von });
    }
}

internal sealed class SpurpunktKonfiguration : IEntityTypeConfiguration<Spurpunkt>
{
    public void Configure(EntityTypeBuilder<Spurpunkt> builder)
    {
        builder.ToTable("Spurpunkte");
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).ValueGeneratedOnAdd();
        builder.Property(p => p.Art).HasMaxLength(20);
        builder.Property(p => p.Bezug).HasMaxLength(Spurpunkt.BezugMaxLaenge);
        builder.Property(p => p.Name).HasMaxLength(Spurpunkt.NameMaxLaenge);
        builder.HasOne<Einsatz>().WithMany().HasForeignKey(p => p.EinsatzId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(p => new { p.EinsatzId, p.Bezug, p.Zeit });
    }
}

internal sealed class AnonymisierungseinstellungKonfiguration : IEntityTypeConfiguration<Anonymisierungseinstellung>
{
    public void Configure(EntityTypeBuilder<Anonymisierungseinstellung> builder)
    {
        builder.ToTable("Anonymisierungseinstellungen");
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).ValueGeneratedNever();
        builder.Ignore(a => a.Stufen);
        builder.PrimitiveCollection(a => a.OhneSicherung).HasField("_ohneSicherung");
    }
}

internal sealed class RevieweinrichtungKonfiguration : IEntityTypeConfiguration<Revieweinrichtung>
{
    public void Configure(EntityTypeBuilder<Revieweinrichtung> builder)
    {
        builder.ToTable("Revieweinrichtungen");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.Property(r => r.Titel).HasMaxLength(Revieweinrichtung.TitelMaxLaenge);
        builder.Property(r => r.Organisation).HasMaxLength(Revieweinrichtung.TitelMaxLaenge);
        builder.Ignore(r => r.Felder);
        builder.Ignore(r => r.FeedbackFelder);
        builder.Ignore(r => r.FeedbackTypen);
        builder.Ignore(r => r.FeedbackMoeglich);
        builder.Property(r => r.FeedbackAn).HasDefaultValue(true);
        builder.Property(r => r.FeedbackTage).HasDefaultValue(7);
        builder.Property(r => r.FeedbackEinleitung).HasMaxLength(Revieweinrichtung.EinleitungMaxLaenge).HasDefaultValue(string.Empty);
        builder.Property(r => r.FeedbackTypenJson).HasDefaultValue("[]");
        builder.Property(r => r.FeedbackFelderJson).HasDefaultValue("[]");
        builder.PrimitiveCollection(r => r.Abschnitte).HasField("_abschnitte");
        builder.PrimitiveCollection(r => r.Downloads).HasField("_downloads");
    }
}

internal sealed class ReviewKonfiguration : IEntityTypeConfiguration<Review>
{
    public void Configure(EntityTypeBuilder<Review> builder)
    {
        builder.ToTable("Reviews");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.Ignore(r => r.Werte);
        builder.HasOne<Einsatz>().WithMany().HasForeignKey(r => r.EinsatzId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(r => r.EinsatzId).IsUnique();
    }
}

internal sealed class ReviewbildKonfiguration : IEntityTypeConfiguration<Reviewbild>
{
    public void Configure(EntityTypeBuilder<Reviewbild> builder)
    {
        builder.ToTable("Reviewbilder");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.Property(r => r.FeldId).HasMaxLength(20);
        builder.Property(r => r.Typ).HasMaxLength(10);
        builder.Property(r => r.Beschriftung).HasMaxLength(Reviewbild.BeschriftungMaxLaenge);
        builder.Ignore(r => r.Inhaltstyp);
        builder.Ignore(r => r.Marke);
        builder.HasOne<Einsatz>().WithMany().HasForeignKey(r => r.EinsatzId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(r => r.EinsatzId);
    }
}

internal sealed class ReviewsicherungKonfiguration : IEntityTypeConfiguration<Reviewsicherung>
{
    public void Configure(EntityTypeBuilder<Reviewsicherung> builder)
    {
        builder.ToTable("Reviewsicherungen");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.HasOne<Einsatz>().WithMany().HasForeignKey(r => r.EinsatzId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(r => r.EinsatzId).IsUnique();
    }
}

internal sealed class FeedbackanfrageKonfiguration : IEntityTypeConfiguration<Feedbackanfrage>
{
    public void Configure(EntityTypeBuilder<Feedbackanfrage> builder)
    {
        builder.ToTable("Feedbackanfragen");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.Property(r => r.Mitteilung).HasMaxLength(Feedbackanfrage.MitteilungMaxLaenge);
        builder.Ignore(r => r.Gefragte);
        builder.HasOne<Einsatz>().WithMany().HasForeignKey(r => r.EinsatzId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(r => r.EinsatzId).IsUnique();
    }
}

internal sealed class OeffentlicherLinkKonfiguration : IEntityTypeConfiguration<OeffentlicherLink>
{
    public void Configure(EntityTypeBuilder<OeffentlicherLink> builder)
    {
        builder.ToTable("OeffentlicheLinks");
        builder.HasKey(l => l.Id);
        builder.Property(l => l.Id).ValueGeneratedNever();
        builder.Property(l => l.TokenHash).HasMaxLength(64);
        builder.Property(l => l.TokenGeschuetzt).HasMaxLength(500);
        builder.Property(l => l.Titel).HasMaxLength(OeffentlicherLink.TitelMaxLaenge);
        builder.HasOne<Einsatz>().WithMany().HasForeignKey(l => l.EinsatzId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(l => l.TokenHash).IsUnique();
        builder.HasIndex(l => l.EinsatzId);
        builder.HasIndex(l => l.PlanungId);
    }
}

internal sealed class FeedbackantwortKonfiguration : IEntityTypeConfiguration<Feedbackantwort>
{
    public void Configure(EntityTypeBuilder<Feedbackantwort> builder)
    {
        builder.ToTable("Feedbackantworten");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.Ignore(r => r.Werte);
        builder.HasOne<Einsatz>().WithMany().HasForeignKey(r => r.EinsatzId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(r => new { r.EinsatzId, r.KontoId });
    }
}

internal sealed class VerbundKonfiguration : IEntityTypeConfiguration<Verbund>
{
    public void Configure(EntityTypeBuilder<Verbund> builder)
    {
        builder.ToTable("Verbuende");
        builder.HasKey(v => v.Id);
        builder.Property(v => v.Id).ValueGeneratedNever();
        builder.Property(v => v.GastgeberName).HasMaxLength(Verbund.NameMaxLaenge);
        builder.HasOne<Einsatz>().WithMany().HasForeignKey(v => v.EinsatzId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(v => v.EinsatzId).IsUnique();
        builder.HasIndex(v => v.Schluessel);
        builder.Ignore(v => v.Partner);
        builder.Ignore(v => v.Beteiligte);
        builder.Property<List<Verbundpartner>>("_partner")
            .HasColumnName("Partner")
            .HasConversion(v => JsonSerializer.Serialize(v, VerbundJson.Optionen), s => JsonSerializer.Deserialize<List<Verbundpartner>>(s, VerbundJson.Optionen) ?? new List<Verbundpartner>(), VerbundJson.Vergleich<List<Verbundpartner>>())
            .UsePropertyAccessMode(PropertyAccessMode.Field)
            .IsRequired();
        builder.Property<List<string>>("_beteiligte")
            .HasColumnName("Beteiligte")
            .HasConversion(v => JsonSerializer.Serialize(v, VerbundJson.Optionen), s => JsonSerializer.Deserialize<List<string>>(s, VerbundJson.Optionen) ?? new List<string>(), VerbundJson.Vergleich<List<string>>())
            .UsePropertyAccessMode(PropertyAccessMode.Field)
            .IsRequired();
    }
}

internal sealed class VerbundnachrichtKonfiguration : IEntityTypeConfiguration<Verbundnachricht>
{
    public void Configure(EntityTypeBuilder<Verbundnachricht> builder)
    {
        builder.ToTable("Verbundnachrichten");
        builder.HasKey(n => n.Id);
        builder.Property(n => n.Id).ValueGeneratedNever();
        builder.Property(n => n.Organisation).HasMaxLength(Verbund.NameMaxLaenge);
        builder.Property(n => n.Name).HasMaxLength(Verbund.NameMaxLaenge);
        builder.Property(n => n.Text).HasMaxLength(Verbundnachricht.TextMaxLaenge);
        builder.HasOne<Einsatz>().WithMany().HasForeignKey(n => n.EinsatzId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(n => new { n.EinsatzId, n.Kennung }).IsUnique();
        builder.HasIndex(n => n.KontoId);
    }
}

internal static class VerbundJson
{
    public static readonly JsonSerializerOptions Optionen = new(JsonSerializerDefaults.Web);

    public static ValueComparer<T> Vergleich<T>()
        where T : class =>
        new((a, b) => JsonSerializer.Serialize(a, Optionen) == JsonSerializer.Serialize(b, Optionen), v => JsonSerializer.Serialize(v, Optionen).GetHashCode(StringComparison.Ordinal), v => JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(v, Optionen), Optionen)!);
}
