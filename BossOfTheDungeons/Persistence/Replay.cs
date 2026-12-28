using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace BossOfTheDungeons.Persistence;

// Changing the rules, the random sequence or the contract requires a version bump.
internal sealed record Replay(int Version, string Name, CharacterClassEnum Class, int Seed, Decision[] Actions)
{
    internal const int CurrentVersion = 8;
    // A classic hero may learn a v8 talent. Its earlier rooms must still replay unchanged.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public EncounterRules? Encounters { get; init; }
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
        // A missing value-type field must not silently become a valid basic attack.
        if (contract.Type == typeof(Command))
            foreach (var property in contract.Properties) property.IsRequired = true;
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
                new(typeof(Decision.Extract), "extract"),
                new(typeof(Decision.Carry), "keepsake"),
                new(typeof(Decision.Sign), "contract"),
                new(typeof(Decision.Rest), "rest"),
                new(typeof(Decision.Infuse), "infuse"),
                new(typeof(Decision.Learn), "learn"),
                new(typeof(Decision.Refund), "refund"),
                new(typeof(Decision.Specialize), "specialize"),
                new(typeof(Decision.Train), "train"),
                new(typeof(Decision.Inscribe), "inscribe"),
                new(typeof(Decision.SwitchSkills), "switchSkills"),
                new(typeof(Decision.SetSkill), "skill"),
                new(typeof(Decision.Shape), "facet"),
                new(typeof(Decision.Attune), "aura"),
                new(typeof(Decision.Link), "link"),
                new(typeof(Decision.Unlink), "unlink"),
                new(typeof(Decision.Buy), "buy"),
                new(typeof(Decision.Trade), "trade"),
                new(typeof(Decision.Equip), "equip"),
                new(typeof(Decision.Unequip), "unequip"),
                new(typeof(Decision.Forge), "forge"),
                new(typeof(Decision.Transfer), "transfer")
            }
        };
    }

    private static int RequiredVersion(Decision decision) => decision switch
    {
        // Every subsequent use requires one of these choices or a v8 starting class.
        Decision.Learn { Talent: >= Talent.Temper } or Decision.SetSkill { Skill: >= SkillId.Hex } or
            Decision.Link { Support: >= Support.Confluence } => 8,
        Decision.OpenAtlas or Decision.Venture or Decision.Extract or Decision.Carry => 7,
        Decision.Train or Decision.Inscribe => 6,
        Decision.Attune or Decision.Act { Command.Kind: ActionKind.Empower } => 5,
        Decision.Shape or Decision.SetSkill { Index: >= 3 } => 4,
        Decision.SetSkill d when Grimoire.All.Contains(d.Skill) => 4,
        Decision.SwitchSkills or Decision.Act { Command.Kind: ActionKind.Interrupt } => 3,
        Decision.Sign => 2,
        _ => 1
    };

    public static void Write(Stream output, Campaign run)
    {
        // Peeking at a feature never changes the format of an older recording.
        int version = run.Encounters == EncounterRules.Hunts ? 8 : 1;
        foreach (var decision in run.History) version = Math.Max(version, RequiredVersion(decision));
        var replay = new Replay(version, run.Hero.Name, run.Hero.Class, run.Seed, [.. run.History])
        {
            Encounters = version >= 8 ? run.Encounters : null
        };
        JsonSerializer.Serialize(output, replay, Options);
    }

    public static Campaign Read(Stream input)
    {
        Replay? replay;
        try
        {
            replay = JsonSerializer.Deserialize<Replay>(input, Options);
        }
        catch (Exception error) when (error is JsonException or NotSupportedException)
        {
            throw new InvalidDataException("Неверный формат журнала.", error);
        }
        if (replay == null) throw new InvalidDataException("Пустой журнал.");
        if (replay.Version is < 1 or > CurrentVersion || (replay.Version >= 8) != replay.Encounters.HasValue)
            throw new InvalidDataException($"Версия журнала {replay.Version} несовместима с игрой.");
        var encounters = replay.Encounters ?? EncounterRules.Classic;
        if (!Enum.IsDefined(encounters) || encounters == EncounterRules.Classic && replay.Class >= CharacterClassEnum.ShadowMage)
            throw new InvalidDataException("Некорректные правила встреч.");
        if (!Character.ValidName(replay.Name) || !Enum.IsDefined(replay.Class) || replay.Actions.Length > Campaign.DecisionLimit)
            throw new InvalidDataException("Некорректные параметры похода.");

        var run = Campaign.Start(replay.Name, replay.Class, replay.Seed, encounters);
        foreach (var decision in replay.Actions)
            if (decision is null || replay.Version < RequiredVersion(decision) || !run.Play(decision))
                throw new InvalidDataException($"Недопустимое действие №{run.History.Count + 1}.");
        return run;
    }
}
