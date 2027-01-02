using static BossOfTheDungeons.Tests.Battles.Arena;

namespace BossOfTheDungeons.Tests.Simulation;

public sealed class WeakerHitTests(ITestOutputHelper output)
{
    [Fact]
    public void BrutalityLeavesTormentWithOnlyTheDamagePenaltyOnFireball()
    {
        var mage = Hero(CharacterClassEnum.Mage);
        mage.GainExperience(10000);
        mage.GuardiansDefeated = 2;
        Assert.True(mage.Specialize(Ascendancy.Occultist, 8));
        Assert.True(mage.Train(Discipline.Blight));
        Assert.True(mage.Link(Support.Brutality, SkillId.FireBall));
        var opening = Fight(mage, Foe());
        var spell = Command.Attack(SkillId.FireBall);
        var ordinary = Preview(mage, opening, spell);
        Assert.True(mage.Train(Discipline.Torment));
        var weakened = Preview(mage, opening, spell);
        Assert.Empty(ordinary.Next.Enemies[0].Effects.Active);
        Assert.Empty(weakened.Next.Enemies[0].Effects.Active);
        Assert.True(weakened.DamageTo(0) < ordinary.DamageTo(0));
        Assert.Equal(ordinary.Next.Mana, weakened.Next.Mana);
        output.WriteLine($"Fireball with Brutality: {ordinary.DamageTo(0)} → {weakened.DamageTo(0)}");
    }

    [Theory]
    [InlineData(CharacterClassEnum.Mage, Ascendancy.Occultist, Discipline.Torment)]
    [InlineData(CharacterClassEnum.Thief, Ascendancy.Pickpocket, Discipline.Fingers)]
    public void TheSecondPointCanTradeDamageForLongerWoundsOrAnExtraHit(
        CharacterClassEnum kind, Ascendancy path, Discipline talent)
    {
        var order = PathTalents.Branches(path)[0].Nodes[..4];
        Assert.Equal(talent, order[1]);
        var plan = PathLoadout.For(kind, path) with { PathOrder = [.. order] };
        int inspected = 0, better = 0, weaker = 0, lost = 0;
        foreach (int seed in Enumerable.Range(74000, 32))
        {
            var game = new Expedition(kind, seed, Strategy.Tactical, plan).Play(training: Training.Trophies);
            var replay = game.Restart();
            foreach (var decision in game.History)
            {
                if (replay.Cleared >= 12) break;
                // Floors 9–12 isolate the second purchase without removing a later talent's prerequisite.
                if (replay.Hero.Has(talent) && decision is Decision.Act action && action.Command.TargetsEnemy())
                {
                    var before = replay.Battle!;
                    var root = replay.Hero.PreviewDisciplines([order[0]]);
                    var first = new Combat(root, before, seed).Preview(action.Command)!.Next;
                    var second = new Combat(replay.Hero, before, seed).Preview(action.Command)!.Next;
                    inspected++;
                    var paired = first.Enemies.Zip(second.Enemies).ToArray();
                    if (paired.Any(e => e.Second.Health < e.First.Health ||
                        e.Second.Effects.Active.Sum(a => a.Turns) > e.First.Effects.Active.Sum(a => a.Turns)))
                        better++;

                    // Count only an unambiguous loss. A different wound, resource or death can repay the cost.
                    int damage = paired.Sum(e => e.Second.Health - e.First.Health);
                    if (damage > 0 && (first.Life, first.Barrier, first.Mana, first.Charge) ==
                        (second.Life, second.Barrier, second.Mana, second.Charge) &&
                        paired.All(e => e.First.Health <= e.Second.Health && e.First.Alive == e.Second.Alive &&
                            e.First.Effects.Active.SequenceEqual(e.Second.Effects.Active) &&
                            e.First.Slows.Active.SequenceEqual(e.Second.Slows.Active)))
                    {
                        if (weaker == 0)
                            output.WriteLine($"{talent} seed {seed} floor {replay.Depth} {action.Command} lost {damage}");
                        weaker++;
                        lost += damage;
                    }
                }
                Assert.True(replay.Play(decision));
            }
        }
        output.WriteLine($"{talent} attacks {inspected} more damage or longer effects {better} " +
            $"uncompensated hits {weaker} damage lost {lost}");
        Assert.True(better > 0);
    }
}
