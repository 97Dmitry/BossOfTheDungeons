using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using BossOfTheDungeons.Application.Workshop;
using BossOfTheDungeons.Contracts.Replays;
using BossOfTheDungeons.Domain.Abilities;
using BossOfTheDungeons.Domain.Battles;

namespace BossOfTheDungeons.Infrastructure.Workshop;

// This is a portable input log. Never open it with SaveStore or accept it in
// place of the array of official campaign decisions sent to the Watch.
public static class WorkshopRecording
{
    private const int MaxBytes = 512 * 1024;
    private static readonly JsonSerializerOptions Options = Configure();

    public static byte[] Encode(WorkshopJournal journal) =>
        JsonSerializer.SerializeToUtf8Bytes(journal, Options);

    public static void Write(string path, WorkshopJournal journal)
    {
        byte[] bytes = Encode(journal);
        if (bytes.Length > MaxBytes) throw new InvalidDataException("Слишком большой журнал мастерской.");
        using var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        output.Write(bytes);
    }

    public static WorkshopRun Replay(string path, HallPack pack) =>
        ModFile.Decode<WorkshopJournal>(path, MaxBytes, Options).Restore(pack);

    private static JsonSerializerOptions Configure()
    {
        var options = new JsonSerializerOptions(DecisionCodec.Options);
        options.TypeInfoResolver = options.TypeInfoResolver!.WithAddedModifier(info =>
        {
            if (info.Type == typeof(WorkshopStep))
                foreach (var property in info.Properties) property.IsRequired = true;
        });
        options.Converters.Insert(0, new ExactName<ActionKind>());
        options.Converters.Insert(0, new ExactName<SkillId>());
        options.MakeReadOnly();
        return options;
    }

    // JsonStringEnumConverter also accepts comma-separated flags on non-flag enums.
    private sealed class ExactName<T> : JsonConverter<T> where T : struct, Enum
    {
        public override T Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            if (reader.TokenType == JsonTokenType.String && reader.GetString() is { } name &&
                Enum.IsDefined(typeof(T), name)) return Enum.Parse<T>(name);
            throw new JsonException();
        }

        public override void Write(Utf8JsonWriter writer, T value, JsonSerializerOptions options) =>
            writer.WriteStringValue(Enum.GetName(value) ?? throw new JsonException());
    }
}
