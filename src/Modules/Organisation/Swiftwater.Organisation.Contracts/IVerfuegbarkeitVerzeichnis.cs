namespace Swiftwater.Organisation.Contracts;

/// <summary>Stand der Einsatzfähigkeit für andere Module, z. B. Alarm und Aufgebot (EI-19, EI-21, EI-38).</summary>
public interface IVerfuegbarkeitVerzeichnis
{
    /// <summary>Stand jetzt im laufenden Mandanten, je Konto.</summary>
    Task<IReadOnlyList<EinsatzfaehigkeitDto>> StaendeAsync(IReadOnlyCollection<Guid> konten, CancellationToken ct);
}
