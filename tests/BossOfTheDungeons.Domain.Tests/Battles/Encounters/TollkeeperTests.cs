using BossOfTheDungeons.Domain.Battles.Resolution;
using static BossOfTheDungeons.Tests.Battles.Arena;

namespace BossOfTheDungeons.Tests.Battles;

public sealed class TollkeeperTests
{
    [Fact]
    public void TheOptionalBossHasItsOwnPagesAndAStandardGuardianRescueRoll()
    {
        var room = Dungeon.Generate(new RunRandom(37), Dungeon.SecretDepth, Route.Secret);
        var enemy = Assert.Single(room.Enemies);
        Assert.Equal(EnemyKind.Tollkeeper, enemy.Kind);
        Assert.True(enemy.Boss);
        Assert.Equal(9, Initiative.Base(enemy.Kind));
        Assert.Equal(25, Grimoire.Chance(room, enemy));
        Assert.Equal([SkillId.Bloodletting, SkillId.Fetters, SkillId.Vespers], Grimoire.Pages(enemy.Kind));
        Assert.Null(MonsterLoot.For(room, enemy));
        var rolls = Enumerable.Range(0, 10_000).Select(i => Rescues.Drop(enemy.Kind, i)).ToArray();
        Assert.Equal(100, rolls.Count(item => item == Rescue.Spark));
        Assert.Equal(25, rolls.Count(item => item == Rescue.Seal));
    }

    [Theory]
    [InlineData(false, 0, 27)]
    [InlineData(true, 1, 46)]
    [InlineData(true, 5, 46)]
    public void CollectionReadsTheVictimsBleedAndCannotTakeMoreManaThanRemains(bool bleeding, int mana, int power)
    {
        var hero = Hero();
        var state = Fight(hero, Foe(EnemyKind.Tollkeeper, strength: 20));
        if (bleeding) state.Wounds.Apply(Status.Bleed, 2, 3);
        state.Mana = mana;
        var intent = Intent.Read(state.Enemies[0], state.Wounds, Move.Collect);
        Assert.Equal("Взыскание", intent.Name);
        Assert.Equal(DamageType.ChaosDamage, intent.Type);
        Assert.Equal(power, intent.Power);
        var resolver = new TurnResolver(hero, hero.Stats(), state, new Dice(0));
        var action = new EnemyAction(Move.Collect);
        var preview = resolver.ProjectEnemyAction(0, action);
        Assert.Equal(mana, state.Mana);
        Assert.Equal(Math.Max(0, mana - 2), preview.Mana);
        resolver.EnemyTurn(0, action);
        Assert.Equal((preview.Life, preview.Mana), (state.Life, state.Mana));
        Assert.Equal(mana - state.Mana, resolver.Events.Where(e => e.Kind == EventKind.DrainMana).Sum(e => e.Amount));
        Assert.False(state.Enemies[0].Effects.Has(Status.Shock));
    }

    [Fact]
    public void GuardAndInterruptionProvideDifferentCountersToCollection()
    {
        var hero = Hero();
        var start = Fight(hero, Foe(EnemyKind.Tollkeeper));
        var defended = Face(hero, start, Command.Guard, Move.Collect);
        Assert.Equal(Status.Shock, Assert.Single(defended.Events, e => e.Kind == EventKind.Afflicted).Status);
        Assert.DoesNotContain(defended.Events, e => e.Kind == EventKind.DrainMana);
        var interrupted = Face(hero, start, Command.Interrupt(SkillId.Basic), Move.Collect);
        Assert.Equal(Move.Collect, Assert.Single(interrupted.Events, e => e.Kind == EventKind.Interrupted).InterruptedMove);
        Assert.DoesNotContain(interrupted.Events, e => e.Kind is EventKind.EnemyStrike or EventKind.DrainMana or EventKind.Afflicted);
        Assert.True(interrupted.Next.InterruptSpent);
        Assert.Empty(start.Enemies[0].Effects.Active);
    }

    [Fact]
    public void OnlyTheGuardingVictimShocksTheSharedBossAndHalfLifeChangesTheMoveSetOnce()
    {
        var room = new Dungeon(Dungeon.SecretDepth, Route.Secret, [], [Foe(EnemyKind.Tollkeeper)]);
        var party = PartyBattle.Begin([Hero(), Hero()], room, 37);
        var boss = party.Enemies[0];
        var other = party.Members[0];
        var spectator = (other.Life, other.Mana);
        var target = party.Members[1];
        target.Guarded = true;
        target.Mana = 4;
        boss.Energy = Enemy.MaxEnergy;
        boss.Health = boss.MaxHealth / 2;
        Assert.Contains(Move.Block, boss.Pattern);
        Assert.Contains(party.Options(0), o => o.Action is { Kind: Move.Collect, Victim: 1 });
        Assert.Empty(boss.Effects.Active);
        var resolver = party.Resolver(1);
        resolver.EnemyTurn(0, new(Move.Collect) { Victim = 1 });
        var shock = Assert.Single(boss.Effects.Active);
        Assert.Equal(Status.Shock, shock.Kind);
        Assert.Equal(3, shock.Turns);
        Assert.Equal(1, shock.Owner);
        Assert.Equal(4, target.Mana);
        Assert.Equal(spectator, (other.Life, other.Mana));
        Assert.Equal(2, boss.Phase);
        Assert.Contains(Move.Shock, boss.Pattern);
        Assert.DoesNotContain(Move.Block, boss.Pattern);
        boss.Health = 1;
        resolver.EnemyTurn(0, new(Move.Strike));
        Assert.Equal(2, boss.Phase);
        Assert.Single(resolver.Events, e => e.Kind == EventKind.Enrage);
    }
}
