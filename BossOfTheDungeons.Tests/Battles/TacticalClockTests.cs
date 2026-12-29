using static BossOfTheDungeons.Tests.Battles.Arena;

namespace BossOfTheDungeons.Tests.Battles;

public sealed class TacticalClockTests
{
    [Theory]
    [InlineData(3333, true)]
    [InlineData(3334, false)]
    public void HasteUsesExactTimeAcrossRoomsAndIncludesTheLastInstant(int finalTime, bool won)
    {
        var hero = Hero();
        hero.Tactical = true;
        var contract = EchoContract.Offer(new(7), 17, new(ContractKind.Haste, Slot.Ring1))!;
        int maximum = hero.Stats().Life;
        foreach (int duration in new[] { 3333, 3334, finalTime })
        {
            var battle = Fight(hero, Foe(life: 1)) with
            {
                Contract = contract.Enter(Route.Shelter),
                Time = duration,
                HeroReadiness = Initiative.Threshold
            };
            var result = new Combat(hero, battle, 9).Commit(Command.Attack(SkillId.Basic))!;
            contract = result.Next.Contract!;
            Assert.True(result.Next.Won);
        }
        Assert.Equal(6667 + finalTime, contract.Time);
        Assert.Equal(won, contract.Fulfilled);
        Assert.Equal(!won, contract.Broken);
    }

    [Theory]
    [InlineData(ContractKind.Haste)]
    [InlineData(ContractKind.Pilgrimage)]
    [InlineData(ContractKind.Abstinence)]
    public void ContractTimeIncludesTheWaitBeforeFirstInput(ContractKind kind)
    {
        var hero = Hero(CharacterClassEnum.Thief);
        hero.Tactical = true;
        var contract = EchoContract.Offer(new(7), 17, new(kind, Slot.Ring1))!;
        var ready = Combat.Open(hero, Fight(hero, Foe()) with { Contract = contract, Life = 1 }, 7);
        Assert.Equal(910, ready.Time);
        Assert.Equal(ready.Time, ready.Contract!.Time);
        // Waiting for the first input is not an action or a damage event.
        Assert.True(ready.Contract.Active);
    }

    [Fact]
    public void AHitBelowHalfBreaksAbstinenceBeforeTheHeroCanRecover()
    {
        var hero = Hero();
        hero.Tactical = true;
        int maximum = hero.Stats().Life;
        var room = new Dungeon(17, Route.Shelter, [], [Foe(EnemyKind.Hound, strength: 16)]);
        var contract = EchoContract.Offer(new(7), 17, new(ContractKind.Abstinence, Slot.Ring1))!;
        var opening = Battle.Begin(hero, room, contract) with { Life = EchoContract.MinimumLife(maximum), Barrier = 0 };
        var ready = Combat.Open(hero, opening, 3);
        Assert.True(ready.Contract!.Broken);
        Assert.True(ready.Life > 0);
        Assert.False(contract.Broken);
        Assert.True(ready.Life < EchoContract.MinimumLife(maximum));
    }

    [Fact]
    public void DrinkingDoesNotRefreshATicksSharedHealingAndBarrierBudgets()
    {
        var hero = Hero(CharacterClassEnum.Thief);
        hero.Tactical = true;
        hero.GainExperience(10000);
        foreach (var id in new[] { Talent.CrossCut, Talent.Saturation, Talent.BlackVeil, Talent.DarkSustenance })
            Assert.True(hero.Learn(id));
        int max = hero.Stats().Life;
        var enemy = Foe(EnemyKind.Revenant, life: 5000, strength: 1);
        enemy.Effects.Apply(Status.Poison, 300, 3, nextAt: 500);
        enemy.Effects.Apply(Status.Poison, 300, 3, nextAt: 950);
        var opening = Fight(hero, enemy) with { Life = 1, Barrier = 0 };
        var first = Combat.Open(hero, opening, 3);
        Assert.Equal(max * 15 / 100, first.Healed);
        var flask = new Combat(hero, first, 3).Commit(Command.Flask)!.Next;
        Assert.Equal(first.Time, flask.Time);
        Assert.Equal(first.Healed, flask.Healed);
        Assert.Equal(first.BarrierGained, flask.BarrierGained);
        var second = new Combat(hero, flask, 3).Commit(Command.Guard)!;
        Assert.Single(second.Events, e => e.Kind == EventKind.Leech);
        Assert.Equal(max * 15 / 100, second.Next.Healed);
        Assert.Equal(max * 4 / 100, second.Next.BarrierGained);
    }

    [Theory]
    [InlineData(true, 5)]
    [InlineData(false, 5)]
    [InlineData(true, 20)]
    [InlineData(false, 20)]
    public void WildfireCannotReplaceOrRepeatDamageAlreadyDueAtTheSameTime(bool sourceFirst, int power)
    {
        var mage = Hero(CharacterClassEnum.Mage);
        mage.Tactical = true;
        Assert.True(mage.Specialize(Ascendancy.Elementalist, 4));
        mage.GuardiansDefeated = 2;
        Assert.True(mage.Train(Discipline.Thunder));
        Assert.True(mage.Train(Discipline.Wildfire));
        var source = Foe(life: 1);
        var target = Foe(life: 100);
        source.Effects.Apply(Status.Burn, 20, 3, nextAt: 500);
        target.Effects.Apply(Status.Burn, power, 2, nextAt: 500);
        var field = sourceFirst ? Fight(mage, source, target) : Fight(mage, target, source);

        var opening = Combat.Open(mage, field, 12);
        var survivor = Assert.Single(opening.Enemies, e => e.Alive);
        Assert.Equal(100 - power, survivor.Health);
        var burn = Assert.Single(survivor.Effects.Active);
        Assert.Equal(20, burn.Power);
        Assert.Equal(2, burn.Turns);
        Assert.Equal(1500, burn.NextAt);
    }

    [Fact]
    public void AGuardianLosesItsPreviousBlockEvenWhenTheHeavyActionWasInterrupted()
    {
        var hero = Hero();
        hero.Tactical = true;
        var keeper = Foe(EnemyKind.Keeper) with { Blocking = true, Marked = true };
        var state = Fight(hero, keeper) with { Life = 14, Barrier = 0, Time = 200, HeroReadiness = 0 };
        keeper.Readiness = 400000;
        var ready = Enumerable.Range(0, 100).Select(seed => Combat.Open(hero, state, seed))
            .First(b => b.OpeningEvents.Any(e => e.Kind == EventKind.Interrupted));
        Assert.False(ready.Enemies[0].Blocking);
    }
}
