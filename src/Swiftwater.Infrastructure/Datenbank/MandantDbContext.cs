using System.Linq.Expressions;
using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Swiftwater.SharedKernel;

namespace Swiftwater.Infrastructure.Datenbank;

/// <summary>
/// Basis der DbContexts mit Daten eines Mandanten (ADR 0004):
/// <list type="bullet">
/// <item>jede Abfrage ist global auf den aktuellen Mandanten gefiltert,</item>
/// <item>neue Einträge erhalten den aktuellen Mandanten,</item>
/// <item>Ändern oder Löschen von Einträgen eines anderen Mandanten bricht ab.</item>
/// </list>
/// Ohne gesetzten Mandanten schlägt jede Abfrage fehl, statt alle Daten zu liefern.
/// </summary>
public abstract class MandantDbContext(DbContextOptions options, IMandantKontext mandantKontext)
    : ModulDbContext(options)
{
    public const string MandantSpalte = "TenantId";

    /// <summary>Wird von EF Core je Abfrage als Parameter gelesen (nicht beim Bau des Modells).</summary>
    private MandantId AktuellerMandant => mandantKontext.MandantId;

    private static readonly PropertyInfo AktuellerMandantEigenschaft =
        typeof(MandantDbContext).GetProperty(nameof(AktuellerMandant), BindingFlags.Instance | BindingFlags.NonPublic)!;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        foreach (var entitaet in modelBuilder.Model.GetEntityTypes()
                     .Where(e => typeof(IMandantGebunden).IsAssignableFrom(e.ClrType) && e.BaseType is null))
        {
            entitaet.FindProperty(nameof(IMandantGebunden.TenantId))!.SetColumnName(MandantSpalte);
            entitaet.SetQueryFilter(Filter(entitaet.ClrType));
            modelBuilder.Entity(entitaet.ClrType).HasIndex(nameof(IMandantGebunden.TenantId));
        }
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        MandantSetzenUndPruefen();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        MandantSetzenUndPruefen();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private void MandantSetzenUndPruefen()
    {
        foreach (var eintrag in ChangeTracker.Entries<IMandantGebunden>())
        {
            var mandant = eintrag.Property(e => e.TenantId);
            switch (eintrag.State)
            {
                case EntityState.Added when mandant.CurrentValue == default:
                    mandant.CurrentValue = AktuellerMandant;
                    break;
                case EntityState.Added or EntityState.Modified or EntityState.Deleted:
                    PruefeEigenerMandant(eintrag, mandant);
                    break;
                default:
                    break;
            }
        }
    }

    private void PruefeEigenerMandant(EntityEntry<IMandantGebunden> eintrag, PropertyEntry<IMandantGebunden, MandantId> mandant)
    {
        var original = eintrag.State == EntityState.Added ? mandant.CurrentValue : mandant.OriginalValue;
        if (original != AktuellerMandant || mandant.CurrentValue != AktuellerMandant)
        {
            throw new InvalidOperationException(
                $"{eintrag.Metadata.ClrType.Name}: Daten eines anderen Mandanten dürfen nicht geschrieben werden.");
        }
    }

    // e => e.TenantId == this.AktuellerMandant; der Verweis auf den DbContext macht den Wert zum Parameter.
    private LambdaExpression Filter(Type typ)
    {
        var parameter = Expression.Parameter(typ, "e");
        var mandantDerZeile = Expression.Property(parameter, nameof(IMandantGebunden.TenantId));
        var aktueller = Expression.Property(Expression.Constant(this, typeof(MandantDbContext)), AktuellerMandantEigenschaft);
        return Expression.Lambda(Expression.Equal(mandantDerZeile, aktueller), parameter);
    }
}
