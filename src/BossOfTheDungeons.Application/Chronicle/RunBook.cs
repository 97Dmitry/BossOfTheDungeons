using System.Collections.Immutable;
using BossOfTheDungeons.Domain.Abilities;
using BossOfTheDungeons.Domain.Battles;
using BossOfTheDungeons.Domain.Enemies;
using BossOfTheDungeons.Domain.Equipment;
using BossOfTheDungeons.Domain.Expeditions;

namespace BossOfTheDungeons.Application.Chronicle;

public enum Achievement { NoFlask, SelfReliant, OneLife, Crown, FourRulers }

// A mode and challenge identify a single goal in this edition of the rules.
public sealed record StartConditions(int Version, int Revision, RunMode Mode, ChallengeId Challenge,
    int Seed, CharacterClassEnum Class, int PartySize = 1)
{
    public RunRules Rules => new(Mode, Challenge);
    public bool Valid => Version == RulesEdition.Version &&
        (PartySize == 1 ? Revision == RulesEdition.Solo : Revision == RulesEdition.Party) &&
        Enum.IsDefined(Class) && Rules.Valid && PartySize is >= 1 and <= 4 && (PartySize == 1 || !Rules.HasGoal);
}

public sealed record Attempt(Guid Id, StartConditions Start, string Name, Ascendancy Path, int Decisions,
    int Ticks, int Cleared, int Crowns, int Seals, CampaignState State, GateNames? Names, int Returns = 0,
    int HostGeneration = 0, bool Transferred = false)
{
    // Archive pages are read-only even for a run left at a question.
    public StoryPage[] Story => Names is { } names
        ? [.. names.Read(Cleared, State).Select(page => page with { Options = [] })] : [];

    public bool Valid => Id != Guid.Empty && Start.Valid && Character.ValidName(Name) && Enum.IsDefined(Path) &&
        (Names?.Valid(Cleared, State) ?? (Start.PartySize == 1 && Start.Rules == default && Cleared <= Dungeon.BossInterval)) &&
        HostGeneration >= 0 && (HostGeneration == 0 ? !Transferred : Start.PartySize > 1) &&
        Decisions is >= 0 and <= Campaign.DecisionLimit && Returns >= 0 && Returns <= Decisions && Ticks >= 0 && Cleared >= 0 && Crowns >= 0 &&
        Seals is >= 0 and <= 3 && Enum.IsDefined(State) && (State != CampaignState.Victory || Start.Rules.HasGoal);
}

public sealed record RecordGroup(StartConditions Start, int Rank, Stake Stake, bool Direct, bool Returned = false);
public sealed record BestTime(RecordGroup Group, Guid Id, string Name, Ascendancy Path, int Ticks,
    AtlasRoute Map, ImmutableArray<AtlasTalent> Talents)
{
    public bool Valid => Group.Start.Valid && Id != Guid.Empty && Character.ValidName(Name) &&
        Ticks > 0 && Enum.IsDefined(Path) && Enum.IsDefined(Group.Stake) && !Talents.IsDefault &&
        Talents.All(Enum.IsDefined) && Talents.Distinct().Count() == Talents.Length &&
        (Group.Start.Rules.HasGoal ? Group.Rank == 0 && !Group.Direct :
            Group.Rank is >= 1 and <= Atlas.LastRank && Group.Direct == Map.Direct);
}

public sealed record Discoveries(ImmutableHashSet<EnemyKind> Enemies, ImmutableHashSet<EventKind> Events,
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

public sealed record RunBook(int Version, ImmutableArray<Attempt> Attempts, ImmutableArray<BestTime> Records,
    ImmutableHashSet<Achievement> Achievements, Discoveries Knowledge)
{
    public const int Limit = 50;
    public static RunBook Empty { get; } = new(2, [], [], [], Discoveries.Empty);

    public RunBook Record(Campaign run)
    {
        var start = new StartConditions(RulesEdition.Version, RulesEdition.Solo, run.Rules.Mode,
            run.Rules.Challenge, run.Seed, run.Hero.Class);
        var attempt = new Attempt(run.AttemptId, start, run.Hero.Name, run.Hero.Path, run.History.Count, run.ElapsedTicks,
            run.Cleared, run.Atlas?.Crowns ?? 0, run.Atlas?.Seals.Count ?? 0, run.State,
            run.OnWatch ? null : run.Names, run.Returns);
        return Record(attempt, run.Atlas, Knowledge.Include(run), seat: 0);
    }

    public RunBook Record(PartyCampaign run, NetworkJournal? journal = null)
    {
        if (journal != null && (journal.AttemptId != run.AttemptId || journal.Status == HostStatus.Waiting))
            throw new InvalidDataException("Для хроники нужен подтверждённый журнал этого отряда.");
        int seat = journal?.HostSeat ?? 0;
        var host = run.Heroes[seat];
        var start = new StartConditions(RulesEdition.Version, RulesEdition.Party,
            RunMode.Normal, ChallengeId.None, run.Seed, host.Class, run.Roster.Count);
        var attempt = new Attempt(run.AttemptId, start, host.Name, host.Path, run.History.Count,
            run.ElapsedTicks + (run.Battle?.Round ?? 0), run.Cleared, run.Atlas?.Crowns ?? 0,
            run.Atlas?.Seals.Count ?? 0, run.State, run.Names, run.Returns, journal?.Generation ?? 0, journal?.Status == HostStatus.Transferred);
        return Record(attempt, run.Atlas, Knowledge.Include(run), seat);
    }

    private RunBook Record(Attempt attempt, Atlas? atlas, Discoveries knowledge, int seat)
    {
        var start = attempt.Start;
        var previous = Attempts.FirstOrDefault(a => a.Id == attempt.Id);
        if (previous != null)
        {
            if (previous.Decisions > attempt.Decisions || previous.HostGeneration > attempt.HostGeneration) return this;
            if (previous.Decisions == attempt.Decisions)
            {
                // Relinquishing and acquiring ownership do not advance gameplay.
                // Keep the row in place and never let a stale retry undo a release.
                if (previous.HostGeneration == attempt.HostGeneration && (previous.Transferred || !attempt.Transferred))
                    return this;
                return this with { Attempts = Attempts.Replace(previous, attempt) };
            }
        }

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
            foreach (var circle in atlas.Circles) Register(circle.Ticks, circle.PathsBySeat[seat], circle);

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
