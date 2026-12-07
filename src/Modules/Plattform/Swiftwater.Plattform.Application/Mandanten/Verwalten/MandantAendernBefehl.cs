namespace Swiftwater.Plattform.Application.Mandanten.Verwalten;

/// <summary>Name und Status eines Mandanten ändern (Plattform-Administration).</summary>
/// <param name="Kennung">Kennung des Mandanten.</param>
/// <param name="Name">Neuer Name.</param>
/// <param name="Aktiv">false = gesperrt: Die Organisation ist für niemanden mehr erreichbar.</param>
public sealed record MandantAendernBefehl(string Kennung, string Name, bool Aktiv);
