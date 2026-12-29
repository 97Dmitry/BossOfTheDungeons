using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace BossOfTheDungeons.Persistence;

internal enum Achievement { NoFlask, SelfReliant, OneLife, Crown, FourRulers }

// A mode and challenge identify a single goal in this edition of the rules.
internal sealed record StartConditions(int Version, int Revision, RunMode Mode, ChallengeId Challenge,
    int Seed, CharacterClassEnum Class, int PartySize = 1)
{
    public RunRules Rules => new(Mode, Challenge);
    public bool Valid => Version == Replay.CurrentVersion && Revision == Replay.CurrentRevision &&
        Enum.IsDefined(Class) && Rules.Valid && PartySize is >= 1 and <= 4 && (PartySize == 1 || !Rules.HasGoal);
}

internal sealed record Attempt(Guid Id, StartConditions Start, string Name, Ascendancy Path, int Decisions,
    int Ticks, int Cleared, int Crowns, int Seals, CampaignState State, int Returns = 0)
{
    public bool Valid => Id != Guid.Empty && Start.Valid && Character.ValidName(Name) && Enum.IsDefined(Path) &&
        Decisions is >= 0 and <= Campaign.DecisionLimit && Returns >= 0 && Returns <= Decisions && Ticks >= 0 && Cleared >= 0 && Crowns >= 0 &&
        Seals is >= 0 and <= 3 && Enum.IsDefined(State) && (State != CampaignState.Victory || Start.Rules.HasGoal);
}

internal sealed record RecordGroup(StartConditions Start, int Rank, Stake Stake, bool Direct, bool Returned = false);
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

    public Discoveries Include(PartyCampaign run) => new(Enemies.Union(run.Encountered), Events.Union(run.Witnessed),
        Skills.Union(run.Heroes.SelectMany(h => h.Trophies)), Items.Union(run.Collected));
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
        var start = new StartConditions(Replay.CurrentVersion, Replay.CurrentRevision, run.Rules.Mode,
            run.Rules.Challenge, run.Seed, run.Hero.Class);
        var attempt = new Attempt(run.AttemptId, start, run.Hero.Name, run.Hero.Path, run.History.Count, run.ElapsedTicks,
            run.Cleared, run.Atlas?.Crowns ?? 0, run.Atlas?.Seals.Count ?? 0, run.State, run.Returns);
        return Record(attempt, run.Atlas, Knowledge.Include(run));
    }

    public RunBook Record(PartyCampaign run)
    {
        var host = run.Heroes[0];
        var start = new StartConditions(PartyReplay.CurrentVersion, PartyReplay.CurrentRevision,
            RunMode.Normal, ChallengeId.None, run.Seed, host.Class, run.Roster.Count);
        var attempt = new Attempt(run.AttemptId, start, host.Name, host.Path, run.History.Count,
            run.ElapsedTicks + (run.Battle?.Round ?? 0), run.Cleared, run.Atlas?.Crowns ?? 0,
            run.Atlas?.Seals.Count ?? 0, run.State, run.Returns);
        return Record(attempt, run.Atlas, Knowledge.Include(run));
    }

    private RunBook Record(Attempt attempt, Atlas? atlas, Discoveries knowledge)
    {
        var start = attempt.Start;
        if (Attempts.Any(a => a.Id == attempt.Id && a.Decisions >= attempt.Decisions)) return this;

        var records = Records.ToDictionary(r => r.Group);
        var marks = Achievements;
        if (atlas is { Crowns: > 0 }) marks = marks.Add(Achievement.Crown);
        if (atlas is { TrialComplete: true }) marks = marks.Add(Achievement.FourRulers);
        if (attempt.State == CampaignState.Victory)
        {
            marks = marks.Add(start.Rules.NoFlask ? Achievement.NoFlask :
                start.Rules.SelfReliant ? Achievement.SelfReliant : Achievement.OneLife);
            Register(attempt.Ticks, attempt.Path, atlas?.Circles.LastOrDefault());
        }
        else if (!start.Rules.HasGoal && atlas != null)
            foreach (var circle in atlas.Circles) Register(circle.Ticks, circle.Path, circle);

        return this with
        {
            Attempts = [attempt, .. Attempts.Where(a => a.Id != attempt.Id).Take(Limit - 1)],
            Records = [.. records.Values],
            Achievements = marks,
            Knowledge = knowledge
        };

        void Register(int ticks, Ascendancy path, CircleResult? circle)
        {
            var map = circle?.Map ?? default;
            var group = new RecordGroup(start, start.Rules.HasGoal ? 0 : circle!.Rank,
                circle?.Stake ?? Stake.Patrol, !start.Rules.HasGoal && map.Direct, circle?.Returned == true);
            if (records.TryGetValue(group, out var previous) && previous.Ticks <= ticks) return;
            records[group] = new(group, attempt.Id, attempt.Name, path, ticks, map, circle?.Talents ?? []);
        }
    }
}
