using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Swiftwater.Infrastructure.Datenbank;
using Swiftwater.Lage.Domain;
using Swiftwater.SharedKernel;

namespace Swiftwater.Lage.Infrastructure.Persistenz;

/// <summary>Lage der Einsätze, feste Standorte und Einstellungen der Lage; Daten des Mandanten, Schema «lage».</summary>
public sealed class LageDbContext(DbContextOptions<LageDbContext> options, IMandantKontext mandantKontext)
    : MandantDbContext(options, mandantKontext)
{
    public override string Schema => "lage";

    public DbSet<Einsatzlage> Lagen => Set<Einsatzlage>();

    public DbSet<Markierung> Markierungen => Set<Markierung>();

    public DbSet<Absuche> Absuche => Set<Absuche>();

    public DbSet<Standortkategorie> Kategorien => Set<Standortkategorie>();

    public DbSet<Standorteigenschaft> Eigenschaften => Set<Standorteigenschaft>();

    public DbSet<FesterStandort> Standorte => Set<FesterStandort>();

    public DbSet<Lageeinstellungen> Einstellungen => Set<Lageeinstellungen>();
}

/// <summary>Listen und Werte als JSON in einer Spalte; Punkte kompakt als [[Breite, Länge], …].</summary>
internal static class Json
{
    private static readonly JsonSerializerOptions Optionen = new(JsonSerializerDefaults.Web);

    /// <summary>Backing-Feld <paramref name="feld"/> als JSON-Spalte <paramref name="spalte"/>.</summary>
    public static void Liste<TEntitaet, T>(EntityTypeBuilder<TEntitaet> builder, string feld, string spalte, int? maxLaenge = null)
        where TEntitaet : class
    {
        var p = builder.Property<List<T>>(feld)
            .HasColumnName(spalte)
            .HasConversion(
                v => JsonSerializer.Serialize(v, Optionen),
                s => JsonSerializer.Deserialize<List<T>>(s, Optionen) ?? new List<T>(),
                new ValueComparer<List<T>>(
                    (a, b) => JsonSerializer.Serialize(a, Optionen) == JsonSerializer.Serialize(b, Optionen),
                    v => JsonSerializer.Serialize(v, Optionen).GetHashCode(StringComparison.Ordinal),
                    v => JsonSerializer.Deserialize<List<T>>(JsonSerializer.Serialize(v, Optionen), Optionen)!))
            .UsePropertyAccessMode(PropertyAccessMode.Field)
            .IsRequired();
        if (maxLaenge is { } m)
        {
            p.HasMaxLength(m);
        }
    }

    public static void Punkte<TEntitaet>(EntityTypeBuilder<TEntitaet> builder, string feld = "_punkte", string spalte = "Punkte")
        where TEntitaet : class =>
        builder.Property<List<Koordinate>>(feld)
            .HasColumnName(spalte)
            .HasConversion(
                v => JsonSerializer.Serialize(v.Select(k => new[] { k.Breite, k.Laenge }), Optionen),
                s => (JsonSerializer.Deserialize<double[][]>(s, Optionen) ?? Array.Empty<double[]>()).Select(p => new Koordinate(p[0], p[1])).ToList(),
                new ValueComparer<List<Koordinate>>((a, b) => a!.SequenceEqual(b!), v => v.Count, v => v.ToList()))
            .UsePropertyAccessMode(PropertyAccessMode.Field)
            .IsRequired();
}

internal sealed class EinsatzlageKonfiguration : IEntityTypeConfiguration<Einsatzlage>
{
    public void Configure(EntityTypeBuilder<Einsatzlage> b)
    {
        b.ToTable("Lagen");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.FliessQuelle).HasMaxLength(120);
        b.Ignore(x => x.SperrenAus);
        b.Ignore(x => x.Rettlinge);
        Json.Liste<Einsatzlage, Guid>(b, "_sperrenAus", "SperrenAus");
        Json.Liste<Einsatzlage, RettlingPls>(b, "_rettlinge", "Rettlinge");
    }
}

internal sealed class MarkierungKonfiguration : IEntityTypeConfiguration<Markierung>
{
    public void Configure(EntityTypeBuilder<Markierung> b)
    {
        b.ToTable("Markierungen");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Form).HasConversion<string>().HasMaxLength(10);
        b.Property(x => x.Name).HasMaxLength(Markierung.NameMaxLaenge);
        b.Property(x => x.Farbe).HasMaxLength(7);
        b.Property(x => x.Symbol).HasMaxLength(40);
        b.Ignore(x => x.Punkte);
        Json.Punkte(b);
        b.HasIndex(x => x.EinsatzId);
        b.HasIndex(x => x.ErstelltVon);
    }
}

internal sealed class AbsucheKonfiguration : IEntityTypeConfiguration<Absuche>
{
    public void Configure(EntityTypeBuilder<Absuche> b)
    {
        b.ToTable("Absuche");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Art).HasConversion<string>().HasMaxLength(10);
        b.Property(x => x.Schluessel).HasMaxLength(64);
        b.HasIndex(x => new { x.EinsatzId, x.Art, x.Schluessel }).IsUnique();
        b.HasIndex(x => new { x.EinsatzId, x.Zeit });
        b.HasIndex(x => x.KontoId);
    }
}

internal sealed class StandortkategorieKonfiguration : IEntityTypeConfiguration<Standortkategorie>
{
    public void Configure(EntityTypeBuilder<Standortkategorie> b)
    {
        b.ToTable("Kategorien");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Name).HasMaxLength(Standortkategorie.NameMaxLaenge);
    }
}

internal sealed class StandorteigenschaftKonfiguration : IEntityTypeConfiguration<Standorteigenschaft>
{
    public void Configure(EntityTypeBuilder<Standorteigenschaft> b)
    {
        b.ToTable("Eigenschaften");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Name).HasMaxLength(Standorteigenschaft.NameMaxLaenge);
        b.Property(x => x.Symbol).HasMaxLength(8);
        b.Property(x => x.Farbe).HasMaxLength(7);
        b.Property(x => x.Wirkung).HasConversion<string>().HasMaxLength(10);
    }
}

internal sealed class FesterStandortKonfiguration : IEntityTypeConfiguration<FesterStandort>
{
    public void Configure(EntityTypeBuilder<FesterStandort> b)
    {
        b.ToTable("Standorte");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Name).HasMaxLength(FesterStandort.NameMaxLaenge);
        b.Property(x => x.Beschreibung).HasMaxLength(FesterStandort.BeschreibungMaxLaenge);
        b.Property(x => x.Kuerzel).HasMaxLength(FesterStandort.KuerzelMaxLaenge);
        b.Property(x => x.Farbe).HasMaxLength(7);
        b.Property(x => x.Form).HasConversion<string>().HasMaxLength(10);
        b.Property(x => x.QuelleStatus).HasConversion<string>().HasMaxLength(10);
        b.Ignore(x => x.Punkte);
        b.Ignore(x => x.Eigenschaften);
        b.Ignore(x => x.Navigation);
        b.Ignore(x => x.Quelle);
        b.Ignore(x => x.QuelleNeu);
        b.Ignore(x => x.Abweichungen);
        Json.Punkte(b);
        Json.Liste<FesterStandort, Guid>(b, "_eigenschaften", "Eigenschaften");
        Json.Liste<FesterStandort, Navigationspunkt>(b, "_navigation", "Navigation");
        Json.Liste<FesterStandort, Quellstand>(b, "_quelle", "Quelle");
        Json.Liste<FesterStandort, Quellstand>(b, "_quelleNeu", "QuelleNeu");
        Json.Liste<FesterStandort, Abweichung>(b, "_abweichungen", "Abweichungen");
        b.HasIndex(x => new { x.QuelleStatus, x.QuelleGeprueft });
    }
}

internal sealed class LageeinstellungenKonfiguration : IEntityTypeConfiguration<Lageeinstellungen>
{
    public void Configure(EntityTypeBuilder<Lageeinstellungen> b)
    {
        b.ToTable("Einstellungen");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.StandardKarte).HasMaxLength(40);
        b.Property(x => x.Koordinatensystem).HasMaxLength(10);
        b.Property(x => x.NavigationStandard).HasMaxLength(10);
        b.HasIndex(x => x.TenantId).IsUnique();
        b.Ignore(x => x.Karten);
        b.Ignore(x => x.KartenReihenfolge);
        b.Ignore(x => x.KartenJeTyp);
        b.Ignore(x => x.Symbolsaetze);
        b.Ignore(x => x.SymboleAus);
        b.Ignore(x => x.NavigationAus);
        b.Ignore(x => x.Vergleichsgeschwindigkeiten);
        b.Ignore(x => x.Objektarten);
        b.Ignore(x => x.AktiveSymbole);
        b.Ignore(x => x.NavigationsApps);
        Json.Liste<Lageeinstellungen, string>(b, "_karten", "Karten");
        Json.Liste<Lageeinstellungen, string>(b, "_kartenReihenfolge", "KartenReihenfolge");
        Json.Liste<Lageeinstellungen, TypKarten>(b, "_kartenJeTyp", "KartenJeTyp");
        Json.Liste<Lageeinstellungen, string>(b, "_symbolsaetze", "Symbolsaetze");
        Json.Liste<Lageeinstellungen, string>(b, "_symboleAus", "SymboleAus");
        Json.Liste<Lageeinstellungen, string>(b, "_navigationAus", "NavigationAus");
        Json.Liste<Lageeinstellungen, double>(b, "_vergleich", "Vergleichsgeschwindigkeiten");
        Json.Liste<Lageeinstellungen, ObjektartVorgabe>(b, "_objektarten", "Objektarten");
    }
}
