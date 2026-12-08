using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Swiftwater.Infrastructure.Datenbank;
using Swiftwater.Mittel.Domain;
using Swiftwater.SharedKernel;

namespace Swiftwater.Mittel.Infrastructure.Persistenz;

/// <summary>Einstellungen der Helikopter-Anzeige und Schalter je Einsatz; Daten des Mandanten, Schema «mittel».</summary>
public sealed class MittelDbContext(DbContextOptions<MittelDbContext> options, IMandantKontext mandantKontext)
    : MandantDbContext(options, mandantKontext)
{
    public override string Schema => "mittel";

    public DbSet<Helikoptereinstellungen> Helikoptereinstellungen => Set<Helikoptereinstellungen>();

    public DbSet<EinsatzHelikopter> EinsatzHelikopter => Set<EinsatzHelikopter>();
}

internal sealed class HelikoptereinstellungenKonfiguration : IEntityTypeConfiguration<Helikoptereinstellungen>
{
    private static readonly JsonSerializerOptions Optionen = new(JsonSerializerDefaults.Web);

    public void Configure(EntityTypeBuilder<Helikoptereinstellungen> b)
    {
        b.ToTable("Helikoptereinstellungen");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.HasIndex(x => x.TenantId).IsUnique();
        b.Property(x => x.Filter).HasMaxLength(10);
        b.Property(x => x.Sichtbarkeit).HasMaxLength(15);
        b.Ignore(x => x.Quellen);
        b.Ignore(x => x.Rettungsliste);
        b.Ignore(x => x.EinsatztypenAus);
        Json<string>(b, "_quellen", "Quellen", 200);
        Json<Rettungskennung>(b, "_rettungsliste", "Rettungsliste", null);
        Json<Guid>(b, "_einsatztypenAus", "EinsatztypenAus", null);
    }

    private static void Json<T>(EntityTypeBuilder<Helikoptereinstellungen> b, string feld, string spalte, int? laenge)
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
}

internal sealed class EinsatzHelikopterKonfiguration : IEntityTypeConfiguration<EinsatzHelikopter>
{
    public void Configure(EntityTypeBuilder<EinsatzHelikopter> b)
    {
        b.ToTable("EinsatzHelikopter");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.HasIndex(x => new { x.TenantId, x.EinsatzId }).IsUnique();
    }
}
