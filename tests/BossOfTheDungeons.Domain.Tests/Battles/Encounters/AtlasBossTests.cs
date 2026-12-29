using static BossOfTheDungeons.Tests.Battles.Arena;

namespace BossOfTheDungeons.Tests.Battles;

public sealed class AtlasBossTests
{
    [Theory]
    [InlineData(EnemyKind.Smelter, Move.Cast)]
    [InlineData(EnemyKind.Gardener, Move.Bloom)]
    [InlineData(EnemyKind.Astronomer, Move.Eclipse)]
    [InlineData(EnemyKind.Namesake, Move.Oblivion)]
    public void InterruptingAHostDoesNotLeakItsSecondaryEffect(EnemyKind boss, Move move)
    {
        var hero = Hero();
        var state = Fight(hero, Foe(boss));
        state.Charge = 2;
        state.Wounds.Apply(Status.Poison, 1, 3);
        Assert.True(state.CanInterrupt(0));
        var turn = Face(hero, state, Command.Interrupt(SkillId.Basic), move);
        Assert.Equal(move, Assert.Single(turn.Events, e => e.Kind == EventKind.Interrupted).InterruptedMove);
        Assert.DoesNotContain(turn.Events, e => e.Kind is EventKind.DrainMana or EventKind.Forget
            or EventKind.EnemyStrike or EventKind.EnemyHeal);
        Assert.True(turn.Next.InterruptSpent);
        Assert.False(state.InterruptSpent);
        Assert.Equal(1, turn.Next.Enemies[0].TurnsTaken);
        Assert.Equal(3, turn.Next.Charge);
    }

    [Fact]
    public void AGuardedCastTurnsTheFireOnTheSmelterAndBellowsRewardTheFollowup()
    {
        var hero = Hero();
        var state = Fight(hero, Foe(EnemyKind.Smelter));
        var guard = Face(hero, state, Command.Guard, Move.Cast);
        Assert.True(guard.Next.Enemies[0].Effects.Has(Status.Burn));
        var attack = Command.Attack(SkillId.Basic);
        var normal = Play(hero, guard.Next, attack);
        int maximum = hero.Stats().Mana;
        hero.Keepsake = Keepsake.Bellows;
        Assert.Equal(maximum - 2, hero.Stats().Mana);
        Assert.True(Play(hero, guard.Next, attack).DamageTo(0) > normal.DamageTo(0));
        Assert.False(state.Enemies[0].Effects.Has(Status.Burn));
    }

    [Fact]
    public void EachDoseFeedsTheGardenerButTheFlaskCanCutTheSupply()
    {
        var hero = Hero();
        var foe = Foe(EnemyKind.Gardener);
        var battle = Fight(hero, foe);
        foe.Hurt(100);
        var initial = Intent.Read(foe, battle.Wounds, Move.Bloom);
        battle.Wounds.Apply(Status.Poison, 2, 3);
        var one = Intent.Read(foe, battle.Wounds, Move.Bloom);
        battle.Wounds.Apply(Status.Poison, 2, 3);
        Assert.True(one.Power > initial.Power);
        Assert.True(Intent.Read(foe, battle.Wounds, Move.Bloom).Power > one.Power);
        var hit = Command.Attack(SkillId.Basic);
        var turn = Face(hero, battle, hit, Move.Bloom);
        int lost = Assert.Single(turn.Events, e => e.Kind == EventKind.EnemyStrike).Amount;
        Assert.Equal(lost / 2, Assert.Single(turn.Events, e => e.Kind == EventKind.EnemyHeal).Amount);
        var clean = Play(hero, battle, Command.Flask).Next;
        Assert.DoesNotContain(Face(hero, clean, hit, Move.Bloom).Events, e => e.Kind == EventKind.EnemyHeal);
    }

    [Fact]
    public void GuardBlocksResourceLossAndOblivionCountsDifferentConditionsOnly()
    {
        var hero = Hero();
        var hit = Command.Attack(SkillId.Basic);
        var eclipse = Fight(hero, Foe(EnemyKind.Astronomer));
        Assert.Equal(eclipse.Mana - 3, Face(hero, eclipse, hit, Move.Eclipse).Next.Mana);
        Assert.Equal(eclipse.Mana, Face(hero, eclipse, Command.Guard, Move.Eclipse).Next.Mana);
        var foe = Foe(EnemyKind.Namesake);
        var state = Fight(hero, foe);
        state.Charge = 3;
        state.Wounds.Apply(Status.Poison, 1, 3);
        var one = Intent.Read(foe, state.Wounds, Move.Oblivion);
        state.Wounds.Apply(Status.Poison, 1, 3);
        Assert.Equal(one, Intent.Read(foe, state.Wounds, Move.Oblivion));
        state.Wounds.Apply(Status.Burn, 1, 3);
        Assert.True(Intent.Read(foe, state.Wounds, Move.Oblivion).Power > one.Power);
        Assert.Equal(0, Face(hero, state, hit, Move.Oblivion).Next.Charge);
        Assert.Equal(3, Face(hero, state, Command.Guard, Move.Oblivion).Next.Charge);
    }

    [Fact]
    public void KeepsakeCostsApplyOnlyWhileCarriedAndLensSuppressesTheKillCounter()
    {
        var hero = Hero();
        var basic = hero.Stats();
        hero.Keepsake = Keepsake.Seed;
        Assert.Equal(basic.HitBonus - 20, hero.Stats().HitBonus);
        Assert.Equal(basic.DotBonus + 55, hero.Stats().DotBonus);
        hero.Keepsake = Keepsake.Coin;
        var first = Fight(hero, Foe());
        Assert.True(first.CanEmpower(hero));
        Assert.True(first.Wounds.Has(Status.Shock));
        hero.Keepsake = Keepsake.Lens;
        var second = Fight(hero, Foe(life: 1));
        Assert.Equal(basic.Barrier + basic.Life * 30 / 100, second.Barrier);
        Assert.False(second.CanEmpower(hero));
        Assert.False(second.Wounds.Has(Status.Shock));
        second.Flasks = 1;
        second.KillsToCharge = 1;
        var last = Play(hero, second, Command.Attack(SkillId.Basic)).Next;
        Assert.Equal(1, last.Flasks);
        Assert.Equal(1, last.KillsToCharge);
        hero.Keepsake = Keepsake.None;
        Assert.Equal(basic, hero.Stats());
    }
}
