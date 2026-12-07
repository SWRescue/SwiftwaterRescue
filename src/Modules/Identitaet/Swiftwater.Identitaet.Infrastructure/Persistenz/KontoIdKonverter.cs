using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Swiftwater.Identitaet.Domain.Konten;

namespace Swiftwater.Identitaet.Infrastructure.Persistenz;

/// <summary>Speichert <see cref="KontoId"/> als <c>uniqueidentifier</c>.</summary>
public sealed class KontoIdKonverter() : ValueConverter<KontoId, Guid>(id => id.Wert, wert => new KontoId(wert));
