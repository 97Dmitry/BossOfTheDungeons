using static BossOfTheDungeons.Tests.Battles.Arena;
using static BossOfTheDungeons.Domain.Heroes.Talent;

namespace BossOfTheDungeons.Tests.Battles;

public sealed class RecoveryTests
{
    private static int Gained(Forecast turn, EventKind kind) =>
        turn.Events.Where(e => e.Kind == kind).Sum(e => e.Amount);

    [Fact]
    public void WoundsOnMultipleEnemiesShareOneHealingLimitAfterAFreeFlask()
    {
        var hero = Hero();
        hero.GainExperience(10000);
        foreach (var id in new[] { CrossCut, Saturation, BlackVeil, DarkSustenance }) Assert.True(hero.Learn(id));
        int life = hero.Stats().Life;
        var start = Fight(hero, Foe(life: 1000), Foe(life: 1000), Foe(life: 1000));
        start.Life = 1;
        foreach (var enemy in start.Enemies) enemy.Effects.Apply(Status.Poison, 150, 3);
        var drink = Play(hero, start, Command.Flask);
        Assert.Equal(life * 40 / 100, drink.Next.Life - start.Life);
        var first = Play(hero, drink.Next, Command.Guard);
        Assert.Equal(life * 15 / 100, Gained(first, EventKind.Leech));
        Assert.Equal(3 * (life * 4 / 100), Gained(first, EventKind.Barrier));
        Assert.Equal(first.Events, Play(hero, drink.Next, Command.Guard).Events);
        var second = Play(hero, first.Next, Command.Attack(SkillId.Basic));
        Assert.Equal(life * 15 / 100, Gained(second, EventKind.Leech));
        Assert.Equal(1, start.Life);
    }

    [Fact]
    public void LosingBarrierBetweenReflectionsDoesNotRefillTheAllowance()
    {
        var hero = Hero();
        hero.GuardiansDefeated = 2;
        Assert.True(hero.Specialize(Ascendancy.Guardian, 8));
        Assert.True(hero.Train(Discipline.Shelter));
        Assert.True(hero.Train(Discipline.Mirror));
        var start = Fight(hero, Foe(strength: 40), Foe(strength: 40), Foe(strength: 40));
        var turn = Face(hero, start, Command.Guard, Move.Strike, Move.Strike, Move.Strike);
        Assert.Equal(3, turn.Events.Count(e => e.Kind == EventKind.Reflection));
        Assert.Equal(hero.Stats().Life * 20 / 100, Gained(turn, EventKind.Barrier));
        Assert.True(turn.Next.Barrier < Gained(turn, EventKind.Barrier));
    }
}
