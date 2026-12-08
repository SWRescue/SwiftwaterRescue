using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Swiftwater.SharedKernel;

namespace Swiftwater.Infrastructure.Datenbank;

/// <summary>
/// Bausteine für <see cref="IEinsatzAnonymisierung"/> in den Modulen (LO-07): Spalten mit Konto-Kennungen auf Pseudonyme
/// umschreiben und Texte ersetzen, direkt in der Datenbank und ohne Domänenregeln (der Einsatz ist beendet).
/// </summary>
public static class Anonymisierungshilfe
{
    /// <summary>Stufen, in denen Verweise auf Konten durch Pseudonyme ersetzt werden.</summary>
    public static bool KontenErsetzen(string stufe) => stufe is Anonymisierungsstufen.Protokoll or Anonymisierungsstufen.Teilnahmen;

    /// <summary>Ersetzt jede Konto-Kennung der Spalte durch ihr Pseudonym.</summary>
    public static async Task KontenAsync<T>(IQueryable<T> menge, Expression<Func<T, Guid>> spalte, Func<Guid, Guid> pseudonym, CancellationToken ct)
        where T : class
    {
        foreach (var wert in await menge.Select(spalte).Distinct().ToListAsync(ct))
        {
            var neu = pseudonym(wert);
            if (neu != wert)
            {
                await menge.Where(Gleich(spalte, wert)).ExecuteUpdateAsync(u => u.SetProperty(spalte, neu), ct);
            }
        }
    }

    /// <summary>Ersetzt jede gesetzte Konto-Kennung der Spalte durch ihr Pseudonym.</summary>
    public static async Task KontenAsync<T>(IQueryable<T> menge, Expression<Func<T, Guid?>> spalte, Func<Guid, Guid> pseudonym, CancellationToken ct)
        where T : class
    {
        foreach (var wert in await menge.Select(spalte).Distinct().ToListAsync(ct))
        {
            if (wert is not { } w || pseudonym(w) is var neu && neu == w)
            {
                continue;
            }

            await menge.Where(Gleich(spalte, wert)).ExecuteUpdateAsync(u => u.SetProperty(spalte, (Guid?)neu), ct);
        }
    }

    /// <summary>Ersetzt den Text jeder Zeile, die sich ändert; <c>null</c> bleibt.</summary>
    public static async Task TexteAsync<T>(
        IQueryable<T> menge,
        Expression<Func<T, Guid>> schluessel,
        Expression<Func<T, string?>> spalte,
        Func<string, string> ersatz,
        CancellationToken ct)
        where T : class
    {
        var zeilen = await menge.Select(Paar(schluessel, spalte)).ToListAsync(ct);
        foreach (var (id, text) in zeilen)
        {
            if (text is null || ersatz(text) is var neu && neu == text)
            {
                continue;
            }

            await menge.Where(Gleich(schluessel, id)).ExecuteUpdateAsync(u => u.SetProperty(spalte, neu), ct);
        }
    }

    private static Expression<Func<T, bool>> Gleich<T, TWert>(Expression<Func<T, TWert>> spalte, TWert wert) =>
        Expression.Lambda<Func<T, bool>>(Expression.Equal(spalte.Body, Expression.Constant(wert, typeof(TWert))), spalte.Parameters);

    private static Expression<Func<T, KeyValuePair<Guid, string?>>> Paar<T>(Expression<Func<T, Guid>> schluessel, Expression<Func<T, string?>> spalte)
    {
        var p = schluessel.Parameters[0];
        var text = new Parameterersatz(spalte.Parameters[0], p).Visit(spalte.Body);
        var neu = Expression.New(
            typeof(KeyValuePair<Guid, string?>).GetConstructor([typeof(Guid), typeof(string)])!,
            schluessel.Body,
            text);
        return Expression.Lambda<Func<T, KeyValuePair<Guid, string?>>>(neu, p);
    }

    private sealed class Parameterersatz(ParameterExpression alt, ParameterExpression neu) : ExpressionVisitor
    {
        protected override Expression VisitParameter(ParameterExpression node) => node == alt ? neu : base.VisitParameter(node);
    }
}
