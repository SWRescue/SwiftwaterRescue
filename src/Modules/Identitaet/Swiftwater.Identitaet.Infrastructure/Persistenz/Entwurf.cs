using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Swiftwater.Identitaet.Infrastructure.Persistenz.Katalog;
using Swiftwater.Identitaet.Infrastructure.Persistenz.Organisation;
using Swiftwater.SharedKernel;

namespace Swiftwater.Identitaet.Infrastructure.Persistenz;

/// <summary>Nur für «dotnet ef migrations add»: Die Verbindung wird dabei nicht geöffnet.</summary>
internal sealed class IdentitaetDbContextEntwurf : IDesignTimeDbContextFactory<IdentitaetDbContext>
{
    public IdentitaetDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<IdentitaetDbContext>().UseSqlServer("Server=entwurf").Options);
}

internal sealed class RollenDbContextEntwurf : IDesignTimeDbContextFactory<RollenDbContext>
{
    public RollenDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<RollenDbContext>().UseSqlServer("Server=entwurf").Options, new OhneMandant());

    private sealed class OhneMandant : IMandantKontext
    {
        public bool IstGesetzt => false;

        public MandantId MandantId => throw new InvalidOperationException("Entwurf ohne Mandant.");

        public string Verbindungsname => Verbindungen.System;
    }
}
