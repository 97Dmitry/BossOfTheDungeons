using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using BossOfTheDungeons.Application.Workshop;

namespace BossOfTheDungeons.Infrastructure.Workshop;

public static class ModFile
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        AllowDuplicateProperties = false,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true,
        MaxDepth = 8
    };

    public static HallPack Read(string path)
    {
        var source = Decode<WorkshopSource>(path, WorkshopCatalog.MaxBytes, Options);
        // Hash the typed document so indentation, key order, BOM and CRLF do not
        // change its identity. Array order matters for targets and menu choices.
        var content = JsonSerializer.SerializeToUtf8Bytes(source, Options);
        string digest = Convert.ToHexStringLower(SHA256.HashData(content));
        return WorkshopCompiler.Compile(source, digest);
    }

    public static void CreateExample(string path)
    {
        using var sample = typeof(ModFile).Assembly.GetManifestResourceStream("Workshop.TwoDoors")
            ?? throw new InvalidOperationException("В сборке отсутствует пример мастерской.");
        using var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        sample.CopyTo(file);
    }

    internal static T Decode<T>(string path, int limit, JsonSerializerOptions options) where T : class
    {
        using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        // A length check alone would miss a file growing during the read.
        var bytes = new byte[limit + 1];
        int count = file.ReadAtLeast(bytes, bytes.Length, throwOnEndOfStream: false);
        if (count > limit) throw new InvalidDataException($"Файл превышает предел {limit / 1024} КиБ.");
        ReadOnlySpan<byte> json = bytes.AsSpan(0, count);
        if (json.StartsWith("\uFEFF"u8)) json = json[3..];
        try
        {
            return JsonSerializer.Deserialize<T>(json, options) ?? throw new InvalidDataException("Пустой документ.");
        }
        catch (JsonException error)
        {
            var pathInfo = error.Path is { Length: <= 96 } field &&
                field.All(c => char.IsAsciiLetterOrDigit(c) || "$.[]_-".Contains(c)) ? $" ({field})" : "";
            throw new InvalidDataException($"Ошибка JSON в строке {(error.LineNumber ?? 0) + 1}{pathInfo}. " +
                "Проверьте типы, обязательные поля, повторы и лишние свойства.", error);
        }
    }
}
