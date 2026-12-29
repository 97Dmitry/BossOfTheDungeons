namespace BossOfTheDungeons.Tests.Simulation;

public sealed class ModeComparisonTests(ITestOutputHelper output)
{
    private const int First = 78000;
    private const int Count = 8;
    private static readonly RunRules NoFlask = new(RunMode.Challenge, ChallengeId.NoFlask);
    private static readonly RunRules SelfReliant = new(RunMode.Challenge, ChallengeId.SelfReliant);
    private static readonly RunRules OneLife = new(RunMode.OneLife);

    private sealed record Result(int Turns, int Ticks, int Gold, int Shards, int Flasks, int Reactions,
        EventKind[] Defeats, EventKind? Cause, int Depth, District? District)
    {
        public bool Won => Cause == null;
        public int Deaths => Defeats.Length;
        public override string ToString() =>
            $"{(Won ? "won" : Cause.ToString())} at {District?.ToString() ?? Depth.ToString()}, " +
            $"{Turns} turns, {Ticks} ticks, {Flasks} drinks, {Reactions} reactions, {Deaths} defeats";
    }

    private sealed record Pair(AtlasSample Sample, Result Normal, Result Restricted);
    private sealed record Comparison(Pair Drink, Pair Reaction, Pair Crown);

    private static Campaign Challenge(AtlasSample sample, RunRules rules)
    {
        var expedition = new Expedition(sample.Kind, sample.Seed, Strategy.Tactical, sample.Tactic.Plan, rules: rules)
        {
            IgnoreUniques = true,
            Forge = new ForgeStrategy()
        };
        var run = expedition.Play(training: Training.Path);
        Assert.Equal(rules, run.Rules);
        Assert.True(run.State is CampaignState.Fallen or CampaignState.Victory);
        return run;
    }

    // Stop at the same goal in each history. In One Life all decisions through the first
    // defeat are legal in exactly the same order as in the ordinary Breach.
    private static Result Measure(Campaign source, RunRules goal, bool oneLife = false)
    {
        var run = oneLife ? Campaign.Start(source.Hero.Name, source.Hero.Class, source.Seed, OneLife) : source.Restart();
        int gold = 0, shards = 0, flasks = 0, reactions = 0, ticks = 0;
        var defeats = new List<EventKind>();
        bool won = false;
        foreach (var decision in source.History)
        {
            int beforeGold = run.Hero.Gold, beforeShards = run.Hero.Shards;
            Assert.True(run.Play(decision));
            gold += Math.Max(0, beforeGold - run.Hero.Gold);
            shards += Math.Max(0, beforeShards - run.Hero.Shards);
            if (decision is Decision.Act action)
            {
                if (action.Command.Kind == ActionKind.Flask) flasks++;
                reactions += run.LastTurn!.Events.Count(e => e.Kind == EventKind.Reaction);
            }
            if (run.Battle != null || decision is not (Decision.Act or Decision.Enter or Decision.Venture)) continue;
            var battle = run.OpeningDefeat ?? run.LastTurn!.Next;
            ticks += battle.Round;
            if (!battle.Won)
            {
                var events = run.OpeningDefeat?.OpeningEvents ?? run.LastTurn!.Events;
                defeats.Add(events.Last(e => e.Kind is EventKind.EnemyStrike or EventKind.WoundDamage or
                    EventKind.Collapse or EventKind.Wave).Kind);
            }
            won = goal.NoFlask ? run.Cleared == Dungeon.CampaignDepth
                : goal.SelfReliant ? run.Cleared == Dungeon.FinalDepth : run.Atlas?.Crowns == 1;
            if (won || run.State == CampaignState.Fallen) break;
        }
        if (run.Rules.HasGoal)
        {
            Assert.Equal(goal, run.Rules);
            Assert.Equal(won ? CampaignState.Victory : CampaignState.Fallen, run.State);
            Assert.Equal(won ? 0 : 1, defeats.Count);
        }
        Assert.Equal(ticks, run.ElapsedTicks);
        if (!won) Assert.NotEmpty(defeats);
        return new(run.Turns, ticks, gold, shards, flasks, reactions, [.. defeats], won ? null : defeats[^1],
            run.DisplayDepth, run.Atlas?.LastReturn?.Visit.District);
    }

    private static Comparison Compare(AtlasSample sample)
    {
        var game = sample.Start();
        var normal = game.Play(training: Training.Path);
        if (normal.State == CampaignState.Completed)
            AtlasComparisonTests.Sail(normal, new(), peril: true, refit: game.Refit, circles: 1);
        Pair ChallengePair(RunRules goal) =>
            new(sample, Measure(normal, goal), Measure(Challenge(sample, goal), goal));
        var crown = new Pair(sample, Measure(normal, OneLife), Measure(normal, OneLife, oneLife: true));
        Assert.Equal(crown.Normal.Deaths == 0, crown.Restricted.Won);
        return new(ChallengePair(NoFlask), ChallengePair(SelfReliant), crown);
    }

    [Fact]
    public void AllClassesCanWinButEachRestrictionChangesSomeOutcomes()
    {
        var samples = AtlasSample.All(First, Count).ToArray();
        var results = new Comparison[samples.Length];
        Parallel.For(0, samples.Length, new ParallelOptions { MaxDegreeOfParallelism = 4 },
            i => results[i] = Compare(samples[i]));
        Assert.Equal(48 * Count, results.Length);
        Report(NoFlask, results.Select(r => r.Drink).ToArray());
        Report(SelfReliant, results.Select(r => r.Reaction).ToArray());
        Report(OneLife, results.Select(r => r.Crown).ToArray());
    }

    private void Report(RunRules rules, Pair[] pairs)
    {
        output.WriteLine($"{rules.Name}, {pairs.Length} starts per arm");
        foreach (var kind in Enum.GetValues<CharacterClassEnum>())
        {
            var group = pairs.Where(p => p.Sample.Kind == kind).ToArray();
            output.WriteLine($"{kind}: {group.Count(p => p.Normal.Won)}/{group.Count(p => p.Restricted.Won)}");
        }
        ReportSide("Normal", pairs.Select(p => p.Normal).ToArray());
        ReportSide("Mode", pairs.Select(p => p.Restricted).ToArray());
        var lost = pairs.Where(p => p.Normal.Won && !p.Restricted.Won).ToArray();
        int gained = pairs.Count(p => !p.Normal.Won && p.Restricted.Won);
        output.WriteLine($"Lost {lost.Length}, gained {gained}, both won {pairs.Count(p => p.Normal.Won && p.Restricted.Won)}");
        foreach (var kind in Enum.GetValues<CharacterClassEnum>())
            Assert.Contains(pairs, p => p.Sample.Kind == kind && p.Restricted.Won);
        Assert.NotEmpty(lost);
        var example = lost.First(p => rules.NoFlask ? p.Normal.Flasks > 0
            : rules.SelfReliant ? p.Normal.Reactions > 0 : p.Normal.Deaths > 0);
        output.WriteLine($"Changed: {example.Sample.Path} {example.Sample.Tactic.Key} {example.Sample.Seed}, " +
            $"{example.Normal} → {example.Restricted}");
        if (rules.NoFlask) Assert.All(pairs, p => Assert.Equal(0, p.Restricted.Flasks));
        if (rules.SelfReliant) Assert.All(pairs, p => Assert.Equal(0, p.Restricted.Reactions));
        if (rules.OneLife) Assert.Equal(0, gained);
    }

    private void ReportSide(string label, Result[] rows)
    {
        var failures = rows.Where(r => !r.Won).ToArray();
        var districts = AtlasSample.Order.Select(d => failures.Count(r => r.District == d));
        output.WriteLine($"{label} wins {rows.Count(r => r.Won)}, turns {rows.Sum(r => r.Turns)}, " +
            $"ticks {rows.Sum(r => r.Ticks)}, flasks {rows.Sum(r => r.Flasks)}, reactions {rows.Sum(r => r.Reactions)}, " +
            $"gold {rows.Sum(r => r.Gold)}, shards {rows.Sum(r => r.Shards)}, defeats {rows.Sum(r => r.Deaths)}");
        static string Causes(EventKind[] causes) =>
            $"strikes {causes.Count(c => c == EventKind.EnemyStrike)}, wounds {causes.Count(c => c == EventKind.WoundDamage)}, " +
            $"collapse {causes.Count(c => c == EventKind.Collapse)}, wave {causes.Count(c => c == EventKind.Wave)}";
        output.WriteLine($"All losses: {Causes(rows.SelectMany(r => r.Defeats).ToArray())}");
        output.WriteLine($"Terminal: {Causes(failures.Select(r => r.Cause!.Value).ToArray())}, " +
            $"campaign {failures.Count(r => r.Depth <= Dungeon.CampaignDepth)}, " +
            $"Echo {failures.Count(r => r.Depth is > Dungeon.CampaignDepth and <= Dungeon.FinalDepth)}, " +
            $"Atlas {string.Join('/', districts)}");
    }

    [Fact]
    public void OnlyTheFlaskSavesTheHeroFromTheSamePosition()
    {
        var plan = BuildPairs.Tactical(CharacterClassEnum.Warrior, Ascendancy.Berserker).B;
        var sample = new AtlasSample(CharacterClassEnum.Warrior, Ascendancy.Berserker, plan, 78000);
        var fallen = Challenge(sample, NoFlask);
        Assert.Equal(CampaignState.Fallen, fallen.State);
        Assert.Equal(Dungeon.CampaignDepth, fallen.Depth);
        var fatal = Assert.IsType<Decision.Act>(fallen.History[^1]);
        var normal = Campaign.Start(fallen.Hero.Name, sample.Kind, sample.Seed);
        var restricted = fallen.Restart();
        foreach (var decision in fallen.History.SkipLast(1))
        {
            Assert.True(normal.Play(decision));
            Assert.True(restricted.Play(decision));
        }

        // Resolve all legal alternatives only after the actual run ended. The bot never sees them.
        var before = normal.Battle!;
        var combat = new Combat(normal.Hero, before, normal.Seed);
        Assert.NotNull(combat.Preview(Command.Flask));
        Assert.Null(new Combat(restricted.Hero, restricted.Battle!, restricted.Seed).Preview(Command.Flask));
        var legal = Commands(normal.Hero, before).Where(c => combat.Blocked(c) == null).ToArray();
        Assert.Contains(Command.Guard, legal);
        Assert.Contains(fatal.Command, legal);
        Assert.All(legal, c => Assert.True(combat.Commit(c)!.Next.Life <= 0));
        Assert.False(restricted.Play(new Decision.Act(Command.Flask)));
        Assert.True(restricted.Play(fatal));
        Assert.Equal(CampaignState.Fallen, restricted.State);

        Assert.True(normal.Play(new Decision.Act(Command.Flask)));
        int healed = normal.Battle!.Life;
        Assert.True(normal.Play(fatal));
        int life = normal.LastTurn!.Next.Life;
        Assert.True(life > 0);
        if (normal.Battle != null) AtlasCheckpoint.Finish(normal);
        Assert.Equal(CampaignState.Crowned, normal.State);
        output.WriteLine($"Rescue {sample.Path} {sample.Tactic.Key} {sample.Seed} floor {before.Room.Depth} " +
            $"round {before.Round} life {before.Life} → {healed} → {life}, command {fatal.Command}, " +
            $"alternatives {string.Join(" / ", legal)}");
    }

    private static IEnumerable<Command> Commands(Character hero, Battle battle)
    {
        yield return Command.Guard;
        foreach (var skill in hero.Skills.Append(SkillId.Basic))
            for (int i = 0; i < battle.Enemies.Count; i++)
            {
                yield return Command.Attack(skill, i);
                yield return Command.Interrupt(skill, i);
                yield return Command.Empower(skill, i);
            }
    }
}
