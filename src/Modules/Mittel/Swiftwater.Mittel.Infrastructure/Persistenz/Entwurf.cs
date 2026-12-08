using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Swiftwater.SharedKernel;

namespace Swiftwater.Mittel.Infrastructure.Persistenz;

/// <summary>Nur für «dotnet ef migrations add»: Die Verbindung wird dabei nicht geöffnet.</summary>
internal sealed class MittelDbContextEntwurf : IDesignTimeDbContextFactory<MittelDbContext>
{
    public MittelDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<MittelDbContext>().UseSqlServer("Server=entwurf").Options, new OhneMandant());

    private sealed class OhneMandant : IMandantKontext
    {
        public bool IstGesetzt => false;

        public MandantId MandantId => throw new InvalidOperationException("Entwurf ohne Mandant.");

        public string Verbindungsname => Verbindungen.System;
    }
}
