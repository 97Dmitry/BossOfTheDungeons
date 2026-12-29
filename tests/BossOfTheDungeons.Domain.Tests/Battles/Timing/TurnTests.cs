using static BossOfTheDungeons.Tests.Battles.Arena;
using static BossOfTheDungeons.Domain.Battles.Command;

namespace BossOfTheDungeons.Tests.Battles;

public sealed class TurnTests
{
    [Fact]
    public void PreviewIsPureAndMatchesTheFirstEventsOfACommit()
    {
        var run = Campaign.Start("Тень", CharacterClassEnum.Shadow, -18);
        Assert.True(run.Play(new Decision.Enter(Route.Altar)));
        var battle = run.Battle!;
        var enemy = battle.Enemies[0];
        var combat = new Combat(run.Hero, battle, run.Seed);
        var command = Attack(SkillId.DoubleStrike);
        var first = combat.Preview(command)!;
        combat.Preview(Guard);
        combat.Preview(Attack(SkillId.Basic));
        Assert.Single(run.History);
        Assert.Equal(enemy.MaxHealth, enemy.Health);
        Assert.Empty(enemy.Effects.Active);
        Assert.True(battle.HeroReadiness >= Initiative.Threshold);
        Assert.True(run.Play(new Decision.Act(command)));
        var actual = run.LastTurn!;
        Assert.NotSame(first.Next, actual.Next);
        Assert.Equal(first.Events, actual.Events.Take(first.Events.Count));
        var committed = combat.Commit(command)!;
        Assert.Equal(committed.Events, actual.Events);
        Assert.Equal(committed.Next.Life, actual.Next.Life);
        Assert.Equal(committed.Next.Mana, actual.Next.Mana);
        Assert.Equal(committed.Next.Enemies[0].Health, actual.Next.Enemies[0].Health);
        Assert.Equal(committed.Next.Enemies[0].Effects.Active, actual.Next.Enemies[0].Effects.Active);
    }

    [Fact]
    public void GuardPreventsNewAilmentsButExistingWoundsStillTick()
    {
        var hero = Hero();
        var enemy = Foe(EnemyKind.Viper);
        var battle = Fight(hero, enemy);
        battle.Mana = 0;
        battle.Wounds.Apply(Status.Bleed, 5, 2);
        var turn = Face(hero, battle, Guard, Move.Poison);
        int expected = Intent.Read(enemy, battle.Wounds, Move.Poison).Damage(hero.Stats().Defense, battle.Wounds, true);
        Assert.Equal(battle.Life - expected - 5, turn.Next.Life);
        Assert.Equal(hero.ManaGain, turn.Next.Mana);
        Assert.Equal(new Effect(Status.Bleed, 5, 1) { NextAt = 2 * Initiative.Tick }, Assert.Single(turn.Next.Wounds.Active));
        Assert.Null(new Combat(hero, turn.Next, 17).Preview(Guard));
    }

    [Fact]
    public void FlaskCleansesForFreeButCannotBypassDroughtOrRepeat()
    {
        var hero = Hero();
        var battle = Fight(hero, Foe());
        battle.Life = 10;
        battle.Wounds.Apply(Status.Poison, 5, 3);
        var next = Play(hero, battle, Flask).Next;
        Assert.Equal(50, next.Life);
        Assert.Equal(1, next.Round);
        Assert.Equal(0, next.Enemies[0].TurnsTaken);
        Assert.Empty(next.Wounds.Active);
        Assert.Equal(Character.MaxFlasks - 1, next.Flasks);
        Assert.Null(new Combat(hero, next, 1).Preview(Flask));
        var drought = battle with { Room = battle.Room with { Hazards = [Hazard.Drought] } };
        Assert.Null(new Combat(hero, drought, 1).Preview(Flask));
        Assert.False(Play(hero, next, Guard).Next.Drank);
    }

    [Fact]
    public void AreaStrikeRemovesAdjacentVictimsBeforeTheyCanRespond()
    {
        var hero = Hero();
        var battle = Fight(hero, Foe(life: 1), Foe(life: 1), Foe(life: 1));
        battle.Wounds.Apply(Status.Poison, 1000, 1);
        var turn = Play(hero, battle, Attack(SkillId.Sunder));
        Assert.True(turn.Next.Won);
        Assert.Equal(new[] { 0, 1, 2 }, turn.Events.Where(e => e.Kind == EventKind.Death).Select(e => e.Subject));
        Assert.Equal(battle.Life, turn.Next.Life);
        Assert.DoesNotContain(turn.Events, e => e.Kind is EventKind.EnemyStrike or EventKind.WoundDamage);
    }

    [Fact]
    public void BellChainsDeathsAndRechargesExactlyOnce()
    {
        var hero = Hero();
        Wear(hero, Relic.Bell);
        var battle = Fight(hero, Foe(life: 50) with { Health = 1 },
            Foe(life: 80) with { Health = 10 }, Foe(life: 25));
        battle.Flasks = 0;
        var turn = Play(hero, battle, Attack(SkillId.Basic));
        Assert.True(turn.Next.Won);
        Assert.Equal(new[] { 0, 1, 2 }, turn.Events.Where(e => e.Kind == EventKind.Death).Select(e => e.Subject));
        Assert.Single(turn.Events, e => e.Kind == EventKind.Recharge);
        Assert.Equal(1, turn.Next.Flasks);
        Assert.Equal(3, turn.Next.KillsToCharge);
        Assert.Equal(25, turn.DamageTo(2));
    }

    [Fact]
    public void PoisonKillsBeforeTheLivingEnemiesAnswer()
    {
        var hero = Hero();
        var doomed = Foe(life: 10, strength: 500) with { Readiness = 150_000 };
        doomed.Effects.Apply(Status.Poison, 10, 1);
        var turn = Play(hero, Fight(hero, doomed, Foe(EnemyKind.Viper)), Guard);
        Assert.False(turn.Next.Enemies[0].Alive);
        Assert.Equal(1, Assert.Single(turn.Events, e => e.Kind == EventKind.EnemyStrike).Subject);
    }

    [Fact]
    public void InvalidActionsCannotSpendManaOrSkipAnEnemyTurn()
    {
        var hero = Hero();
        var battle = Fight(hero, Foe(), Foe() with { Health = 0 });
        battle.Mana = 0;
        var combat = new Combat(hero, battle, 1);
        Command[] invalid = [Attack(SkillId.Sunder), Attack(SkillId.Basic, 1), Attack(SkillId.Basic, -1),
            Attack(SkillId.Storm), new((ActionKind)42), new(ActionKind.Guard, SkillId.FireBall), Flask];
        Assert.All(invalid, command => Assert.Null(combat.Preview(command)));
        Assert.Equal(0, battle.Mana);
        Assert.Equal(1, battle.Round);
        Assert.Equal(0, battle.Enemies[0].TurnsTaken);
    }

    [Fact]
    public void LastRoundCanBeWonAndCannotBeExtendedByAFlask()
    {
        var hero = Hero();
        var battle = Fight(hero, Foe(life: 1));
        battle.Round = Battle.RoundLimit;
        battle.TicksFinished = Battle.RoundLimit - 1;
        battle.Time = Battle.RoundLimit * Initiative.Tick - 1;
        battle.Life = 50;
        var last = Play(hero, battle, Flask).Next;
        Assert.True(Play(hero, last, Attack(SkillId.Basic)).Next.Won);
        var loss = Play(hero, last, Guard);
        Assert.Equal(0, loss.Next.Life);
        Assert.Equal(EventKind.Collapse, loss.Events[^1].Kind);
        Assert.Null(new Combat(hero, loss.Next, 1).Preview(Flask));
    }
}
