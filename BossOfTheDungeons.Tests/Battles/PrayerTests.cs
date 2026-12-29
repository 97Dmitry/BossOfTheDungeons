using static BossOfTheDungeons.Tests.Battles.Arena;

namespace BossOfTheDungeons.Tests.Battles;

public sealed class PrayerTests
{
    private static PartyBattle Start(Prayer prayer)
    {
        var heroes = new[] { "Ива", "Лис" }.Select(name => Character.Create(name, CharacterClassEnum.Warrior)).ToArray();
        return PartyBattle.Begin(heroes, new Dungeon(5, Route.Shelter, [], [Foe(EnemyKind.Bear, strength: 1)]),
            37, prayer: prayer, prayerPayer: 0);
    }

    [Fact]
    public void ProtectionTriggersOnceBetweenTwoHitsEvenWhenThePayerFell()
    {
        var party = Start(Prayer.Protection);
        var payer = party.Members[0];
        var target = party.Members[1];
        party.Resolver(0).HurtHero(10000, EventKind.EnemyStrike);
        Assert.Equal(0, payer.Life);
        Assert.False(party.PrayerTriggered);
        target.Life = 26;
        target.Barrier = 0;
        var hit = party.Resolver(1);
        hit.HurtHero(1, EventKind.EnemyStrike);
        Assert.Equal(25, target.Life);
        Assert.Equal(20, target.Barrier);
        Assert.All(party.Members, m => Assert.True(m.PrayerTriggered));
        var entry = Assert.Single(hit.Events, e => e.Kind == EventKind.Prayer);
        Assert.Equal((1, 20, Prayer.Protection), (entry.Owner, entry.Amount, entry.Prayer));
        hit.HurtHero(20, EventKind.EnemyStrike);
        Assert.Equal(25, target.Life);
        target.Life = 26;
        hit.HurtHero(1, EventKind.EnemyStrike);
        Assert.Equal(0, target.Barrier);
    }

    [Fact]
    public void TheBarrierUsesTheRecipientsRemainingBudgetAndNeverTriggersFromWounds()
    {
        var party = Start(Prayer.Protection);
        var hero = party.Members[0];
        hero.Life = 26;
        hero.Barrier = 0;
        party.Resolver(0).HurtHero(1, EventKind.WoundDamage);
        party.Resolver(0).HurtHero(1, EventKind.EnemyStrike);
        Assert.False(party.PrayerTriggered);
        var other = party.Members[1];
        other.Life = 26;
        other.Barrier = 0;
        other.BarrierGained = 17;
        var simulation = party.Resolver(1).ProjectEnemyAction(0, new EnemyAction(Move.Strike));
        Assert.False(party.PrayerTriggered);
        Assert.NotSame(other, simulation);
        party.Resolver(1).HurtHero(2, EventKind.EnemyStrike);
        Assert.Equal(3, other.Barrier);
        Assert.Equal(20, other.BarrierGained);
        Assert.Equal(0, hero.Barrier);
    }

    [Fact]
    public void CleansingWaitsForThreeKindsAndRemovesAllDosesButNotShock()
    {
        var party = Start(Prayer.Cleansing);
        var member = party.Members[0];
        var wounds = member.Wounds;
        wounds.Apply(Status.Shock, 0, 3);
        wounds.Apply(Status.Poison, 3, 3);
        wounds.Apply(Status.Poison, 4, 3);
        var actor = party.Resolver(0);
        actor.EnemyTurn(0, new EnemyAction(Move.Bleed));
        Assert.False(party.PrayerTriggered);
        Assert.True(wounds.Has(Status.Bleed));
        int life = member.Life;
        actor.EnemyTurn(0, new EnemyAction(Move.Burn));
        Assert.True(member.Life < life);
        Assert.Equal(Status.Shock, Assert.Single(wounds.Active).Kind);
        Assert.Equal(4, Assert.Single(actor.Events, e => e.Kind == EventKind.Prayer).Amount);
        Assert.True(party.Members[1].PrayerTriggered);
        wounds.Apply(Status.Bleed, 3, 2);
        wounds.Apply(Status.Poison, 4, 2);
        actor.EnemyTurn(0, new EnemyAction(Move.Burn));
        Assert.True(wounds.Has(Status.Burn));
    }
}
