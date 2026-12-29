using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace BossOfTheDungeons.Persistence;

internal enum Achievement { NoFlask, SelfReliant, OneLife, Crown, FourRulers }

// A mode and challenge identify a single goal in this edition of the rules.
internal sealed record StartConditions(int Version, int Revision, RunMode Mode, ChallengeId Challenge,
    int Seed, CharacterClassEnum Class)
{
    public RunRules Rules => new(Mode, Challenge);
    public bool Valid => Version == Replay.CurrentVersion && Revision == Replay.CurrentRevision &&
        Enum.IsDefined(Class) && Rules.Valid;
}

internal sealed record Attempt(Guid Id, StartConditions Start, string Name, Ascendancy Path, int Decisions,
    int Ticks, int Cleared, int Crowns, int Seals, CampaignState State)
{
    public bool Valid => Id != Guid.Empty && Start.Valid && Character.ValidName(Name) && Enum.IsDefined(Path) &&
        Decisions is >= 0 and <= Campaign.DecisionLimit && Ticks >= 0 && Cleared >= 0 && Crowns >= 0 &&
        Seals is >= 0 and <= 3 && Enum.IsDefined(State) && (State != CampaignState.Victory || Start.Rules.HasGoal);
}

internal sealed record RecordGroup(StartConditions Start, int Rank, Stake Stake, bool Direct);
internal sealed record BestTime(RecordGroup Group, Guid Id, string Name, Ascendancy Path, int Ticks,
    AtlasRoute Map, ImmutableArray<AtlasTalent> Talents)
{
    public bool Valid => Group.Start.Valid && Id != Guid.Empty && Character.ValidName(Name) &&
        Ticks > 0 && Enum.IsDefined(Path) && Enum.IsDefined(Group.Stake) && !Talents.IsDefault &&
        Talents.All(Enum.IsDefined) && Talents.Distinct().Count() == Talents.Length &&
        (Group.Start.Rules.HasGoal ? Group.Rank == 0 && !Group.Direct :
            Group.Rank is >= 1 and <= Atlas.LastRank && Group.Direct == Map.Direct);
}

internal sealed record Discoveries(ImmutableHashSet<EnemyKind> Enemies, ImmutableHashSet<EventKind> Events,
    ImmutableHashSet<SkillId> Skills, ImmutableHashSet<UniqueId> Items)
{
    public static Discoveries Empty { get; } = new([], [], [], []);

    public bool Valid => Enemies.All(Enum.IsDefined) && Events.All(Enum.IsDefined) &&
        Skills.All(Grimoire.All.Contains) && Items.All(i => i != UniqueId.None && Enum.IsDefined(i));

    public Discoveries Include(Campaign run) => new(Enemies.Union(run.Encountered), Events.Union(run.Witnessed),
        Skills.Union(run.Hero.Trophies), Items.Union(run.Collected));
}

internal sealed record RunBook(int Version, ImmutableArray<Attempt> Attempts, ImmutableArray<BestTime> Records,
    ImmutableHashSet<Achievement> Achievements, Discoveries Knowledge)
{
    public const int Limit = 50;
    public static RunBook Empty { get; } = new(1, [], [], [], Discoveries.Empty);

    private static readonly JsonSerializerOptions Options = new()
    {
        MaxDepth = 8,
        AllowDuplicateProperties = false,
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true,
        IgnoreReadOnlyProperties = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        Converters = { new JsonStringEnumConverter(allowIntegerValues: false) }
    };

    public static RunBook Read(Stream input)
    {
        try
        {
            var book = JsonSerializer.Deserialize<RunBook>(input, Options);
            if (book != null && book.Version == Empty.Version && !book.Attempts.IsDefault && !book.Records.IsDefault &&
                book.Attempts.Length <= Limit && book.Attempts.All(a => a is { Valid: true }) &&
                book.Attempts.DistinctBy(a => a.Id).Count() == book.Attempts.Length &&
                book.Records.All(r => r is { Valid: true }) &&
                book.Records.DistinctBy(r => r.Group).Count() == book.Records.Length &&
                book.Achievements.All(Enum.IsDefined) && book.Knowledge.Valid) return book;
        }
        catch (Exception error) when (error is JsonException or NotSupportedException)
        {
            throw new InvalidDataException("Ошибка формата хроники.", error);
        }
        throw new InvalidDataException("Повреждённая или несовместимая хроника.");
    }

    public void Write(Stream output) => JsonSerializer.Serialize(output, this, Options);

    public RunBook Record(Campaign run)
    {
        var hero = run.Hero;
        var start = new StartConditions(Replay.CurrentVersion, Replay.CurrentRevision, run.Rules.Mode,
            run.Rules.Challenge, run.Seed, hero.Class);
        var attempt = new Attempt(run.AttemptId, start, hero.Name, hero.Path, run.History.Count, run.ElapsedTicks,
            run.Cleared, run.Atlas?.Crowns ?? 0, run.Atlas?.Seals.Count ?? 0, run.State);
        if (Attempts.Any(a => a.Id == attempt.Id && a.Decisions >= attempt.Decisions)) return this;

        var records = Records.ToDictionary(r => r.Group);
        var marks = Achievements;
        if (run.Atlas is { Crowns: > 0 }) marks = marks.Add(Achievement.Crown);
        if (run.Atlas is { TrialComplete: true }) marks = marks.Add(Achievement.FourRulers);
        if (run.State == CampaignState.Victory)
        {
            marks = marks.Add(run.Rules.NoFlask ? Achievement.NoFlask :
                run.Rules.SelfReliant ? Achievement.SelfReliant : Achievement.OneLife);
            Register(run.ElapsedTicks, hero.Path, run.Atlas?.Circles.LastOrDefault());
        }
        else if (!run.Rules.HasGoal && run.Atlas != null)
            foreach (var circle in run.Atlas.Circles) Register(circle.Ticks, circle.Path, circle);

        return this with
        {
            Attempts = [attempt, .. Attempts.Where(a => a.Id != attempt.Id).Take(Limit - 1)],
            Records = [.. records.Values],
            Achievements = marks,
            Knowledge = Knowledge.Include(run)
        };

        void Register(int ticks, Ascendancy path, CircleResult? circle)
        {
            var map = circle?.Map ?? default;
            var group = new RecordGroup(start, run.Rules.HasGoal ? 0 : circle!.Rank,
                circle?.Stake ?? Stake.Patrol, !run.Rules.HasGoal && map.Direct);
            if (records.TryGetValue(group, out var previous) && previous.Ticks <= ticks) return;
            records[group] = new(group, run.AttemptId, hero.Name, path, ticks, map, circle?.Talents ?? []);
        }
    }
}
