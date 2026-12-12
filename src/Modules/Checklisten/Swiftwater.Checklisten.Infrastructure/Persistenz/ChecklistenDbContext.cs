using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Swiftwater.Checklisten.Domain;
using Swiftwater.Infrastructure.Datenbank;
using Swiftwater.SharedKernel;

namespace Swiftwater.Checklisten.Infrastructure.Persistenz;

/// <summary>Checklisten und Mängel; Daten des Mandanten, Schema «checklisten».</summary>
public sealed class ChecklistenDbContext(DbContextOptions<ChecklistenDbContext> options, IMandantKontext mandantKontext)
    : MandantDbContext(options, mandantKontext)
{
    public override string Schema => "checklisten";

    public DbSet<Checkliste> Checklisten => Set<Checkliste>();

    public DbSet<Checklistenlauf> Laeufe => Set<Checklistenlauf>();

    public DbSet<Mangel> Maengel => Set<Mangel>();
}

/// <summary>Listen als JSON-Spalte.</summary>
internal static class JsonListe
{
    private static readonly JsonSerializerOptions Optionen = new(JsonSerializerDefaults.Web);

    public static void Spalte<TEntitaet, T>(EntityTypeBuilder<TEntitaet> b, string feld, string spalte)
        where TEntitaet : class =>
        b.Property<List<T>>(feld)
            .HasColumnName(spalte)
            .HasConversion(
                v => JsonSerializer.Serialize(v, Optionen),
                s => JsonSerializer.Deserialize<List<T>>(s, Optionen) ?? new List<T>(),
                new ValueComparer<List<T>>((a, c) => a!.SequenceEqual(c!), v => v.Count, v => v.ToList()))
            .UsePropertyAccessMode(PropertyAccessMode.Field)
            .IsRequired();
}

internal sealed class ChecklisteKonfiguration : IEntityTypeConfiguration<Checkliste>
{
    public void Configure(EntityTypeBuilder<Checkliste> b)
    {
        b.ToTable("Checklisten");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Name).HasMaxLength(Checkliste.NameMax);
        b.Property(x => x.Beschreibung).HasMaxLength(Checkliste.BeschreibungMax);
        b.Property(x => x.Ziel).HasMaxLength(16);
        b.Property(x => x.Zeitpunkt).HasMaxLength(16);
        b.Ignore(x => x.Punkte);
        b.Ignore(x => x.Einsatztypen);
        b.Ignore(x => x.Rollen);
        b.Ignore(x => x.Fahrzeugarten);
        b.Ignore(x => x.Gruppen);
        JsonListe.Spalte<Checkliste, Punkt>(b, "_punkte", "Punkte");
        JsonListe.Spalte<Checkliste, Guid>(b, "_fahrzeugarten", "Fahrzeugarten");
        JsonListe.Spalte<Checkliste, Guid>(b, "_gruppen", "Gruppen");
        JsonListe.Spalte<Checkliste, Guid>(b, "_einsatztypen", "Einsatztypen");
        JsonListe.Spalte<Checkliste, Guid>(b, "_rollen", "Rollen");
    }
}

internal sealed class ChecklistenlaufKonfiguration : IEntityTypeConfiguration<Checklistenlauf>
{
    public void Configure(EntityTypeBuilder<Checklistenlauf> b)
    {
        b.ToTable("Laeufe");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Name).HasMaxLength(Checkliste.NameMax);
        b.Property(x => x.Zeitpunkt).HasMaxLength(16);
        // Eine Liste je Person bzw. Fahrzeug und Einsatz; periodische Kontrollen (ohne Einsatz) wiederholen sich.
        b.HasIndex(x => new { x.TenantId, x.EinsatzId, x.KontoId, x.ChecklisteId, x.FahrzeugId })
            .IsUnique()
            .HasFilter("[EinsatzId] <> '00000000-0000-0000-0000-000000000000'");
        b.HasIndex(x => new { x.TenantId, x.FahrzeugId });
        b.HasIndex(x => new { x.TenantId, x.ChecklisteId });
        b.Ignore(x => x.Punkte);
        b.Ignore(x => x.Werte);
        JsonListe.Spalte<Checklistenlauf, Punkt>(b, "_punkte", "Punkte");
        JsonListe.Spalte<Checklistenlauf, Punktwert>(b, "_werte", "Werte");
    }
}

internal sealed class MangelKonfiguration : IEntityTypeConfiguration<Mangel>
{
    public void Configure(EntityTypeBuilder<Mangel> b)
    {
        b.ToTable("Maengel");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.PunktId).HasMaxLength(12);
        b.Property(x => x.Liste).HasMaxLength(Checkliste.NameMax);
        b.Property(x => x.Punkt).HasMaxLength(Checkliste.PunktMax);
        b.Property(x => x.Bemerkung).HasMaxLength(Mangel.BemerkungMax);
        b.HasIndex(x => new { x.TenantId, x.LaufId });
        b.HasIndex(x => new { x.TenantId, x.EinsatzId });
    }
}
