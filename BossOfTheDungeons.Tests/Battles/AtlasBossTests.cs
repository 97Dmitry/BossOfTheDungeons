using static BossOfTheDungeons.Tests.Battles.Arena;

namespace BossOfTheDungeons.Tests.Battles;

public sealed class AtlasBossTests
{
    [Theory]
    [InlineData(EnemyKind.Smelter, 1, Move.Cast)]
    [InlineData(EnemyKind.Gardener, 2, Move.Bloom)]
    [InlineData(EnemyKind.Astronomer, 1, Move.Eclipse)]
    [InlineData(EnemyKind.Namesake, 2, Move.Oblivion)]
    public void InterruptingAHostDoesNotLeakItsSecondaryEffect(EnemyKind boss, int step, Move move)
    {
        var hero = Hero();
        var state = Fight(hero, Foe(boss, step: step));
        state.Charge = 2;
        state.Wounds.Apply(Status.Poison, 1, 3);
        Assert.True(state.CanInterrupt(0));
        var turn = Play(hero, state, Command.Interrupt(SkillId.Basic));
        Assert.Equal(move, Assert.Single(turn.Events, e => e.Kind == EventKind.Interrupted).InterruptedMove);
        Assert.DoesNotContain(turn.Events, e => e.Kind is EventKind.DrainMana or EventKind.Forget
            or EventKind.EnemyStrike or EventKind.EnemyHeal);
        Assert.True(turn.Next.InterruptSpent);
        Assert.False(state.InterruptSpent);
        Assert.Equal(step + 1, turn.Next.Enemies[0].Step);
        Assert.Equal(3, turn.Next.Charge);
    }

    [Fact]
    public void AGuardedCastTurnsTheFireOnTheSmelterAndBellowsRewardTheFollowup()
    {
        var hero = Hero();
        var state = Fight(hero, Foe(EnemyKind.Smelter, step: 1));
        var guard = Play(hero, state, Command.Guard);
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
        var foe = Foe(EnemyKind.Gardener, step: 2);
        var battle = Fight(hero, foe);
        foe.Hurt(100);
        var initial = Intent.Read(foe, battle.Wounds);
        battle.Wounds.Apply(Status.Poison, 2, 3);
        var one = Intent.Read(foe, battle.Wounds);
        battle.Wounds.Apply(Status.Poison, 2, 3);
        Assert.True(one.Power > initial.Power);
        Assert.True(Intent.Read(foe, battle.Wounds).Power > one.Power);
        var hit = Command.Attack(SkillId.Basic);
        var turn = Play(hero, battle, hit);
        int lost = Assert.Single(turn.Events, e => e.Kind == EventKind.EnemyStrike).Amount;
        Assert.Equal(lost / 2, Assert.Single(turn.Events, e => e.Kind == EventKind.EnemyHeal).Amount);
        var clean = Play(hero, battle, Command.Flask).Next;
        Assert.DoesNotContain(Play(hero, clean, hit).Events, e => e.Kind == EventKind.EnemyHeal);
    }

    [Fact]
    public void GuardBlocksResourceLossAndOblivionCountsDifferentConditionsOnly()
    {
        var hero = Hero();
        var hit = Command.Attack(SkillId.Basic);
        var eclipse = Fight(hero, Foe(EnemyKind.Astronomer, step: 1));
        Assert.Equal(eclipse.Mana - 3, Play(hero, eclipse, hit).Next.Mana);
        Assert.Equal(eclipse.Mana, Play(hero, eclipse, Command.Guard).Next.Mana);
        var foe = Foe(EnemyKind.Namesake, step: 2);
        var state = Fight(hero, foe);
        state.Charge = 3;
        state.Wounds.Apply(Status.Poison, 1, 3);
        var one = Intent.Read(foe, state.Wounds);
        state.Wounds.Apply(Status.Poison, 1, 3);
        Assert.Equal(one, Intent.Read(foe, state.Wounds));
        state.Wounds.Apply(Status.Burn, 1, 3);
        Assert.True(Intent.Read(foe, state.Wounds).Power > one.Power);
        Assert.Equal(0, Play(hero, state, hit).Next.Charge);
        Assert.Equal(3, Play(hero, state, Command.Guard).Next.Charge);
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
