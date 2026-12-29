using static BossOfTheDungeons.Tests.Simulation.AtlasVoyages;

namespace BossOfTheDungeons.Tests.Simulation;

public sealed class BuildDiversityTests
{
    [Fact]
    public void BothPlansCanSpendAllTwentyPointsInOrder()
    {
        foreach (var kind in Enum.GetValues<CharacterClassEnum>())
            foreach (var path in Talents.Paths(kind))
            {
                var (a, b) = BuildPairs.For(kind, path);
                foreach (var tactic in new[] { a, b })
                {
                    var learned = new HashSet<Talent>();
                    foreach (var talent in tactic.Plan.Priorities)
                    {
                        Assert.True(Talents.CanReach(talent, learned), $"{path} {tactic.Key} → {talent}");
                        learned.Add(talent);
                    }
                    Assert.Equal(Character.LevelCap, learned.Count);
                    Assert.Equal(PathTalents.PointLimit, tactic.Plan.PathOrder!.Length);
                }
            }
    }
}

public sealed class TacticalReleaseTests(ITestOutputHelper output)
{
    [Fact]
    public void EveryPlanCanFinishWithoutTheForge() =>
        new BuildSeries(output).Compare(74000, forge: false);
}

public sealed class TacticalForgeReleaseTests(ITestOutputHelper output)
{
    [Fact]
    public void EveryPlanCanFinishWithTheForgeAndPreparationStillMatters() =>
        new BuildSeries(output).Compare(74000, forge: true);
}

internal sealed class BuildSeries(ITestOutputHelper output)
{
    private const int Count = 32;

    private sealed record Result(Ascendancy Path, Discipline Key, int Echo, int Basic, int Alternating, int Safe,
        int Risk, int OldGear, int OldCrowns, int Random, int RandomCrowns, int FrozenThird, int RefitFirst, int RefitThird, int ActiveRuns);

    internal void Compare(int start, bool forge)
    {
        var results = new List<Result>();
        foreach (var kind in Enum.GetValues<CharacterClassEnum>())
            foreach (var path in Talents.Paths(kind))
            {
                var (a, b) = BuildPairs.For(kind, path);
                var first = Measure(kind, a, start, forge);
                var second = Measure(kind, b, start, forge);
                results.Add(first);
                results.Add(second);
                if (Math.Max(first.RefitThird, second.RefitThird) == Count &&
                    Math.Min(first.RefitThird, second.RefitThird) < Count / 2)
                    foreach (var tactic in new[] { a, b })
                        CompareRefunds(kind, tactic.Plan, ClassBuilds.Shared(kind),
                            start, Count, $"{path} {tactic.Key}", forge);
            }

        int starts = Count * results.Count;
        int echo = results.Sum(r => r.Echo), risk = results.Sum(r => r.Risk);
        int firstUpgraded = results.Sum(r => r.RefitFirst), thirdUpgraded = results.Sum(r => r.RefitThird);
        output.WriteLine($"Seeds {start}–{start + Count - 1}: {starts} starts, {echo} Echo, {risk} first Breach, " +
            $"refitted {thirdUpgraded}/{firstUpgraded} III/I, forge {forge}");
        Assert.Equal(48, results.Count);
        Assert.All(results, r => Assert.True(r.ActiveRuns > 0, $"{r.Path}: no effect of {r.Key} in the Echo"));
        Assert.All(results, r => Assert.True(r.RefitThird >= 4, $"{r.Path}/{r.Key}: {r.RefitThird}/{Count}"));
        Assert.True(echo >= 2 * results.Sum(r => r.OldGear));
        Assert.True(100 * (echo - results.Sum(r => r.Random)) >= 15 * starts);
        Assert.True(2 * results.Sum(r => r.Basic) < echo);
        Assert.True(2 * results.Sum(r => r.Alternating) < echo);
        Assert.True(risk < results.Sum(r => r.Safe));
        Assert.True(5 * risk < 4 * echo);
        int weak = Math.Max(results.Sum(r => r.OldCrowns), results.Sum(r => r.RandomCrowns));
        Assert.True(100 * (risk - weak) >= 15 * starts);
        Assert.True(thirdUpgraded > results.Sum(r => r.FrozenThird));
        Assert.True(5 * thirdUpgraded < 4 * firstUpgraded);
    }

    private static Talent[] RandomGroups(int seed)
    {
        var dice = new Dice((ulong)seed);
        var groups = Talents.Branches.ToArray();
        dice.Shuffle(groups);
        return groups.Take(5).SelectMany(g => new[]
        {
            g.Root, g.Junction, g.Nodes[2 + dice.Next(2)], g.Nodes[4 + dice.Next(2)]
        }).ToArray();
    }

    // Same health, flasks, reactions and opponents as in the real run.
    private static bool BasicWins(BattleReview fight, bool alternate)
    {
        var battle = fight.Opening;
        while (!battle.Over)
        {
            var move = alternate && !battle.Guarded ? Command.Guard
                : Expedition.Move(fight.Hero, battle, fight.Seed, alternate ? Strategy.Basic : Strategy.Equipped);
            battle = new Combat(fight.Hero, battle, fight.Seed).Commit(move)!.Next;
        }
        return battle.Won;
    }

    private void CompareRefunds(CharacterClassEnum kind, Build plan,
        Talent[] general, int first, int count, string label, bool forge)
    {
        var focused = new Voyage();
        var shared = new Voyage();
        int entrants = 0, gained = 0, lost = 0;
        foreach (int seed in Enumerable.Range(first, count))
        {
            Expedition Start() => new(kind, seed, Strategy.Tactical, plan)
            {
                IgnoreUniques = true,
                Forge = forge ? new ForgeStrategy() : null
            };
            var original = Start().Play(training: Training.Path);
            if (original.State != CampaignState.Completed) continue;
            entrants++;

            bool Finish(Talent[] priorities, Voyage totals)
            {
                var game = Start();
                var copy = game.Replay(original.History);
                Sail(copy, totals, peril: true, refit: game.Refit, retrain: run =>
                {
                    Assert.True(run.Play(new Decision.Refund()));
                    foreach (var id in priorities) Assert.True(run.Play(new Decision.Learn(id)));
                    Assert.Equal(0, run.Hero.Points);
                });
                return copy.Atlas!.Complete;
            }

            bool before = Finish(plan.Priorities, focused), after = Finish(general, shared);
            if (!before && after) gained++;
            if (before && !after) lost++;
        }
        output.WriteLine($"{label} refund: {entrants}/{count} entered, third crowns " +
            $"{focused.Finished[^1]} → {shared.Finished[^1]} (+{gained} -{lost})");
        Assert.True(entrants > 0);
        Assert.Equal(focused.Finished[^1] + gained - lost, shared.Finished[^1]);
    }

    private Result Measure(CharacterClassEnum kind, Tactic tactic, int first, bool forge)
    {
        var plan = tactic.Plan;
        Assert.Contains(tactic.Key, plan.PathOrder!);
        int campaign = 0, echo = 0, last = 0, basic = 0, alternating = 0, unbeaten = 0;
        int oldGear = 0, random = 0, oldCrowns = 0, randomCrowns = 0, safe = 0, risk = 0;
        int smiths = 0, refines = 0, exceptional = 0, intact = 0, weakened = 0;
        var uses = new EffectCount(tactic.Key);
        var patrol = new Voyage();
        var breach = new Voyage();
        var refit = new Voyage();
        foreach (int seed in Enumerable.Range(first, Count))
        {
            void Control(Build build, int gearFloor, ref int cleared, ref int crowns)
            {
                var control = new Expedition(kind, seed, Strategy.Tactical, build)
                {
                    IgnoreUniques = true,
                    Forge = forge ? new ForgeStrategy() : null,
                    LastGearFloor = gearFloor
                }.Play(training: Training.Path);
                if (control.State != CampaignState.Completed) return;
                cleared++;
                if (AtlasCheckpoint.FirstCrown(control, true)) crowns++;
            }

            Control(plan, 9, ref oldGear, ref oldCrowns);
            Control(plan with { Priorities = RandomGroups(seed) }, Dungeon.FinalDepth, ref random, ref randomCrowns);
            var smith = forge ? new ForgeStrategy() : null;
            var game = new Expedition(kind, seed, Strategy.Tactical, plan) { IgnoreUniques = true, Forge = smith };
            var run = game.Play(training: Training.Path);
            Assert.DoesNotContain(run.History, d => d is Decision.SetSkill skill && Grimoire.All.Contains(skill.Skill));
            if (run.Cleared >= Dungeon.CampaignDepth) campaign++;
            var replay = uses.Replay(run);
            if (run.Depth >= Dungeon.FinalDepth)
            {
                last++;
                var fight = new BattleReview(run, Dungeon.FinalDepth);
                if (BasicWins(fight, alternate: false)) basic++;
                if (BasicWins(fight, alternate: true)) alternating++;
            }
            if (run.State == CampaignState.Completed)
            {
                Assert.Equal(0, run.Hero.Points);
                Assert.Equal(0, run.Hero.PathPoints);
                echo++;
                if (AtlasCheckpoint.FirstCrown(run, false)) safe++;
                if (AtlasCheckpoint.FirstCrown(run, true)) risk++;
                Sail(replay, patrol, peril: false);
                Sail(Copy(run), breach, peril: true);
                int defeats = refit.Lost;
                Sail(run, refit, peril: true, refit: game.Refit);
                if (defeats == refit.Lost) unbeaten++;
            }
            Assert.Equal(smith?.Orders.Count ?? 0, run.EssenceCrafts);
            if (smith == null || smith.Orders.Count == 0) continue;
            smiths++;
            foreach (var order in smith.Orders)
            {
                if (!order.Plan.Temper) refines++;
                else if (order.Tier == Modifier.ExceptionalTier) exceptional++;
                else if (order.Tier == 1) intact++;
                else weakened++;
            }
        }
        Assert.Equal(refit.Lost, refit.Defeats.Sum());
        Assert.True(unbeaten <= refit.Finished[^1]);
        output.WriteLine($"Series {plan.Path} {tactic.Key}: {campaign}/{echo} patrol {string.Join('/', patrol.Finished)}" +
            $" breach {string.Join('/', breach.Finished)} refit {string.Join('/', refit.Finished)}" +
            $" losses {string.Join('/', refit.Defeats)} simple {basic}/{alternating}/{last}" +
            $" first {safe}/{risk} old {oldGear}/{oldCrowns} random {random}/{randomCrowns} unbeaten {unbeaten}");
        output.WriteLine($"Effect {plan.Path} {tactic.Key}: {uses.Changed}/{uses.Turns} turns in {uses.Runs}/{campaign} runs");
        output.WriteLine($"Tactics {plan.Path} {tactic.Key}: III {uses.Phases}, flasks {uses.Flasks}, " +
            $"deaths hit/wound/other {uses.Hits}/{uses.Wounds}/{uses.Other}");
        if (forge)
        {
            output.WriteLine($"Smiths {plan.Path} {tactic.Key}: {smiths} users, {refines} refines, " +
                $"temper {exceptional}/{intact}/{weakened}");
            Assert.True(smiths > 0);
        }
        return new(plan.Path, tactic.Key, echo, basic, alternating, safe, risk, oldGear, oldCrowns, random,
            randomCrowns, breach.Finished[^1], refit.Finished[0], refit.Finished[^1], uses.Runs);
    }

    // Count changes on turns the hero actually played. A trigger which restores
    // mana at the cap, for instance, contributes nothing to this measurement.
    private sealed class EffectCount(Discipline key)
    {
        public int Turns { get; private set; }
        public int Changed { get; private set; }
        public int Runs { get; private set; }
        public int Phases, Flasks, Hits, Wounds, Other;

        public Campaign Replay(Campaign source)
        {
            int initial = Changed;
            var copy = source.Restart();
            Character? without = null;
            foreach (var decision in source.History)
            {
                var before = copy.Battle;
                if (copy.EnteredEcho && decision is Decision.Enter)
                {
                    Assert.True(copy.Hero.Has(key));
                    without = copy.Hero.PreviewDisciplines(copy.Hero.Disciplines.Where(d => d != key));
                }
                Assert.True(copy.Play(decision));
                if (decision is Decision.Act act)
                {
                    if (act.Command.Kind == ActionKind.Flask) Flasks++;
                    var turn = copy.LastTurn!;
                    Phases += turn.Events.Count(e => e.Kind == EventKind.ThirdPhase);
                    if (turn.Next.Life == 0)
                    {
                        switch (turn.Events.LastOrDefault(e => e.Kind is EventKind.EnemyStrike or
                            EventKind.WoundDamage or EventKind.Collapse).Kind)
                        {
                            case EventKind.EnemyStrike: Hits++; break;
                            case EventKind.WoundDamage: Wounds++; break;
                            default: Other++; break;
                        }
                    }
                }
                else if (decision is Decision.Enter && copy.OpeningDefeat != null) Other++;
                if (without == null || decision is not Decision.Act action || action.Command == Command.Flask) continue;
                Turns++;
                // This comparison is made after play. Include enemy actions to catch
                // changes to reflection and periodic effects before the next input.
                var alternative = new Combat(without, before!, copy.Seed).Commit(action.Command);
                if (TalentUseTests.Changed(copy.LastTurn!.Next, alternative?.Next)) Changed++;
            }
            if (Changed > initial) Runs++;
            return copy;
        }
    }
}
