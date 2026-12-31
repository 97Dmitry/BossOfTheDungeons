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

    public static WorkshopSession Open(string path, int seed, TimeProvider? clock = null) =>
        new(new WorkshopFile(Path.GetFullPath(path)), seed, clock);

    public static WorkshopSession Edit(string path, int seed)
    {
        if (!Path.Exists(path) && path.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
            CreateExample(path);
        return Open(path, seed);
    }

    public static HallPack Read(string path) => new WorkshopFile(path).Read().Pack;

    internal static WorkshopDocument Parse(ReadOnlySpan<byte> bytes, string version)
    {
        var source = Deserialize<WorkshopSource>(bytes, Options);
        return new(source, Compile(source), version);
    }

    internal static HallPack Compile(WorkshopSource source)
    {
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

    internal static T Decode<T>(string path, int limit, JsonSerializerOptions options) where T : class =>
        Deserialize<T>(Bytes(path, limit), options);

    internal static ReadOnlySpan<byte> Bytes(string path, int limit)
    {
        using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
        // A length check alone would miss a file growing during the read.
        var bytes = new byte[(int)Math.Min(file.Length, limit) + 1];
        int count = file.ReadAtLeast(bytes, bytes.Length, throwOnEndOfStream: false);
        if (count > limit) throw new InvalidDataException($"Файл превышает предел {limit / 1024} КиБ.");
        if (count == bytes.Length || count != file.Length) throw new IOException("Файл изменился во время чтения.");
        return bytes.AsSpan(0, count);
    }

    private static T Deserialize<T>(ReadOnlySpan<byte> json, JsonSerializerOptions options) where T : class
    {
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
