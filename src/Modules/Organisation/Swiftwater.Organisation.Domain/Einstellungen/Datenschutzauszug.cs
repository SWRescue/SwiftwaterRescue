using Swiftwater.SharedKernel;

namespace Swiftwater.Organisation.Domain.Einstellungen;

/// <summary>Eintrag im Verlauf der Datenschutzauszüge und Datenexporte (RC-09); höchstens <see cref="VerlaufMax"/> je Mandant.</summary>
public sealed class Datenschutzauszug : Entity<Guid>, IMandantGebunden
{
    public const int VerlaufMax = 200;
    public const int NameMax = 200;

    /// <summary>Auszug für eine Person (RC-07).</summary>
    public const string ArtPerson = "person";

    /// <summary>Export der ganzen Organisation (RC-08).</summary>
    public const string ArtOrganisation = "organisation";

    public static readonly IReadOnlyList<string> Formate = ["pdf", "zip"];

    private Datenschutzauszug()
        : base(Guid.CreateVersion7())
    {
        Art = ArtPerson;
        Format = "pdf";
    }

    public MandantId TenantId { get; private set; }

    public DateTimeOffset Zeit { get; private set; }

    public string Art { get; private set; }

    public string Format { get; private set; }

    /// <summary>Mit Sprachaufnahmen, Fotos und Dokumenten (nur Export der Organisation).</summary>
    public bool Dateien { get; private set; }

    public Guid ErstelltVon { get; private set; }

    /// <summary>Name zum Zeitpunkt der Erstellung, damit der Verlauf auch nach dem Löschen der Person lesbar bleibt.</summary>
    public string? ErstelltVonName { get; private set; }

    public Guid? Betroffen { get; private set; }

    public string? BetroffenName { get; private set; }

    public static Datenschutzauszug Neu(
        string art, string format, bool dateien, Guid erstelltVon, string? erstelltVonName, Guid? betroffen, string? betroffenName, DateTimeOffset jetzt) =>
        new()
        {
            Zeit = jetzt,
            Art = art,
            Format = format,
            Dateien = dateien,
            ErstelltVon = erstelltVon,
            ErstelltVonName = Kuerzen(erstelltVonName),
            Betroffen = betroffen,
            BetroffenName = Kuerzen(betroffenName),
        };

    private static string? Kuerzen(string? s) => s is null ? null : s.Length <= NameMax ? s : s[..NameMax];
}
