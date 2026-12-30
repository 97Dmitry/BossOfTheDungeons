using System.Text;
using System.Text.Json;
using BossOfTheDungeons.Infrastructure.Persistence.Serialization;

namespace BossOfTheDungeons.Infrastructure.Persistence;

internal static class Projection
{
    internal const int MaxBytes = 4 * 1024 * 1024;

    internal static T? SingleHeader<T>(IQueryable<T> rows, string section) where T : class =>
        rows.Take(2).ToArray() switch
        {
            [] => null,
            [var header] => header,
            _ => throw new InvalidDataException($"Обнаружено несколько заголовков {section}.")
        };

    internal static int CheckSize(long length) => length is >= 0 and <= MaxBytes
        ? (int)length : throw new InvalidDataException("Журнал слишком велик.");

    internal static MemoryStream Input(string document)
    {
        CheckSize(Encoding.UTF8.GetByteCount(document));
        return new MemoryStream(Encoding.UTF8.GetBytes(document), writable: false);
    }

    internal static string Encode(Action<Stream> write)
    {
        using var buffer = new MemoryStream();
        write(buffer);
        return Encoding.UTF8.GetString(buffer.GetBuffer(), 0, CheckSize(buffer.Length));
    }

    internal static T Parse<T>(string text) where T : struct, Enum =>
        Enum.TryParse<T>(text, out var value) && Enum.IsDefined(value) && text == value.ToString()
            ? value : throw new InvalidDataException("Неизвестное значение в сохранении.");

    internal static T Decode<T>(string json, JsonSerializerOptions? options = null)
    {
        try
        {
            return JsonSerializer.Deserialize<T>(json, options ?? Replay.Options)
                ?? throw new InvalidDataException("Пустая запись в сохранении.");
        }
        catch (Exception error) when (error is JsonException or NotSupportedException)
        {
            throw new InvalidDataException("Неверный формат записи в сохранении.", error);
        }
    }
}
