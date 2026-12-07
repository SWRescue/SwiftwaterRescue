using Microsoft.EntityFrameworkCore;
using Swiftwater.Identitaet.Domain.Einmaltokens;
using Swiftwater.Identitaet.Domain.Konten;
using Swiftwater.Identitaet.Domain.Mitgliedschaften;
using Swiftwater.Identitaet.Domain.Richtlinien;
using Swiftwater.Identitaet.Domain.Sitzungen;
using Swiftwater.Infrastructure.Datenbank;

namespace Swiftwater.Identitaet.Infrastructure.Persistenz.Katalog;

/// <summary>Konten, Sitzungen, Mitgliedschaften und Richtlinien; immer in der gemeinsamen Datenbank, Schema «identitaet».</summary>
public sealed class IdentitaetDbContext(DbContextOptions<IdentitaetDbContext> options) : ModulDbContext(options)
{
    public override string Schema => "identitaet";

    public DbSet<Konto> Konten => Set<Konto>();

    public DbSet<Sitzung> Sitzungen => Set<Sitzung>();

    public DbSet<Mitgliedschaft> Mitgliedschaften => Set<Mitgliedschaft>();

    public DbSet<MandantRichtlinie> Richtlinien => Set<MandantRichtlinie>();

    public DbSet<Einmaltoken> Einmaltokens => Set<Einmaltoken>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        base.ConfigureConventions(configurationBuilder);
        configurationBuilder.Properties<KontoId>().HaveConversion<KontoIdKonverter>();
    }
}
