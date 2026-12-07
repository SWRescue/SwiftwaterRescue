using Swiftwater.SharedKernel;

namespace Swiftwater.Infrastructure.Mandanten;

/// <summary>Mandant der laufenden Anfrage; je Anfrage (Scope) einmal gesetzt.</summary>
internal sealed class MandantKontext : IMandantKontext, IMandantKontextSetzen
{
    private MandantId? _mandantId;
    private string? _verbindungsname;

    public bool IstGesetzt => _mandantId is not null;

    public MandantId MandantId => _mandantId
        ?? throw new InvalidOperationException("Kein Mandant gesetzt. Endpunkte mit Mandantendaten gehören unter /api/t/{mandant}.");

    public string Verbindungsname => _verbindungsname
        ?? throw new InvalidOperationException("Kein Mandant gesetzt.");

    public void Setzen(MandantId mandantId, string verbindungsname)
    {
        // Ein zweites Setzen mit anderem Mandanten wäre ein Fehler in der Auflösung und könnte Daten mischen.
        if (_mandantId is not null && _mandantId != mandantId)
        {
            throw new InvalidOperationException("Der Mandant einer Anfrage darf nicht wechseln.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(verbindungsname);
        _mandantId = mandantId;
        _verbindungsname = verbindungsname;
    }
}
