using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Swiftwater.Organisation.Infrastructure.Persistenz.Applog;
using Swiftwater.Organisation.Infrastructure.Persistenz.Organisation;
using Swiftwater.Organisation.Infrastructure.Persistenz.Verfuegbarkeit;
using Swiftwater.SharedKernel;

namespace Swiftwater.Organisation.Infrastructure.Persistenz;

/// <summary>Nur für «dotnet ef migrations add»: Die Verbindung wird dabei nicht geöffnet.</summary>
internal sealed class OrganisationDbContextEntwurf : IDesignTimeDbContextFactory<OrganisationDbContext>
{
    public OrganisationDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<OrganisationDbContext>().UseSqlServer("Server=entwurf").Options, new OhneMandant());
}

internal sealed class ApplogDbContextEntwurf : IDesignTimeDbContextFactory<ApplogDbContext>
{
    public ApplogDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<ApplogDbContext>().UseSqlServer("Server=entwurf").Options, new OhneMandant());
}

internal sealed class VerfuegbarkeitDbContextEntwurf : IDesignTimeDbContextFactory<VerfuegbarkeitDbContext>
{
    public VerfuegbarkeitDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<VerfuegbarkeitDbContext>().UseSqlServer("Server=entwurf").Options);
}

internal sealed class OhneMandant : IMandantKontext
{
    public bool IstGesetzt => false;

    public MandantId MandantId => throw new InvalidOperationException("Entwurf ohne Mandant.");

    public string Verbindungsname => Verbindungen.System;
}
