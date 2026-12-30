using System.Text.Json;
using BossOfTheDungeons.Application.Journals;
using BossOfTheDungeons.Application.Ports;
using BossOfTheDungeons.Contracts.Replays;
using BossOfTheDungeons.Domain.Campaigns;
using BossOfTheDungeons.Domain.Heroes;

namespace BossOfTheDungeons.Infrastructure.Persistence.Serialization;

// Changing the rules, the random sequence or the contract requires a version bump.
internal sealed record Replay(int Version, int Revision, string Name, CharacterClassEnum Class, int Seed,
    RunMode Mode, ChallengeId Challenge, Guid AttemptId, Decision[] Actions)
{
    internal const int CurrentVersion = RulesEdition.Version;
    internal const int CurrentRevision = RulesEdition.Solo;

    internal static JsonSerializerOptions Options => DecisionCodec.Options;

    public static void Write(Stream output, Campaign run)
    {
        var replay = new Replay(CurrentVersion, CurrentRevision, run.Hero.Name, run.Hero.Class, run.Seed,
            run.Rules.Mode, run.Rules.Challenge, run.AttemptId, [.. run.History]);
        JsonSerializer.Serialize(output, replay, Options);
    }

    private static T HeaderEnum<T>(JsonElement root, string name) where T : struct, Enum
    {
        if (root.TryGetProperty(name, out var field) && field.ValueKind == JsonValueKind.String &&
            Enum.TryParse<T>(field.GetString(), out var value) && Enum.IsDefined(value) && field.ValueEquals(value.ToString()))
            return value;
        throw new InvalidDataException("Неизвестный режим или испытание.");
    }

    internal static T ReadDocument<T>(Stream input, Func<JsonElement, T> read)
    {
        try
        {
            using var document = JsonDocument.Parse(input, new JsonDocumentOptions
            {
                MaxDepth = Options.MaxDepth,
                AllowDuplicateProperties = false
            });
            return read(document.RootElement);
        }
        catch (Exception error) when (error is JsonException or NotSupportedException)
        {
            throw new InvalidDataException("Неверный формат журнала.", error);
        }
    }

    // Validate the header before decoding polymorphic decisions.
    internal static int ReadVersion(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty(nameof(Version), out var field) ||
            field.ValueKind != JsonValueKind.Number || !field.TryGetInt32(out int version))
            throw new InvalidDataException("Неверный заголовок журнала.");
        return version;
    }

    internal static void CheckHeader(JsonElement root, int expectedVersion, int expectedRevision)
    {
        int version = ReadVersion(root);
        if (version != expectedVersion)
            throw new InvalidDataException($"Версия журнала {version} несовместима с игрой. Нужна версия {expectedVersion}.");
        if (!root.TryGetProperty(nameof(Revision), out var edition) ||
            edition.ValueKind != JsonValueKind.Number || !edition.TryGetInt32(out int revision))
            throw new InvalidDataException("Некорректная редакция журнала.");
        if (revision != expectedRevision)
            throw new InvalidDataException($"Редакция журнала v{version} несовместима с игрой. Нужна редакция {expectedRevision}.");
    }

    internal static void CheckIdentity(JsonElement root)
    {
        if (!root.TryGetProperty(nameof(AttemptId), out var id) || id.ValueKind != JsonValueKind.String ||
            !id.TryGetGuid(out var attempt) || attempt == Guid.Empty)
            throw new InvalidDataException("Некорректный идентификатор попытки.");
    }

    public static Campaign Read(Stream input) => ReadDocument(input, Restore);

    internal static SavedRun ReadForReview(Stream input) => Replay.ReadDocument(input, root =>
    {
        if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("NetworkVersion", out _))
        {
            var journal = NetworkJournalJson.Parse(root);
            return new SavedRun(Party: journal.Restore(), Network: journal);
        }
        return root.ValueKind == JsonValueKind.Object && root.TryGetProperty(nameof(PartyReplay.Roster), out _)
            ? new SavedRun(Party: PartyReplay.Restore(root))
            : new SavedRun(Solo: Replay.Restore(root));
    });

    internal static Campaign Restore(JsonElement root)
    {
        CheckHeader(root, CurrentVersion, CurrentRevision);
        var rules = new RunRules(HeaderEnum<RunMode>(root, nameof(Mode)), HeaderEnum<ChallengeId>(root, nameof(Challenge)));
        if (!rules.Valid) throw new InvalidDataException("Несовместимые режим и испытание.");
        CheckIdentity(root);
        var replay = JsonSerializer.Deserialize<Replay>(root, Options);
        if (replay == null) throw new InvalidDataException("Пустой журнал.");
        return replay.Restore();
    }

    internal Campaign Restore()
    {
        if (!Character.ValidName(Name) || !Enum.IsDefined(Class) || Actions.Length > Campaign.DecisionLimit)
            throw new InvalidDataException("Некорректные параметры похода.");
        var rules = new RunRules(Mode, Challenge);
        if (!rules.Valid) throw new InvalidDataException("Несовместимые режим и испытание.");
        var run = Campaign.Start(Name, Class, Seed, rules, AttemptId);
        foreach (var decision in Actions)
            if (decision is null || !run.Play(decision))
                throw new InvalidDataException($"Недопустимое действие №{run.History.Count + 1}.");
        return run;
    }
}
