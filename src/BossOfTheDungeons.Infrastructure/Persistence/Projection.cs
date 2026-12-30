using System.Text;
using System.Text.Json;

namespace BossOfTheDungeons.Infrastructure.Persistence;

// JSON is the transient codec between typed SQL rows and the replay validators.
// PostgreSQL inserts spaces in aggregates. Enforce the limit on the compact
// representation, so a checkpoint accepted at the limit can still be read.
internal static class Projection
{
    internal const int MaxBytes = 4 * 1024 * 1024;

    internal static MemoryStream Input(string document)
    {
        if (Encoding.UTF8.GetByteCount(document) <= MaxBytes)
            return new MemoryStream(Encoding.UTF8.GetBytes(document), writable: false);
        if (document.Length <= 2 * MaxBytes)
        {
            try
            {
                using var parsed = JsonDocument.Parse(document);
                byte[] compact = JsonSerializer.SerializeToUtf8Bytes(parsed.RootElement);
                if (compact.Length <= MaxBytes) return new MemoryStream(compact, writable: false);
            }
            catch (JsonException error)
            {
                throw new InvalidDataException("Неверный формат журнала.", error);
            }
        }
        throw new InvalidDataException("Журнал слишком велик.");
    }

    internal static string Encode(Action<Stream> write)
    {
        using var buffer = new MemoryStream();
        write(buffer);
        if (buffer.Length > MaxBytes) throw new InvalidDataException("Журнал слишком велик.");
        return Encoding.UTF8.GetString(buffer.GetBuffer(), 0, (int)buffer.Length);
    }
}
