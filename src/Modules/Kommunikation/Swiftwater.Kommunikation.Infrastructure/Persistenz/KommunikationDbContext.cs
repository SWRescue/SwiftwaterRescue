using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Swiftwater.Infrastructure.Datenbank;
using Swiftwater.Kommunikation.Domain;
using Swiftwater.SharedKernel;

namespace Swiftwater.Kommunikation.Infrastructure.Persistenz;

/// <summary>Funk, E-Mail-Alarm und Erreichbarkeit; Daten des Mandanten, Schema «kommunikation».</summary>
public sealed class KommunikationDbContext(DbContextOptions<KommunikationDbContext> options, IMandantKontext mandantKontext)
    : MandantDbContext(options, mandantKontext)
{
    public override string Schema => "kommunikation";

    public DbSet<Funkeinstellungen> Funkeinstellungen => Set<Funkeinstellungen>();

    public DbSet<Kanal> Kanaele => Set<Kanal>();

    public DbSet<FunkTyp> FunkTypen => Set<FunkTyp>();

    public DbSet<EinsatzFunk> EinsatzFunk => Set<EinsatzFunk>();

    public DbSet<Durchsage> Durchsagen => Set<Durchsage>();

    public DbSet<Durchsageaufnahme> Aufnahmen => Set<Durchsageaufnahme>();

    public DbSet<Stummschaltung> Stummschaltungen => Set<Stummschaltung>();

    public DbSet<Gastlink> Gastlinks => Set<Gastlink>();

    public DbSet<Mailpostfach> Postfaecher => Set<Mailpostfach>();

    public DbSet<Mailregel> Mailregeln => Set<Mailregel>();

    public DbSet<Maileingang> Maileingaenge => Set<Maileingang>();

    public DbSet<Geraetezustand> Geraete => Set<Geraetezustand>();

    public DbSet<Erreichbarkeitseinstellungen> Erreichbarkeit => Set<Erreichbarkeitseinstellungen>();
}

/// <summary>Listen als JSON-Spalte über ein privates Feld.</summary>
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

internal sealed class FunkeinstellungenKonfiguration : IEntityTypeConfiguration<Funkeinstellungen>
{
    public void Configure(EntityTypeBuilder<Funkeinstellungen> b)
    {
        b.ToTable("Funkeinstellungen");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.HasIndex(x => x.TenantId).IsUnique();
        b.Property(x => x.MedienUrl).HasMaxLength(300);
        b.Property(x => x.MedienSchluessel).HasMaxLength(200);
        b.Property(x => x.MedienGeheimnis).HasMaxLength(2000);
        b.Property(x => x.TranskriptionUrl).HasMaxLength(300);
        b.Property(x => x.TranskriptionModell).HasMaxLength(100);
        b.Property(x => x.TranskriptionSchluessel).HasMaxLength(2000);
    }
}

internal sealed class KanalKonfiguration : IEntityTypeConfiguration<Kanal>
{
    public void Configure(EntityTypeBuilder<Kanal> b)
    {
        b.ToTable("Kanaele");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Name).HasMaxLength(Kanal.NameMax);
        JsonSpalte.Wert(b, x => x.Hoeren);
        JsonSpalte.Wert(b, x => x.Sprechen);
    }
}

internal sealed class FunkTypKonfiguration : IEntityTypeConfiguration<FunkTyp>
{
    public void Configure(EntityTypeBuilder<FunkTyp> b)
    {
        b.ToTable("FunkTypen");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.HasIndex(x => new { x.TenantId, x.EinsatztypId }).IsUnique();
        b.Property(x => x.Aufbewahrung).HasMaxLength(15);
        b.Property(x => x.Stufe).HasMaxLength(15);
        b.Ignore(x => x.Kanaele);
        JsonSpalte.Liste<FunkTyp, Guid>(b, "_kanaele", "Kanaele", null);
    }
}

internal sealed class EinsatzFunkKonfiguration : IEntityTypeConfiguration<EinsatzFunk>
{
    public void Configure(EntityTypeBuilder<EinsatzFunk> b)
    {
        b.ToTable("EinsatzFunk");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.HasIndex(x => new { x.TenantId, x.EinsatzId }).IsUnique();
        b.Ignore(x => x.Kanaele);
        JsonSpalte.Liste<EinsatzFunk, Guid>(b, "_kanaele", "Kanaele", null);
    }
}

internal sealed class DurchsageKonfiguration : IEntityTypeConfiguration<Durchsage>
{
    public void Configure(EntityTypeBuilder<Durchsage> b)
    {
        b.ToTable("Durchsagen");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.HasIndex(x => new { x.TenantId, x.EinsatzId });
        b.Property(x => x.Name).HasMaxLength(80);
        b.Property(x => x.Format).HasMaxLength(20);
        b.Property(x => x.TranskriptStand).HasMaxLength(10);
    }
}

internal sealed class DurchsageaufnahmeKonfiguration : IEntityTypeConfiguration<Durchsageaufnahme>
{
    public void Configure(EntityTypeBuilder<Durchsageaufnahme> b)
    {
        b.ToTable("Aufnahmen");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Daten).HasMaxLength(Durchsage.MaxBytes);
    }
}

internal sealed class StummschaltungKonfiguration : IEntityTypeConfiguration<Stummschaltung>
{
    public void Configure(EntityTypeBuilder<Stummschaltung> b)
    {
        b.ToTable("Stummschaltungen");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Identitaet).HasMaxLength(40);
        b.HasIndex(x => new { x.TenantId, x.EinsatzId, x.KanalId, x.Identitaet }).IsUnique();
    }
}

internal sealed class GastlinkKonfiguration : IEntityTypeConfiguration<Gastlink>
{
    public void Configure(EntityTypeBuilder<Gastlink> b)
    {
        b.ToTable("Gastlinks");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Name).HasMaxLength(Gastlink.NameMax);
        b.Property(x => x.TokenHash).HasMaxLength(64);
        b.HasIndex(x => x.TokenHash).IsUnique();
        b.HasIndex(x => new { x.TenantId, x.EinsatzId });
    }
}

internal sealed class MailpostfachKonfiguration : IEntityTypeConfiguration<Mailpostfach>
{
    public void Configure(EntityTypeBuilder<Mailpostfach> b)
    {
        b.ToTable("Postfaecher");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.HasIndex(x => x.TenantId).IsUnique();
        b.Property(x => x.Host).HasMaxLength(200);
        b.Property(x => x.Sicherheit).HasMaxLength(10);
        b.Property(x => x.Benutzer).HasMaxLength(200);
        b.Property(x => x.Passwort).HasMaxLength(2000);
        b.Property(x => x.Ordner).HasMaxLength(100);
        b.Property(x => x.SchluesselHash).HasMaxLength(64);
        b.Property(x => x.LetzterFehler).HasMaxLength(60);
    }
}

internal sealed class MailregelKonfiguration : IEntityTypeConfiguration<Mailregel>
{
    public void Configure(EntityTypeBuilder<Mailregel> b)
    {
        b.ToTable("Mailregeln");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.HasIndex(x => new { x.TenantId, x.EinsatztypId }).IsUnique();
        b.Ignore(x => x.Schluesselwoerter);
        b.Ignore(x => x.Absender);
        b.Ignore(x => x.Gruppen);
        JsonSpalte.Liste<Mailregel, string>(b, "_schluesselwoerter", "Schluesselwoerter", null);
        JsonSpalte.Liste<Mailregel, string>(b, "_absender", "Absender", null);
        JsonSpalte.Liste<Mailregel, Guid>(b, "_gruppen", "Gruppen", null);
    }
}

internal sealed class MaileingangKonfiguration : IEntityTypeConfiguration<Maileingang>
{
    public void Configure(EntityTypeBuilder<Maileingang> b)
    {
        b.ToTable("Maileingaenge");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Kennung).HasMaxLength(80);
        b.HasIndex(x => new { x.TenantId, x.Kennung }).IsUnique();
        b.HasIndex(x => new { x.TenantId, x.Zeit });
        b.Property(x => x.Absender).HasMaxLength(200);
        b.Property(x => x.Betreff).HasMaxLength(200);
        b.Property(x => x.Ergebnis).HasMaxLength(20);
        b.Property(x => x.Weg).HasMaxLength(10);
    }
}

internal sealed class GeraetezustandKonfiguration : IEntityTypeConfiguration<Geraetezustand>
{
    public void Configure(EntityTypeBuilder<Geraetezustand> b)
    {
        b.ToTable("Geraete");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Geraet).HasMaxLength(Geraetezustand.GeraetMax);
        b.HasIndex(x => new { x.TenantId, x.KontoId, x.Geraet }).IsUnique();
        b.Property(x => x.Plattform).HasMaxLength(10);
        b.Property(x => x.Modell).HasMaxLength(60);
        b.Property(x => x.Version).HasMaxLength(30);
        b.Property(x => x.Standort).HasMaxLength(10);
    }
}

internal sealed class ErreichbarkeitKonfiguration : IEntityTypeConfiguration<Erreichbarkeitseinstellungen>
{
    public void Configure(EntityTypeBuilder<Erreichbarkeitseinstellungen> b)
    {
        b.ToTable("Erreichbarkeit");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.HasIndex(x => x.TenantId).IsUnique();
        b.Property(x => x.Mindestversion).HasMaxLength(20);
        b.Property(x => x.Rhythmus).HasMaxLength(15);
        b.Property(x => x.Stufe).HasMaxLength(15);
        b.Ignore(x => x.Gruppen);
        JsonSpalte.Liste<Erreichbarkeitseinstellungen, Guid>(b, "_gruppen", "Gruppen", null);
    }
}
