using BossOfTheDungeons.Persistence;

namespace BossOfTheDungeons.Tests.Simulation;

public sealed class TacticalChoiceTests(ITestOutputHelper output)
{
    [Fact]
    public void EachPlanBenefitsFromADifferentDecisionOnAMatchedOpening()
    {
        foreach (var kind in Enum.GetValues<CharacterClassEnum>())
            foreach (var path in Talents.Paths(kind))
            {
                var (a, b) = BuildPairs.For(kind, path);
                var choices = Openings(kind, a, b).ToArray();
                // A choice may exclude one seed on the other side. Keeping the two
                // strongest witnesses on different seeds is therefore sufficient.
                IEnumerable<Choice> Best(Func<Choice, Trial> plan) =>
                    choices.Where(c => plan(c).Advantage != null)
                        .OrderByDescending(c => plan(c).Effect).DistinctBy(c => c.Seed).Take(2);
                var examples = (from left in Best(c => c.A)
                                from right in Best(c => c.B)
                                where left.Seed != right.Seed
                                orderby Math.Min(left.A.Effect, right.B.Effect) descending,
                                    left.A.Effect + right.B.Effect descending
                                select (left, right)).FirstOrDefault();
                Assert.True(examples.left != null && examples.right != null,
                    $"{path}: {choices.Length} divergent openings, A {choices.Count(c => c.A.Advantage != null)}, B {choices.Count(c => c.B.Advantage != null)}");
                Verify(path, examples.left, true);
                Verify(path, examples.right, false);
            }
    }

    // At the camp before each encounter use exactly the same history in both arms.
    // Pay both refunds and buy the other skill even on the arm keeping the old plan.
    private static IEnumerable<Choice> Openings(CharacterClassEnum kind, Tactic a, Tactic b)
    {
        foreach (int seed in Enumerable.Range(40000, 32))
        {
            var source = new Expedition(kind, seed, Strategy.Tactical, a.Plan) { IgnoreUniques = true }
                .Play(training: Training.Path);
            var camp = source.Restart();
            foreach (var decision in source.History)
            {
                if (camp.EnteredEcho && decision is Decision.Enter enter)
                {
                    int cost = camp.Hero.RefundCost + PathTalents.RefundPrice +
                        (camp.Hero.Knows(b.Plan.Skills[2]) ? 0 : Shopping.Shop.SkillPrice);
                    if (camp.Hero.Gold >= cost)
                    {
                        var left = Prepare(camp, a.Plan, b.Plan.Skills[2], enter);
                        var right = Prepare(camp, b.Plan, b.Plan.Skills[2], enter);
                        Assert.Equal(camp.Hero.Gold - cost, left.Hero.Gold);
                        Assert.Equal(left.Hero.Gold, right.Hero.Gold);
                        Assert.Equal(left.Hero.LifeFraction, right.Hero.LifeFraction);
                        Assert.Equal(left.Battle!.Flasks, right.Battle!.Flasks);
                        Assert.Equal(left.Battle.Enemies.Select(e => (e.Kind, e.Health)),
                            right.Battle.Enemies.Select(e => (e.Kind, e.Health)));
                        if (Divergence(left, right, a.Key, b.Key) is { } choice) yield return choice;
                    }
                }
                Assert.True(camp.Play(decision));
            }
        }
    }

    private static Campaign Prepare(Campaign camp, Build plan, SkillId purchase, Decision.Enter enter)
    {
        var run = AtlasComparisonTests.Copy(camp);
        var hero = run.Hero;
        void Play(Decision d) => Assert.True(run.Play(d), $"{plan.Path}: {d}");
        if (!hero.Knows(purchase)) Play(new Decision.BuySkill(purchase));
        Play(new Decision.Refund());
        Play(new Decision.RefundPath());
        foreach (var id in plan.Priorities.Take(hero.Level)) Play(new Decision.Learn(id));
        foreach (var id in plan.PathOrder!) Play(new Decision.Train(id));
        while (hero.Links.Count > 0) Play(new Decision.Unlink(hero.Links.Keys.First()));
        if (hero.Skills[2] != plan.Skills[2]) Play(new Decision.SetSkill(2, plan.Skills[2]));
        if (hero.ActiveSet.Aura != plan.Aura) Play(new Decision.Attune(plan.Aura));
        foreach (var (support, skill) in plan.Links) Play(new Decision.Link(support, skill));
        Assert.Equal(0, hero.Points);
        Assert.Equal(0, hero.PathPoints);
        Play(enter);
        return run;
    }

    private sealed record Choice(int Seed, int Depth, int Round, Trial A, Trial B);
    private sealed record Trial(Campaign Run, Command Pick, Forecast Forecast, Command Alternative, string? Advantage, int Effect);

    private static Command Move(Character hero, Battle battle, int seed) =>
        Expedition.Move(hero, battle, seed, Strategy.Tactical, interrupt: true, empower: true);

    private static Choice? Divergence(Campaign a, Campaign b, Discipline left, Discipline right)
    {
        while (a.Battle is { } x && b.Battle is { } y)
        {
            var first = Move(a.Hero, x, a.Seed);
            var second = Move(b.Hero, y, b.Seed);
            if (first != second)
            {
                if (first == Command.Flask || second == Command.Flask) return null;
                return new(a.Seed, a.Depth, x.Round,
                    Compare(a, first, second, left), Compare(b, second, first, right));
            }
            Assert.True(a.Play(new Decision.Act(first)));
            Assert.True(b.Play(new Decision.Act(second)));
        }
        return null;
    }

    private static Trial Compare(Campaign run, Command pick, Command other, Discipline key)
    {
        var hero = run.Hero;
        var battle = run.Battle!;
        var combat = new Combat(hero, battle, run.Seed);
        if (combat.Blocked(other) != null)
            other = pick != Command.Guard && !battle.Guarded ? Command.Guard :
                Command.Attack(SkillId.Basic, Enumerable.Range(0, battle.Enemies.Count).First(i => battle.Enemies[i].Alive));
        var preview = combat.Preview(pick)!;
        var chosen = Follow(hero, battle, run.Seed, pick);
        var alternative = Follow(hero, battle, run.Seed, other);
        var without = hero.PreviewDisciplines(hero.Disciplines.Where(d => d != key));
        var stripped = Follow(without, battle, run.Seed, pick);
        var control = Follow(without, battle, run.Seed, other);
        string? advantage = chosen!.AdvantageOver(alternative!);
        int effect = stripped == null || control == null || stripped.AdvantageOver(control) == null ? 2 :
            stripped.Differs(chosen) || control.Differs(alternative!) ? 1 : 0;
        return new(run, pick, preview, other, advantage, effect);
    }

    private sealed record Result(Battle End, int Paid)
    {
        private int Threats => End.Enemies.Count(e => e.Alive);

        public bool Differs(Result other) => Paid != other.Paid || End.Flasks != other.End.Flasks ||
            TalentUseTests.Changed(End, other.End);

        public string? AdvantageOver(Result other)
        {
            if (End.Life == 0) return null;
            if (other.End.Life == 0) return $"life {End.Life}:0";
            if (Threats < other.Threats) return $"enemies {Threats}:{other.Threats}";
            if (Threats > other.Threats) return null;
            if (End.Flasks > other.End.Flasks) return $"flasks {End.Flasks}:{other.End.Flasks}";
            if (Paid > other.Paid) return $"reactions {Paid}:{other.Paid}";
            return null;
        }
    }

    private static Result? Follow(Character hero, Battle battle, int seed, Command command)
    {
        int turns = 0, paid = 0;
        while (!battle.Over && turns < 2)
        {
            var preview = new Combat(hero, battle, seed).Preview(command);
            if (preview == null) return null;
            paid += preview.Events.Count(e => e.Kind == EventKind.Reaction && e.Amount > 0);
            battle = preview.Next;
            if (command != Command.Flask) turns++;
            if (!battle.Over && turns < 2) command = Move(hero, battle, seed);
        }
        return new(battle, paid);
    }

    private void Verify(Ascendancy path, Choice choice, bool left)
    {
        static string Show(Command action) => $"{action.Kind}/{action.Skill}/{action.Target}";
        var trial = left ? choice.A : choice.B;
        Assert.NotEqual(trial.Pick, trial.Alternative);
        Assert.True(trial.Effect > 0, $"{path}: removing the defining talent changed neither outcome");
        output.WriteLine($"Choice {path} {(left ? 'A' : 'B')} {choice.Seed}/{choice.Depth}/{choice.Round} " +
            $"{Show(choice.A.Pick)} vs {Show(choice.B.Pick)} alternative {Show(trial.Alternative)} " +
            $"{trial.Advantage} effect {trial.Effect}");
        foreach (var branch in new[] { choice.A, choice.B })
        {
            var run = branch.Run;
            Assert.True(run.Play(new Decision.Act(branch.Pick)));
            using var stream = new MemoryStream();
            Replay.Write(stream, run);
            stream.Position = 0;
            var loaded = Replay.Read(stream);
            var turn = new BattleReview(loaded, choice.Depth).Turns[^1];
            Assert.Equal(branch.Pick, turn.Command);
            foreach (var result in new[] { run.LastTurn!, loaded.LastTurn!, turn.Result })
            {
                Assert.Equal(branch.Forecast.Events, result.Events);
                Assert.False(TalentUseTests.Changed(branch.Forecast.Next, result.Next));
            }
        }
    }
}
