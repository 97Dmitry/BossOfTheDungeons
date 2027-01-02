using static BossOfTheDungeons.Tests.Battles.Arena;
using static BossOfTheDungeons.Domain.Heroes.Discipline;

namespace BossOfTheDungeons.Tests.Simulation;

public sealed class GuardianTests(ITestOutputHelper output)
{
    private const int Starts = 32;
    private static readonly Discipline[] Shield = [ShieldBash, Counter, ShieldRim, IronRim];
    private static readonly Discipline[] Cover = [Shelter, Mirror, Intercept, StandFirm];
    private static readonly Discipline[] Response = [ThunderGuard, Discharge, Aftershock, LightningRod];
    private static readonly Discipline[] Mixed = [ShieldBash, Counter, ThunderGuard, Discharge];
    private static readonly (Discipline[] First, Discipline[] Extra)[] Plans =
    [
        (Shield, Cover), ([.. Shield[..3], ShieldHook], Cover),
        (Cover, Response), ([.. Cover[..3], Relief], Response),
        (Response, Shield), ([.. Response[..3], Thunderclap], Shield),
        (Mixed, Cover)
    ];

    [Fact]
    public void InterceptionSoftensTollWhileTheMixedPlanHitsHarderWithFetters()
    {
        var results = new Dictionary<Discipline, (int Hit, int Reflected, int Fetters, int Barrier, int Mana, int Shock)>();
        foreach (var (first, _) in Plans)
        {
            var hero = Hero();
            hero.GainExperience(10000);
            hero.GuardiansDefeated = 4;
            Assert.True(hero.Specialize(Ascendancy.Guardian, Dungeon.CampaignDepth));
            foreach (var talent in first) Assert.True(hero.Train(talent));
            Wear(hero, Uniques.For(Ascendancy.Guardian));
            hero.Study(SkillId.Fetters);
            Assert.True(hero.SetSkill(0, SkillId.Fetters));

            var bell = Foe(EnemyKind.Ringer, life: 3000, strength: 90) with
            {
                Defense = Bestiary.Get(EnemyKind.Ringer).Defense
            };
            var opening = Fight(hero, bell) with { Mana = 2 };
            var guard = Face(hero, opening, Command.Guard, Move.Toll);
            var reply = Preview(hero, guard.Next, Command.Attack(SkillId.Fetters));
            int hit = Assert.Single(guard.Events, e => e.Kind == EventKind.EnemyStrike).Amount;
            int reflected = Assert.Single(guard.Events, e => e.Kind == EventKind.Reflection).Amount;
            int damage = reply.DamageTo(0);
            int shock = guard.Next.Enemies[0].Effects.Active.SingleOrDefault(e => e.Kind == Status.Shock)?.Turns ?? 0;
            results.Add(first[^1], (hit, reflected, damage, guard.Next.Barrier, guard.Next.Mana, shock));
            output.WriteLine($"{first[^1]}: hit {hit}, reflection {reflected}, fetters {damage}, " +
                $"barrier {guard.Next.Barrier}, mana {guard.Next.Mana}, shock {shock}");
        }

        Assert.True(results[StandFirm].Hit < results[Relief].Hit);
        Assert.True(results[Relief].Mana > results[StandFirm].Mana);
        Assert.True(results[IronRim].Reflected > results[ShieldHook].Reflected);
        Assert.True(results[Thunderclap].Shock > results[LightningRod].Shock);
        Assert.True(results[StandFirm].Hit < results[IronRim].Hit);
        Assert.True(results[IronRim].Hit < results[Discharge].Hit);
        Assert.True(results[LightningRod].Reflected > results[Discharge].Reflected);
        Assert.True(results[LightningRod].Mana > results[Discharge].Mana);
        Assert.True(results[Discharge].Fetters > results[LightningRod].Fetters);
        Assert.True(results[StandFirm].Barrier > results[Discharge].Barrier);
    }

    [Fact]
    public void BothFinishesOfEachBranchAndAMixedPlanReachTheEcho()
    {
        var baseline = ClassBuilds.For(CharacterClassEnum.Warrior, Ascendancy.Guardian);
        var priorities = baseline.Priorities.Select(t => t == Talent.Shelter ? Talent.Shieldcraft : t).ToArray();
        HashSet<int>? ironRimWins = null;
        foreach (var (first, extra) in Plans)
        {
            var plan = baseline with { Priorities = priorities, PathOrder = first };
            Assert.All(extra, d => Assert.DoesNotContain(d, first));
            Assert.Contains(PathPlans.Allocate(Ascendancy.Guardian, 4), a => a.SequenceEqual(extra));
            var gates = new Dictionary<int, GateComparison>();
            var victories = new HashSet<int>();
            int crowned = 0, rare = 0, used = 0, shield = 0, signalled = 0;
            foreach (int seed in Enumerable.Range(74000, Starts))
            {
                var run = new Expedition(CharacterClassEnum.Warrior, seed, Strategy.Tactical, plan)
                    .Play(training: Training.Trophies);
                if (run.State == CampaignState.Completed) victories.Add(seed);
                if (run.Cleared >= Dungeon.CampaignDepth) crowned++;
                var purchases = run.History.OfType<Decision.Train>().Select(d => d.Choice).ToArray();
                Assert.Equal(first.Take(purchases.Length), purchases);
                var (cast, changed, equipped, triggered) = Replay(run, first, extra, gates);
                if (triggered) signalled++;
                if (changed && first[^1] is IronRim or ShieldHook) Assert.True(equipped);
                if (cast) rare++;
                if (changed) used++;
                if (equipped) shield++;
            }
            if (ironRimWins == null)
            {
                Assert.Equal(IronRim, first[^1]);
                ironRimWins = victories;
            }
            int gained = victories.Except(ironRimWins).Count();
            int lost = ironRimWins.Except(victories).Count();
            output.WriteLine($"{first[^1]}: campaign {crowned}/{Starts}, echo {victories.Count}/{Starts}, " +
                $"vs IronRim +{gained} -{lost}, rare {rare}, " +
                $"shield in Echo {shield}, path event {signalled}, fourth point changed a turn {used}");
            foreach (var (depth, count) in gates) output.WriteLine($"{first[^1]} at {depth}: {count}");
            Assert.NotEmpty(victories);
            Assert.True(rare > 0);
            Assert.True(shield > 0);
            if (first[^1] != Discharge) Assert.True(signalled > 0, first[^1].ToString());
            Assert.True(used > 0, first[^1].ToString());
        }
    }

    private static (bool Cast, bool Changed, bool Equipped, bool Triggered) Replay(Campaign run,
        Discipline[] first, Discipline[] extra, Dictionary<int, GateComparison> gates)
    {
        bool cast = false, changed = false, equipped = false, triggered = false;
        var copy = run.Restart();
        Character? without = null;
        foreach (var decision in run.History)
        {
            if (decision is Decision.Enter enter && copy.Hero.Path == Ascendancy.Guardian)
            {
                if (enter.Route == Route.Boss)
                {
                    if (!gates.TryGetValue(copy.Depth, out var gate)) gates[copy.Depth] = gate = new();
                    gate.Compare(copy, first, extra);
                }
                if (copy.EnteredEcho)
                {
                    var hero = copy.Hero;
                    Assert.True(hero.Has(first[^1]));
                    equipped |= hero.Stats().HasShield;
                    without = hero.PreviewDisciplines(first[..^1]);
                }
            }
            var before = copy.Battle;
            if (!copy.Play(decision)) Assert.Fail($"Seed {run.Seed}, depth {copy.Depth}, {decision}");
            if (decision is not Decision.Act action) continue;
            cast |= Skill.Get(action.Command.Skill).Source != null;
            if (without == null || action.Command.Kind == ActionKind.Flask) continue;
            triggered |= copy.LastTurn!.Events.Any(e => e.Kind == EventKind.PathEffect && e.Source == first[^1]);
            if (changed) continue;
            var alternative = new Combat(without, before!, run.Seed).Commit(action.Command);
            var after = copy.LastTurn.Next;
            changed = TalentUseTests.Changed(after, alternative?.Next) || alternative != null &&
                after.Enemies.Zip(alternative.Next.Enemies).Any(pair => pair.First.Blocking != pair.Second.Blocking);
        }
        Assert.Equal(run.State, copy.State);
        Assert.Equal(run.Cleared, copy.Cleared);
        return (cast, changed, equipped, triggered);
    }

    // Only the replay of this encounter gets extra purchases. Later camps always
    // use the actual campaign journal, including equipment, rewards and lost life.
    private sealed class GateComparison
    {
        private int _fights, _wins, _saved, _lost, _changed;

        internal void Compare(Campaign camp, Discipline[] first, Discipline[] extra)
        {
            var hero = camp.Hero;
            int points = hero.GuardiansDefeated;
            Assert.Equal(points, hero.Disciplines.Count);
            var doubled = hero.PreviewDisciplines(first.Concat(extra).Take(points * 2));
            Assert.Equal(2 * points, doubled.Disciplines.Count);
            var room = camp.Scout(Route.Boss);
            var normal = EncounterTrial.Play(hero, room, camp.Seed);
            var more = EncounterTrial.Play(doubled, room, camp.Seed);
            _fights++;
            if (normal.Won) _wins++;
            if (normal.Won && !more.Won) _lost++;
            if (!normal.Won && more.Won) _saved++;
            if (normal != more) _changed++;
        }

        public override string ToString() =>
            $"wins {_wins} → {_wins + _saved - _lost}/{_fights}, gained {_saved}, lost {_lost}, changed {_changed}";
    }
}
