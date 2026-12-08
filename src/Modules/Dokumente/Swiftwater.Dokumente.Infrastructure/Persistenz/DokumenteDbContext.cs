using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Swiftwater.Dokumente.Domain;
using Swiftwater.Infrastructure.Datenbank;
using Swiftwater.SharedKernel;

namespace Swiftwater.Dokumente.Infrastructure.Persistenz;

/// <summary>Dokumentenablage und Fotos; Daten des Mandanten, Schema «dokumente».</summary>
public sealed class DokumenteDbContext(DbContextOptions<DokumenteDbContext> options, IMandantKontext mandantKontext)
    : MandantDbContext(options, mandantKontext)
{
    public override string Schema => "dokumente";

    public DbSet<Ordner> Ordner => Set<Ordner>();

    public DbSet<Dokument> Dokumente => Set<Dokument>();

    public DbSet<Dateiversion> Versionen => Set<Dateiversion>();

    public DbSet<Dateitext> Texte => Set<Dateitext>();

    public DbSet<Dateiinhalt> Inhalte => Set<Dateiinhalt>();

    public DbSet<Lesebestaetigung> Lesebestaetigungen => Set<Lesebestaetigung>();

    public DbSet<Merkeintrag> Merkeintraege => Set<Merkeintrag>();

    public DbSet<Vorschlag> Vorschlaege => Set<Vorschlag>();

    public DbSet<Externfreigabe> Freigaben => Set<Externfreigabe>();

    public DbSet<Ablageeinstellungen> Ablageeinstellungen => Set<Ablageeinstellungen>();

    public DbSet<Foto> Fotos => Set<Foto>();

    public DbSet<Fotodaten> Fotodaten => Set<Fotodaten>();

    public DbSet<Fotoeinstellungen> Fotoeinstellungen => Set<Fotoeinstellungen>();
}

/// <summary>Listen und Werte als JSON-Spalte.</summary>
internal static class JsonSpalte
{
    private static readonly JsonSerializerOptions Optionen = new(JsonSerializerDefaults.Web);

    public static void Liste<TEntitaet, T>(EntityTypeBuilder<TEntitaet> b, string feld, string spalte, int? laenge)
        where TEntitaet : class
    {
        var p = b.Property<List<T>>(feld)
            .HasColumnName(spalte)
            .HasConversion(
                v => JsonSerializer.Serialize(v, Optionen),
                s => JsonSerializer.Deserialize<List<T>>(s, Optionen) ?? new List<T>(),
                new ValueComparer<List<T>>((a, c) => a!.SequenceEqual(c!), v => v.Count, v => v.ToList()))
            .UsePropertyAccessMode(PropertyAccessMode.Field)
            .IsRequired();
        if (laenge is { } l)
        {
            p.HasMaxLength(l);
        }
    }

    public static void Wert<TEntitaet, T>(EntityTypeBuilder<TEntitaet> b, System.Linq.Expressions.Expression<Func<TEntitaet, T>> eigenschaft)
        where TEntitaet : class
        where T : class =>
        b.Property(eigenschaft)
            .HasConversion(
                v => JsonSerializer.Serialize(v, Optionen),
                s => JsonSerializer.Deserialize<T>(s, Optionen)!)
            .IsRequired();
}

internal sealed class OrdnerKonfiguration : IEntityTypeConfiguration<Ordner>
{
    public void Configure(EntityTypeBuilder<Ordner> b)
    {
        b.ToTable("Ordner");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Name).HasMaxLength(Ordner.NameMax);
        JsonSpalte.Wert(b, x => x.Lesen);
        JsonSpalte.Wert(b, x => x.Redaktion);
        JsonSpalte.Wert(b, x => x.Vorschlagen);
    }
}

internal sealed class DokumentKonfiguration : IEntityTypeConfiguration<Dokument>
{
    public void Configure(EntityTypeBuilder<Dokument> b)
    {
        b.ToTable("Dokumente");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.HasIndex(x => new { x.TenantId, x.OrdnerId });
        b.Property(x => x.Art).HasMaxLength(10);
        b.Property(x => x.Titel).HasMaxLength(Dokument.TitelMax);
        b.Property(x => x.Beschreibung).HasMaxLength(Dokument.BeschreibungMax);
        b.Property(x => x.Url).HasMaxLength(Dokument.UrlMax);
        b.Ignore(x => x.Schlagwoerter);
        b.Ignore(x => x.Einsatztypen);
        b.Ignore(x => x.Standorte);
        b.Ignore(x => x.Frist);
        JsonSpalte.Liste<Dokument, string>(b, "_schlagwoerter", "Schlagwoerter", 2000);
        JsonSpalte.Liste<Dokument, Guid>(b, "_einsatztypen", "Einsatztypen", null);
        JsonSpalte.Liste<Dokument, Guid>(b, "_standorte", "Standorte", null);
        JsonSpalte.Wert(b, x => x.Bestaetigung);
    }
}

internal sealed class DateiversionKonfiguration : IEntityTypeConfiguration<Dateiversion>
{
    public void Configure(EntityTypeBuilder<Dateiversion> b)
    {
        b.ToTable("Versionen");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.HasIndex(x => new { x.TenantId, x.DokumentId });
        b.Property(x => x.Dateiname).HasMaxLength(150);
        b.Property(x => x.Inhaltstyp).HasMaxLength(100);
    }
}

internal sealed class DateitextKonfiguration : IEntityTypeConfiguration<Dateitext>
{
    public void Configure(EntityTypeBuilder<Dateitext> b)
    {
        b.ToTable("Texte");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.HasIndex(x => new { x.TenantId, x.DokumentId });
    }
}

internal sealed class DateiinhaltKonfiguration : IEntityTypeConfiguration<Dateiinhalt>
{
    public void Configure(EntityTypeBuilder<Dateiinhalt> b)
    {
        b.ToTable("Inhalte");
        b.Property(x => x.Id).ValueGeneratedNever();
    }
}

internal sealed class LesebestaetigungKonfiguration : IEntityTypeConfiguration<Lesebestaetigung>
{
    public void Configure(EntityTypeBuilder<Lesebestaetigung> b)
    {
        b.ToTable("Lesebestaetigungen");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.HasIndex(x => new { x.TenantId, x.DokumentId, x.KontoId }).IsUnique();
        b.HasIndex(x => new { x.TenantId, x.KontoId });
    }
}

internal sealed class MerkeintragKonfiguration : IEntityTypeConfiguration<Merkeintrag>
{
    public void Configure(EntityTypeBuilder<Merkeintrag> b)
    {
        b.ToTable("Merkeintraege");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Art).HasMaxLength(10);
        b.HasIndex(x => new { x.TenantId, x.KontoId, x.Art, x.DokumentId }).IsUnique();
    }
}

internal sealed class VorschlagKonfiguration : IEntityTypeConfiguration<Vorschlag>
{
    public void Configure(EntityTypeBuilder<Vorschlag> b)
    {
        b.ToTable("Vorschlaege");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.HasIndex(x => new { x.TenantId, x.KontoId });
        b.Property(x => x.Art).HasMaxLength(10);
        b.Property(x => x.Stand).HasMaxLength(12);
        b.Property(x => x.Titel).HasMaxLength(Dokument.TitelMax);
        b.Property(x => x.Text).HasMaxLength(Vorschlag.TextMax);
        b.Property(x => x.Antwort).HasMaxLength(Vorschlag.TextMax);
        b.Property(x => x.Dateiname).HasMaxLength(150);
        b.Property(x => x.Inhaltstyp).HasMaxLength(100);
    }
}

internal sealed class ExternfreigabeKonfiguration : IEntityTypeConfiguration<Externfreigabe>
{
    public void Configure(EntityTypeBuilder<Externfreigabe> b)
    {
        b.ToTable("Freigaben");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.TokenHash).HasMaxLength(64);
        b.HasIndex(x => x.TokenHash).IsUnique();
        b.HasIndex(x => new { x.TenantId, x.EinsatzId });
        b.Ignore(x => x.Gueltig);
    }
}

internal sealed class AblageeinstellungenKonfiguration : IEntityTypeConfiguration<Ablageeinstellungen>
{
    public void Configure(EntityTypeBuilder<Ablageeinstellungen> b)
    {
        b.ToTable("Ablageeinstellungen");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.HasIndex(x => x.TenantId).IsUnique();
        JsonSpalte.Wert(b, x => x.Werte);
    }
}

internal sealed class FotoKonfiguration : IEntityTypeConfiguration<Foto>
{
    public void Configure(EntityTypeBuilder<Foto> b)
    {
        b.ToTable("Fotos");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.HasIndex(x => new { x.TenantId, x.EinsatzId });
        b.Property(x => x.Bemerkung).HasMaxLength(Foto.BemerkungMax);
    }
}

internal sealed class FotodatenKonfiguration : IEntityTypeConfiguration<Fotodaten>
{
    public void Configure(EntityTypeBuilder<Fotodaten> b)
    {
        b.ToTable("Fotodaten");
        b.Property(x => x.Id).ValueGeneratedNever();
    }
}

internal sealed class FotoeinstellungenKonfiguration : IEntityTypeConfiguration<Fotoeinstellungen>
{
    public void Configure(EntityTypeBuilder<Fotoeinstellungen> b)
    {
        b.ToTable("Fotoeinstellungen");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.HasIndex(x => x.TenantId).IsUnique();
        JsonSpalte.Wert(b, x => x.Werte);
    }
}
