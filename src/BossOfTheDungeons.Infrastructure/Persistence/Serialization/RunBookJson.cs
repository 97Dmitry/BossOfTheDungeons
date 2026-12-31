using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using BossOfTheDungeons.Application.Chronicle;

namespace BossOfTheDungeons.Infrastructure.Persistence.Serialization;

internal static class RunBookJson
{
    internal static readonly JsonSerializerOptions Options = new()
    {
        MaxDepth = 8,
        AllowDuplicateProperties = false,
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true,
        IgnoreReadOnlyProperties = true,
        // IgnoreReadOnlyProperties does not apply to collections. Rebuild the
        // archive pages from the four answers, never from saved display text.
        TypeInfoResolver = new DefaultJsonTypeInfoResolver { Modifiers = { OmitStoryPages } },
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        Converters = { new JsonStringEnumConverter(allowIntegerValues: false) }
    };

    private static void OmitStoryPages(JsonTypeInfo contract)
    {
        if (contract.Type == typeof(Attempt))
            contract.Properties.Remove(contract.Properties.Single(p => p.Name == nameof(Attempt.Story)));
    }

    public static RunBook Read(Stream input)
    {
        try
        {
            return Validate(JsonSerializer.Deserialize<RunBook>(input, Options));
        }
        catch (Exception error) when (error is JsonException or NotSupportedException)
        {
            throw new InvalidDataException("Ошибка формата хроники.", error);
        }
    }

    internal static RunBook Validate(RunBook? book)
    {
        if (book != null && book.Version == RunBook.Empty.Version && !book.Attempts.IsDefault && !book.Records.IsDefault &&
            book.Attempts.Length <= RunBook.Limit && book.Attempts.All(a => a is { Valid: true }) &&
            book.Attempts.DistinctBy(a => a.Id).Count() == book.Attempts.Length &&
            book.Records.All(r => r is { Valid: true }) &&
            book.Records.DistinctBy(r => r.Group).Count() == book.Records.Length &&
            book.Achievements.All(Enum.IsDefined) && book.Knowledge.Valid) return book;
        throw new InvalidDataException("Повреждённая или несовместимая хроника.");
    }

    public static void Write(this RunBook book, Stream output) => JsonSerializer.Serialize(output, book, Options);
}
