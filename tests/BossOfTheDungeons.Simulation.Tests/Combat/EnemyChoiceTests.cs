using System.Diagnostics;
using static BossOfTheDungeons.Tests.Battles.Arena;
using BossOfTheDungeons.Domain.Battles.Resolution;

namespace BossOfTheDungeons.Tests.Simulation;

public sealed class EnemyChoiceTests(ITestOutputHelper output)
{
    private const int Samples = 128;

    private sealed class Summary
    {
        public int Kills, Rescues, Empty;
        private readonly Dictionary<Move, int> _moves = [];

        public void Add(Battle before, Battle after, Move move)
        {
            _moves[move] = _moves.GetValueOrDefault(move) + 1;
            if (after.Life == 0) Kills++;
            static bool Dying(Enemy ally) => ally.Effects.Damage(ally.Defense) >= ally.Health;
            if (after.Enemies.Count > 1 && Dying(before.Enemies[1]) && !Dying(after.Enemies[1])) Rescues++;
            bool useful = (before.Life, before.Barrier, before.Mana, before.Provoker, before.Slows.Percent)
                != (after.Life, after.Barrier, after.Mana, after.Provoker, after.Slows.Percent)
                || !before.Wounds.Active.SequenceEqual(after.Wounds.Active)
                || before.Enemies.Zip(after.Enemies).Any(pair =>
                    pair.First.Health != pair.Second.Health || pair.Second.Blocking ||
                    pair.Second.AllySource != null || !pair.First.Effects.Active.SequenceEqual(pair.Second.Effects.Active));
            if (!useful) Empty++;
        }

        public string Counts => string.Join(", ", _moves.OrderBy(p => p.Key)
            .Select(p => $"{Intent.NameOf(p.Key)} {p.Value}"));
    }

    [Fact]
    public void TacticalEnemiesRescueMoreAlliesThanRandomMovesWithoutLosingKills()
    {
        var hero = Hero();
        Summary queue = new(), random = new(), tactics = new();
        var stopwatch = new Stopwatch();
        int measured = 0;
        var kinds = Enum.GetValues<EnemyKind>();
        foreach (var kind in kinds)
        {
            Summary exposed = new(), guarded = new();
            foreach (bool defending in new[] { false, true })
            {
                var actor = Foe(kind, strength: 20);
                var state = Battle.Begin(hero, new Dungeon(9, Route.Shelter, [],
                    actor.Boss ? [actor] : [actor, Foe(EnemyKind.Revenant), Foe(EnemyKind.Hound)]));
                if (defending && !actor.Boss)
                {
                    state.Enemies[1].Health = 20;
                    state.Enemies[1].Effects.Apply(Status.Poison, 40, 2);
                }
                state.Guarded = defending;
                state.Life = defending ? hero.Health : 25;
                state.Wounds.Apply(Status.Poison, 4, 2);
                state.Wounds.Apply(Status.Burn, 4, 2);
                var resolver = new TurnResolver(hero, hero.Stats(), state, new Dice(0));
                var legal = EnemyAction.Legal(hero, state, 0).ToArray();
                var projected = legal.ToDictionary(a => a, a => resolver.ProjectEnemyAction(0, a));
                Assert.True(legal.Length > 1);
                for (int seed = 0; seed < Samples; seed++)
                {
                    Dice Stream() => new RunRandom(seed).BattleEvent(StreamId.Tactics, 9, 0, 0);
                    var patternMove = new EnemyAction(actor.Pattern[seed % actor.Pattern.Length]);
                    var randomMove = legal[Stream().Next(legal.Length)];
                    if (state.Enemies.Count == 3) stopwatch.Start();
                    var tacticalMove = EnemyOption.Select(resolver.Evaluate(0), Stream());
                    if (state.Enemies.Count == 3)
                    {
                        stopwatch.Stop();
                        measured++;
                    }
                    queue.Add(state, projected[patternMove], patternMove.Kind);
                    random.Add(state, projected[randomMove], randomMove.Kind);
                    tactics.Add(state, projected[tacticalMove], tacticalMove.Kind);
                    (defending ? guarded : exposed).Add(state, projected[tacticalMove], tacticalMove.Kind);
                }
                Assert.False(actor.Marked);
                Assert.Equal(0, actor.TurnsTaken);
                Assert.Equal(Enemy.MaxEnergy, actor.Energy);
            }
            Assert.NotEqual(exposed.Counts, guarded.Counts);
            output.WriteLine($"| {Bestiary.Get(kind).Name} | {exposed.Counts} | {guarded.Counts} |");
        }
        foreach (var sample in new[] { queue, random, tactics })
            output.WriteLine($"{sample.Kills} kills, {sample.Rescues} rescues, {sample.Empty} empty. {sample.Counts}");
        output.WriteLine($"Three enemies: {stopwatch.Elapsed.TotalMicroseconds / measured:F1} µs, n={measured}");
        Assert.True(tactics.Kills >= random.Kills);
        Assert.True(tactics.Rescues > random.Rescues);
        Assert.Equal(0, tactics.Empty);
    }
}
