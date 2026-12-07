using Swiftwater.SharedKernel;

namespace Swiftwater.Organisation.Domain.Applog;

/// <summary>Eintrag im technischen Applikationslog einer Organisation (VW-06); ohne Passwörter, Schlüssel, Standorte oder Einsatzinhalte.</summary>
public sealed class Logeintrag : Entity<long>, IMandantGebunden
{
    public const int BereichMaxLaenge = 40;
    public const int TextMaxLaenge = 1000;

    public Logeintrag(DateTimeOffset zeit, Logstufe stufe, string bereich, string text, Guid? kontoId)
        : base(0)
    {
        Zeit = zeit;
        Stufe = stufe;
        Bereich = bereich.Length > BereichMaxLaenge ? bereich[..BereichMaxLaenge] : bereich;
        Text = text.Length > TextMaxLaenge ? text[..TextMaxLaenge] : text;
        KontoId = kontoId;
    }

    // Für EF Core
    private Logeintrag()
        : base(0)
    {
        Bereich = null!;
        Text = null!;
    }

    public MandantId TenantId { get; private set; }

    public DateTimeOffset Zeit { get; private set; }

    public Logstufe Stufe { get; private set; }

    public string Bereich { get; private set; }

    public string Text { get; private set; }

    /// <summary>Auslösendes Konto, sofern bekannt.</summary>
    public Guid? KontoId { get; private set; }
}
