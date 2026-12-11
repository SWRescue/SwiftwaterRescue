using Swiftwater.Plattform.Domain.Mandanten;
using Swiftwater.SharedKernel;

namespace Swiftwater.Plattform.Application.Abstraktionen;

/// <summary>Speicher des Mandanten-Katalogs; umgesetzt mit EF Core in Infrastructure.</summary>
public interface IMandantenSpeicher
{
    Task<Mandant?> NachKennungAsync(MandantKennung kennung, CancellationToken ct);

    Task<Mandant?> NachIdAsync(MandantId id, CancellationToken ct);

    Task<IReadOnlyList<Mandant>> AlleAsync(CancellationToken ct);

    Task<bool> KennungVergebenAsync(MandantKennung kennung, CancellationToken ct);

    void Hinzufuegen(Mandant mandant);

    Task SpeichernAsync(CancellationToken ct);
}
