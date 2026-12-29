using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace BossOfTheDungeons.Persistence;

// Changing the rules, the random sequence or the contract requires a version bump.
internal sealed record Replay(int Version, int Revision, string Name, CharacterClassEnum Class, int Seed,
    RunMode Mode, ChallengeId Challenge, Guid AttemptId, Decision[] Actions)
{
    internal const int CurrentVersion = 14;
    internal const int CurrentRevision = 1;

    private static readonly JsonSerializerOptions Options = new()
    {
        MaxDepth = 8,
        AllowDuplicateProperties = false,
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        Converters = { new JsonStringEnumConverter(allowIntegerValues: false) },
        TypeInfoResolver = new DefaultJsonTypeInfoResolver { Modifiers = { ConfigureDecisions } }
    };

    private static void ConfigureDecisions(JsonTypeInfo contract)
    {
        // Persist only inputs. A missing flag must not silently change a route or an attack.
        if (contract.Type == typeof(Command) || contract.Type == typeof(AtlasRoute) || contract.Type == typeof(Decision.Venture))
        {
            foreach (var property in contract.Properties.ToArray())
                if (property.Set == null) contract.Properties.Remove(property);
                else property.IsRequired = true;
        }
        if (contract.Type != typeof(Decision)) return;
        contract.PolymorphismOptions = new JsonPolymorphismOptions
        {
            TypeDiscriminatorPropertyName = "action",
            DerivedTypes =
            {
                new(typeof(Decision.Enter), "enter"),
                new(typeof(Decision.Act), "act"),
                new(typeof(Decision.EnterEcho), "echo"),
                new(typeof(Decision.OpenAtlas), "atlas"),
                new(typeof(Decision.Venture), "venture"),
                new(typeof(Decision.LearnAtlas), "learnAtlas"),
                new(typeof(Decision.RefundAtlas), "refundAtlas"),
                new(typeof(Decision.Trial), "trial"),
                new(typeof(Decision.Extract), "extract"),
                new(typeof(Decision.Carry), "keepsake"),
                new(typeof(Decision.Sign), "contract"),
                new(typeof(Decision.Rest), "rest"),
                new(typeof(Decision.Infuse), "infuse"),
                new(typeof(Decision.Learn), "learn"),
                new(typeof(Decision.Refund), "refund"),
                new(typeof(Decision.Specialize), "specialize"),
                new(typeof(Decision.Train), "train"),
                new(typeof(Decision.RefundPath), "refundPath"),
                new(typeof(Decision.Inscribe), "inscribe"),
                new(typeof(Decision.SwitchSkills), "switchSkills"),
                new(typeof(Decision.SetSkill), "skill"),
                new(typeof(Decision.Shape), "facet"),
                new(typeof(Decision.Attune), "aura"),
                new(typeof(Decision.Link), "link"),
                new(typeof(Decision.Unlink), "unlink"),
                new(typeof(Decision.Buy), "buy"),
                new(typeof(Decision.BuySkill), "buySkill"),
                new(typeof(Decision.Trade), "trade"),
                new(typeof(Decision.Equip), "equip"),
                new(typeof(Decision.Unequip), "unequip"),
                new(typeof(Decision.Forge), "forge"),
                new(typeof(Decision.Refine), "refine"),
                new(typeof(Decision.Temper), "temper"),
                new(typeof(Decision.Transfer), "transfer")
            }
        };
    }

    public static void Write(Stream output, Campaign run)
    {
        if (!run.Tactical) throw new InvalidDataException("Для этого похода нужен другой формат журнала.");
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

    public static Campaign Read(Stream input)
    {
        Replay? replay;
        try
        {
            // Check the envelope first: old talent names and decisions may no longer exist.
            using var document = JsonDocument.Parse(input, new JsonDocumentOptions
            {
                MaxDepth = Options.MaxDepth,
                AllowDuplicateProperties = false
            });
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty(nameof(Version), out var field) ||
                field.ValueKind != JsonValueKind.Number || !field.TryGetInt32(out int version))
                throw new InvalidDataException("Неверный заголовок журнала.");
            if (version != CurrentVersion)
                throw new InvalidDataException($"Версия журнала {version} несовместима с игрой. Нужна версия {CurrentVersion}.");

            if (!root.TryGetProperty(nameof(Revision), out var edition) ||
                edition.ValueKind != JsonValueKind.Number || !edition.TryGetInt32(out int revision))
                throw new InvalidDataException("Некорректная редакция журнала.");
            if (revision != CurrentRevision)
                throw new InvalidDataException($"Редакция журнала v{version} несовместима с игрой. Нужна редакция {CurrentRevision}.");
            var rules = new RunRules(HeaderEnum<RunMode>(root, nameof(Mode)), HeaderEnum<ChallengeId>(root, nameof(Challenge)));
            if (!rules.Valid) throw new InvalidDataException("Несовместимые режим и испытание.");
            if (!root.TryGetProperty(nameof(AttemptId), out var id) || id.ValueKind != JsonValueKind.String ||
                !id.TryGetGuid(out var attempt) || attempt == Guid.Empty)
                throw new InvalidDataException("Некорректный идентификатор попытки.");
            replay = JsonSerializer.Deserialize<Replay>(root, Options);
        }
        catch (Exception error) when (error is JsonException or NotSupportedException)
        {
            throw new InvalidDataException("Неверный формат журнала.", error);
        }
        if (replay == null) throw new InvalidDataException("Пустой журнал.");
        if (!Character.ValidName(replay.Name) || !Enum.IsDefined(replay.Class) || replay.Actions.Length > Campaign.DecisionLimit)
            throw new InvalidDataException("Некорректные параметры похода.");

        var run = Campaign.Start(replay.Name, replay.Class, replay.Seed,
            new RunRules(replay.Mode, replay.Challenge), replay.AttemptId);
        foreach (var decision in replay.Actions)
            if (decision is null || !run.Play(decision))
                throw new InvalidDataException($"Недопустимое действие №{run.History.Count + 1}.");
        return run;
    }
}
