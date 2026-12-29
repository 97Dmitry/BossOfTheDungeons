using BossOfTheDungeons.GUI;
using BossOfTheDungeons.Persistence;
using BossOfTheDungeons.Tests.Interface;
using BossOfTheDungeons.Tests.Simulation;

namespace BossOfTheDungeons.Tests.Persistence;

public sealed class TacticalReplayTests
{
    private static Campaign Reload(Campaign run)
    {
        using var buffer = new MemoryStream();
        Replay.Write(buffer, run);
        buffer.Position = 0;
        return Replay.Read(buffer);
    }

    private static void SameState(Battle a, Battle b)
    {
        Assert.Equal((a.Time, a.Round, a.HeroReadiness, a.HeroActions, a.Groups, a.TicksFinished),
            (b.Time, b.Round, b.HeroReadiness, b.HeroActions, b.Groups, b.TicksFinished));
        Assert.Equal(a.Pending.ToArray(), b.Pending.ToArray());
        Assert.Equal(a.OpeningEvents, b.OpeningEvents);
        Assert.Equal(a.Wounds.Active, b.Wounds.Active);
        Assert.Equal(a.Slows.Active, b.Slows.Active);
        Assert.Equal((a.Provoker, a.Guarded, a.InterruptSpent, a.InterruptedThisTick),
            (b.Provoker, b.Guarded, b.InterruptSpent, b.InterruptedThisTick));
        Assert.Equal((a.Drank, a.Life, a.Barrier, a.Mana, a.Charge), (b.Drank, b.Life, b.Barrier, b.Mana, b.Charge));
        Assert.Equal(a.Enemies.Count, b.Enemies.Count);
        foreach (var (first, second) in a.Enemies.Zip(b.Enemies))
        {
            Assert.Equal((first.Kind, first.Readiness, first.Health, first.TurnsTaken, first.Energy, first.Phase),
                (second.Kind, second.Readiness, second.Health, second.TurnsTaken, second.Energy, second.Phase));
            Assert.Equal((first.AllySource, first.AidUntil, first.AidReady, first.TauntReady, first.BoostUntil),
                (second.AllySource, second.AidUntil, second.AidReady, second.TauntReady, second.BoostUntil));
            Assert.Equal((first.Marked, first.Blocking, first.Resonance, first.Resonated, first.Inherited),
                (second.Marked, second.Blocking, second.Resonance, second.Resonated, second.Inherited));
            Assert.Equal(first.Effects.Active, second.Effects.Active);
            Assert.Equal(first.Slows.Active, second.Slows.Active);
        }
    }

    private static Campaign Berserker(int seed, bool second)
    {
        const CharacterClassEnum kind = CharacterClassEnum.Warrior;
        var (a, b) = BuildPairs.For(kind, Ascendancy.Berserker);
        var game = new Expedition(kind, seed, Strategy.Tactical, (second ? b : a).Plan, tactical: true)
        {
            IgnoreUniques = true,
            Forge = new ForgeStrategy()
        };
        return game.Play(training: Training.Path);
    }

    [Theory]
    [InlineData(true, EnemyKind.Kiln)]
    [InlineData(false, EnemyKind.Ringer)]
    public void BothThresholdsPersistAndGiveTheSameNextAction(bool second, EnemyKind guardian)
    {
        var source = Berserker(40001, second);
        var run = source.Restart();
        var phases = new HashSet<int>();
        foreach (var decision in source.History)
        {
            if (run.Battle?.Enemies.FirstOrDefault(e => e.Kind == guardian && e.Alive) is { Phase: >= 2 } boss &&
                phases.Add(boss.Phase))
            {
                var copy = Reload(run);
                SameState(run.Battle, copy.Battle!);
                Assert.True(copy.Play(decision));
                Assert.True(run.Play(decision));
                Assert.Equal(run.LastTurn!.Events, copy.LastTurn!.Events);
                SameState(run.LastTurn.Next, copy.LastTurn.Next);
            }
            else Assert.True(run.Play(decision));
        }
        Assert.Equal([2, 3], phases.Order());
    }

    [Fact]
    public void ALinkAndTheDeathOfItsSourceAreBothReplayed()
    {
        var source = Berserker(40003, false);
        var run = source.Restart();
        foreach (var decision in source.History)
        {
            if (run.Battle?.Enemies.FirstOrDefault(e => e.AllySource != null)?.AllySource is not int index)
            {
                Assert.True(run.Play(decision));
                continue;
            }

            var linked = Reload(run);
            SameState(run.Battle, linked.Battle!);
            Assert.True(run.Play(decision));
            Assert.True(linked.Play(decision));
            Assert.Equal(run.LastTurn!.Events, linked.LastTurn!.Events);
            if (run.Battle == null || run.Battle.Enemies[index].Alive) continue;
            var reloaded = Reload(run);
            SameState(run.Battle, reloaded.Battle!);
            Assert.DoesNotContain(reloaded.Battle!.Enemies, e => e.AllySource == index);
            return;
        }
        Assert.Fail("Ожидалась гибель источника действующей связи.");
    }

    [Fact]
    public void OblivionReportsTheChargeLostAfterTheHeroesOwnActionEvenOnReplay()
    {
        var run = Berserker(40001, false);
        Assert.True(run.Play(new Decision.OpenAtlas()));
        foreach (var district in new[] { District.Foundry, District.Gardens, District.Observatory })
            AtlasCheckpoint.Conquer(run, district);
        Assert.True(run.Play(new Decision.Venture(District.Heart, false)));
        var attack = Command.Attack(SkillId.Basic);
        while (run.Battle is { } before)
        {
            int charge = new Combat(run.Hero, before, run.Seed).Preview(attack)!.Next.Charge;
            Assert.True(run.Play(new Decision.Act(attack)));
            if (!run.LastTurn!.Events.Any(e => e.Kind == EventKind.Forget)) continue;
            Assert.True(charge > 0);
            Assert.Equal(0, run.LastTurn.Next.Charge);
            Assert.Equal(charge, Assert.Single(run.LastTurn.Events, e => e.Kind == EventKind.Forget).Amount);
            var copy = Reload(run);
            var replayed = new BattleReview(copy, copy.Depth).Turns[^1].Result;
            Assert.Equal(run.LastTurn.Events, replayed.Events);
            var panel = new Panel();
            BattleLog.Append(panel, replayed);
            Assert.Contains(panel, line => line.Text.Contains($"Забвение: шкала класса −{charge}"));
            return;
        }
        Assert.Fail("Ожидалось Забвение после атаки Воина.");
    }

    [Fact]
    public void InitiativeAndSlowingAreRestoredFromTheFirstDecision()
    {
        var run = Campaign.Start("Шаг", CharacterClassEnum.Mage, 7);
        Assert.True(run.Play(new Decision.Learn(Talent.Fleet)));
        Assert.True(run.Play(new Decision.BuySkill(SkillId.Slow)));
        Assert.True(run.Play(new Decision.SetSkill(1, SkillId.Slow)));
        Assert.True(run.Play(new Decision.Enter(Route.Shelter)));
        Assert.True(run.Play(new Decision.Act(Command.Attack(SkillId.Slow))));
        var copy = Reload(run);
        Assert.Equal(run.History, copy.History);
        Assert.Equal(run.LastTurn!.Events, copy.LastTurn!.Events);
        SameState(run.LastTurn.Next, copy.LastTurn.Next);
        Assert.True(copy.Tactical);
        Assert.Contains(copy.LastTurn.Events, e => e.Kind == EventKind.Slowed);
    }

    [Fact]
    public void DrinkingInsideATieKeepsTheRestOfTheGroupAfterReloadAndInReview()
    {
        // Find an opening where the hero wins the draw but needs to cleanse a hazard.
        var run = Enumerable.Range(0, 500)
            .Select(seed => Campaign.Start("Ход", CharacterClassEnum.Warrior, seed))
            .First(c => c.Play(new Decision.Enter(Route.Altar)) && c.Battle!.Pending.Length == 1 &&
                c.Play(new Decision.Act(Command.Flask)));
        var loaded = Reload(run);
        Assert.True(loaded.Battle!.Drank);
        Assert.Equal(0, Assert.Single(loaded.Battle.Pending));
        SameState(run.Battle!, loaded.Battle);
        int history = loaded.History.Count;
        Assert.False(loaded.Play(new Decision.Act(Command.Flask)));
        Assert.Equal(history, loaded.History.Count);
        var order = new Decision.Act(Command.Guard);
        Assert.True(run.Play(order));
        Assert.True(loaded.Play(order));
        Assert.Equal(run.LastTurn!.Events, loaded.LastTurn!.Events);
        SameState(run.LastTurn.Next, loaded.LastTurn.Next);
        var review = new BattleReview(loaded, 1);
        Assert.Equal(2, review.Turns.Count);
        Assert.Equal(loaded.LastTurn.Events, review.Turns[1].Result.Events);
        Assert.Contains(loaded.LastTurn.Events, e => e.Kind == EventKind.EnemyMove);
        var alternative = new Combat(review.Hero, review.Turns[1].Before, run.Seed)
            .Preview(Command.Attack(SkillId.Basic))!;
        Assert.DoesNotContain(alternative.Events, e => e.Kind == EventKind.EnemyMove);
        Assert.Equal(review.Turns[1].Before.Time, alternative.Next.Time);
    }

    internal static Campaign AmbushInTheBreach()
    {
        const CharacterClassEnum kind = CharacterClassEnum.Warrior;
        var build = BuildPairs.Tactical(kind, Ascendancy.Berserker).A.Plan;
        var game = new Expedition(kind, 40000, Strategy.Tactical, build, tactical: true)
        {
            IgnoreUniques = true,
            Forge = new ForgeStrategy()
        };
        var source = game.Play(training: Training.Path);
        AtlasComparisonTests.Sail(source, new(), peril: true, refit: game.Refit);
        return source;
    }

    [Fact]
    public void DefeatBeforeInputStillHasAnEncounterAndRestoresTheHeroInTheRefuge()
    {
        var source = AmbushInTheBreach();
        var run = source.Restart();
        foreach (var choice in source.History)
        {
            if (choice is Decision.Venture && run.Depth == 30)
            {
                var full = Reload(run);
                while (full.DecisionsLeft > 85) Assert.True(full.Play(new Decision.SwitchSkills()));
                var menu = new Menu(new ScriptedTerminal("0"));
                Assert.False(new Session(full, menu, () => { }).Play(choice));
                Assert.Equal(85, full.DecisionsLeft);
                Assert.True(full.Play(new Decision.Extract()));
            }
            Assert.True(run.Play(choice));
            if (run.OpeningDefeat != null) break;
        }
        var copy = Reload(run);
        Assert.Equal(31, copy.Depth);
        Assert.Equal(CampaignState.Camp, copy.State);
        Assert.Equal(ReturnKind.Lost, copy.Atlas!.LastReturn!.Kind);
        Assert.Contains(copy.Depth, copy.Atlas.Losses);
        Assert.Null(copy.LastTurn);
        Assert.Equal(copy.Hero.Stats().Life, copy.Hero.Health);
        Assert.Equal(Character.MaxFlasks, copy.Hero.Flasks);
        Assert.Empty(copy.Atlas.Cargo.Drops);
        var review = new BattleReview(copy, copy.Depth);
        Assert.Empty(review.Turns);
        Assert.Equal(0, review.Opening.Life);
        Assert.Equal(run.OpeningDefeat!.OpeningEvents, review.Opening.OpeningEvents);
        var terminal = new ScriptedTerminal("0");
        DefeatScreen.Open(review, new Menu(terminal));
        Assert.Contains("наносит вам", Assert.Single(terminal.Frames));
        Assert.True(copy.Play(new Decision.Venture(District.Foundry, false)));
        Assert.Equal(32, copy.Depth);
        Assert.Equal(review.Opening.OpeningEvents, new BattleReview(copy, 31).Opening.OpeningEvents);
    }

    [Theory]
    [InlineData(84, false)]
    [InlineData(85, true)]
    public void AdmissionReservesUpToFortyTwoMainActionsAndDrinks(int left, bool allowed)
    {
        var run = Campaign.Start("Шаг", CharacterClassEnum.Warrior, 17);
        while (run.DecisionsLeft > left)
        {
            Assert.True(run.Play(run.Hero.Links.ContainsKey(Support.Thrift)
                ? new Decision.Unlink(Support.Thrift) : new Decision.Link(Support.Thrift, run.Hero.Skills[0])));
        }
        var session = new Session(run, new Menu(new ScriptedTerminal("0")), () => { });
        Assert.Equal(allowed, session.Play(new Decision.Enter(Route.Shelter)));
        Assert.Equal(left - (allowed ? 1 : 0), run.DecisionsLeft);
    }
}
