using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Swiftwater.SharedKernel;

namespace Swiftwater.Infrastructure.Datenbank;

/// <summary>Speichert <see cref="MandantId"/> als <c>uniqueidentifier</c>.</summary>
public sealed class MandantIdKonverter() : ValueConverter<MandantId, Guid>(id => id.Wert, wert => new MandantId(wert));
