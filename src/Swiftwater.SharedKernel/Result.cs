using System.Diagnostics.CodeAnalysis;

namespace Swiftwater.SharedKernel;

/// <summary>Ergebnis eines Anwendungsfalls ohne Rückgabewert: Erfolg oder <see cref="Fehler"/>.</summary>
public class Result
{
    protected Result(Fehler? fehler) => Fehler = fehler;

    public Fehler? Fehler { get; }

    [MemberNotNullWhen(false, nameof(Fehler))]
    public bool IstErfolg => Fehler is null;

    public static Result Erfolg() => new(null);

    public static Result Fehlschlag(Fehler fehler)
    {
        ArgumentNullException.ThrowIfNull(fehler);
        return new Result(fehler);
    }

    public static Result<T> Erfolg<T>(T wert) => Result<T>.Erfolg(wert);

    public static implicit operator Result(Fehler fehler) => Fehlschlag(fehler);
}

/// <summary>Ergebnis eines Anwendungsfalls mit Rückgabewert.</summary>
public sealed class Result<T> : Result
{
    private readonly T? _wert;

    private Result(T? wert, Fehler? fehler)
        : base(fehler) => _wert = wert;

    /// <summary>Der Wert; nur bei Erfolg zugänglich.</summary>
    public T Wert => IstErfolg
        ? _wert!
        : throw new InvalidOperationException($"Kein Wert bei Fehler «{Fehler.Code}».");

    public static Result<T> Erfolg(T wert) => new(wert, null);

    public static new Result<T> Fehlschlag(Fehler fehler)
    {
        ArgumentNullException.ThrowIfNull(fehler);
        return new Result<T>(default, fehler);
    }

    public static implicit operator Result<T>(T wert) => Erfolg(wert);

    public static implicit operator Result<T>(Fehler fehler) => Fehlschlag(fehler);
}

/// <summary>Antwort eines Anwendungsfalls ohne Rückgabewert (die API antwortet mit 204).</summary>
public readonly record struct Erledigt
{
    public static Erledigt Wert => default;
}
