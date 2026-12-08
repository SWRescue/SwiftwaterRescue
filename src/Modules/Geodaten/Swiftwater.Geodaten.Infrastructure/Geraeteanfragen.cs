using System.Collections.Concurrent;
using Swiftwater.Geodaten.Application;

namespace Swiftwater.Geodaten.Infrastructure;

/// <summary>Offene Abfragen im Speicher (eine Instanz; nach einem Neustart fragt das Gerät einfach nochmals).</summary>
internal sealed class Geraeteanfragen(TimeProvider zeit) : IGeraeteanfragen
{
    public static readonly TimeSpan Gueltig = TimeSpan.FromMinutes(10);

    private readonly ConcurrentDictionary<(Guid, string), DateTimeOffset> _offen = new();

    public void Merken(Guid kontoId, string schluessel)
    {
        var jetzt = zeit.GetUtcNow();
        if (_offen.Count > 10_000)
        {
            foreach (var alt in _offen.Where(x => jetzt - x.Value > Gueltig).Select(x => x.Key).ToList())
            {
                _offen.TryRemove(alt, out _);
            }
        }

        _offen[(kontoId, schluessel)] = jetzt;
    }

    public bool Einloesen(Guid kontoId, string schluessel) =>
        _offen.TryRemove((kontoId, schluessel), out var seit) && zeit.GetUtcNow() - seit <= Gueltig;
}
