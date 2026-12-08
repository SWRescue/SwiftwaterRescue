using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Swiftwater.Infrastructure.Datenbank;
using Swiftwater.Konzepte.Domain;
using Swiftwater.SharedKernel;

namespace Swiftwater.Konzepte.Infrastructure.Persistenz;

/// <summary>Einsatzkonzepte, Ladungen je Einsatz und Verhalten je Einsatztyp; Daten des Mandanten, Schema «konzepte».</summary>
public sealed class KonzepteDbContext(DbContextOptions<KonzepteDbContext> options, IMandantKontext mandantKontext)
    : MandantDbContext(options, mandantKontext)
{
    public override string Schema => "konzepte";

    public DbSet<Konzept> Konzepte => Set<Konzept>();

    public DbSet<Konzeptladung> Ladungen => Set<Konzeptladung>();

    public DbSet<Typverhalten> Typverhalten => Set<Typverhalten>();
}

/// <summary>Listen und Punkte als JSON-Spalte über ein privates Feld.</summary>
internal static class JsonSpalte
{
    private static readonly JsonSerializerOptions Optionen = new(JsonSerializerDefaults.Web);

    public static void Liste<TEntitaet, T>(EntityTypeBuilder<TEntitaet> b, string feld, string spalte)
        where TEntitaet : class =>
        b.Property<List<T>>(feld)
            .HasColumnName(spalte)
            .HasConversion(
                v => JsonSerializer.Serialize(v, Optionen),
                s => JsonSerializer.Deserialize<List<T>>(s, Optionen) ?? new List<T>(),
                new ValueComparer<List<T>>((a, c) => a!.SequenceEqual(c!), v => v.Count, v => v.ToList()))
            .UsePropertyAccessMode(PropertyAccessMode.Field)
            .IsRequired();

    public static void Punkt<TEntitaet>(EntityTypeBuilder<TEntitaet> b, System.Linq.Expressions.Expression<Func<TEntitaet, double[]?>> eigenschaft)
        where TEntitaet : class =>
        b.Property(eigenschaft)
            .HasConversion(
                v => v == null ? null : JsonSerializer.Serialize(v, Optionen),
                s => s == null ? null : JsonSerializer.Deserialize<double[]>(s, Optionen),
                new ValueComparer<double[]?>((a, c) => a == null ? c == null : c != null && a.SequenceEqual(c), v => v == null ? 0 : v.Length, v => v == null ? null : v.ToArray()))
            .HasMaxLength(60);
}

internal sealed class KonzeptKonfiguration : IEntityTypeConfiguration<Konzept>
{
    public void Configure(EntityTypeBuilder<Konzept> b)
    {
        b.ToTable("Konzepte");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Name).HasMaxLength(Konzept.NameMax);
        b.Property(x => x.Beschreibung).HasMaxLength(Konzept.BeschreibungMax);
        b.Property(x => x.Geltung).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.Verhalten).HasConversion<string>().HasMaxLength(20);
        b.Ignore(x => x.Bereich);
        b.Ignore(x => x.Linien);
        b.Ignore(x => x.Einsatztypen);
        b.Ignore(x => x.Elemente);
        JsonSpalte.Liste<Konzept, double[]>(b, "_bereich", "Bereich");
        JsonSpalte.Liste<Konzept, IReadOnlyList<double[]>>(b, "_linien", "Linien");
        JsonSpalte.Liste<Konzept, Guid>(b, "_einsatztypen", "Einsatztypen");
        JsonSpalte.Liste<Konzept, Konzeptelement>(b, "_elemente", "Elemente");
        JsonSpalte.Punkt(b, x => x.A);
        JsonSpalte.Punkt(b, x => x.B);
    }
}

internal sealed class KonzeptladungKonfiguration : IEntityTypeConfiguration<Konzeptladung>
{
    public void Configure(EntityTypeBuilder<Konzeptladung> b)
    {
        b.ToTable("Ladungen");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Name).HasMaxLength(Konzept.NameMax);
        b.Property(x => x.Zustand).HasConversion<string>().HasMaxLength(20);
        b.Ignore(x => x.IstGeladen);
        b.Ignore(x => x.Objekte);
        b.Ignore(x => x.Offen);
        b.Ignore(x => x.Gesendet);
        JsonSpalte.Liste<Konzeptladung, Ladeobjekt>(b, "_objekte", "Objekte");
        JsonSpalte.Liste<Konzeptladung, Guid>(b, "_offen", "Offen");
        JsonSpalte.Liste<Konzeptladung, Zuteilung>(b, "_gesendet", "Gesendet");

        // Gleichzeitige Abfragen aller offenen Karten: nur eine darf vorschlagen, laden oder senden.
        b.Property(x => x.Version).IsConcurrencyToken();
        b.HasIndex(x => new { x.TenantId, x.EinsatzId, x.KonzeptId }).IsUnique();
        b.HasIndex(x => new { x.TenantId, x.KonzeptId });
    }
}

internal sealed class TypverhaltenKonfiguration : IEntityTypeConfiguration<Typverhalten>
{
    public void Configure(EntityTypeBuilder<Typverhalten> b)
    {
        b.ToTable("Typverhalten");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Verhalten).HasConversion<string>().HasMaxLength(20);
        b.HasIndex(x => new { x.TenantId, x.EinsatztypId }).IsUnique();
    }
}
