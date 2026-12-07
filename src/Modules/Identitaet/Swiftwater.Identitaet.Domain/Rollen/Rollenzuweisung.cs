using Swiftwater.Identitaet.Domain.Konten;
using Swiftwater.SharedKernel;

namespace Swiftwater.Identitaet.Domain.Rollen;

/// <summary>Benutzerrolle eines Kontos in einer Organisation; eine Person kann mehrere Rollen haben (BE-01).</summary>
public sealed class Rollenzuweisung : Entity<Guid>, IMandantGebunden
{
    public Rollenzuweisung(KontoId kontoId, Guid rolleId)
        : base(Guid.CreateVersion7())
    {
        KontoId = kontoId;
        RolleId = rolleId;
    }

    // Für EF Core
    private Rollenzuweisung()
        : base(Guid.Empty)
    {
    }

    public MandantId TenantId { get; private set; }

    public KontoId KontoId { get; private set; }

    public Guid RolleId { get; private set; }
}
