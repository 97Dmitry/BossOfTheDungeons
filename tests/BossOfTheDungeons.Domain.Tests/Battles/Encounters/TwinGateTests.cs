using static BossOfTheDungeons.Tests.Battles.Arena;
using static BossOfTheDungeons.Domain.Battles.Command;

namespace BossOfTheDungeons.Tests.Battles;

public sealed class TwinGateTests
{
    [Fact]
    public void AllFourGuardiansReturnExactlyOnceRegardlessOfScoutingOrder()
    {
        var partners = new HashSet<EnemyKind>();
        for (int seed = 0; seed < 64; seed++)
        {
            var random = new RunRandom(seed);
            var last = Dungeon.Generate(random, 24, Route.Boss);
            var first = Dungeon.Generate(random, 20, Route.Boss);
            var again = Dungeon.Generate(random, 24, Route.Boss);
            var guardians = first.Enemies.Concat(last.Enemies).ToArray();
            Assert.True(first.TwinGate && last.TwinGate);
            Assert.False(first.LeavesSeal || last.LeavesSeal);
            Assert.Equal(4, guardians.Length);
            Assert.Distinct(guardians.Select(e => e.Kind));
            Assert.Distinct(guardians.Select(e => e.Type.Legacy));
            Assert.All(guardians, e => Assert.NotNull(e.Type.Legacy));
            Assert.Equal(EnemyKind.Ringer, last.Enemies[1].Kind);
            Assert.Equal(last.Enemies.Select(e => e.Kind), again.Enemies.Select(e => e.Kind));
            partners.Add(last.Enemies[0].Kind);
        }
        Assert.Equal(3, partners.Count);
    }

    [Theory]
    [InlineData(EnemyKind.Keeper, Status.Fracture)]
    [InlineData(EnemyKind.Widow, Status.Poison)]
    [InlineData(EnemyKind.Kiln, Status.Burn)]
    [InlineData(EnemyKind.Ringer, Status.Shock)]
    public void KillingOneBeforeTheResponseImmediatelyEnhancesItsPartner(EnemyKind kind, Status inherited)
    {
        var hero = Hero();
        var partner = kind == EnemyKind.Ringer ? Foe(EnemyKind.Keeper) : Foe(EnemyKind.Ringer);
        var battle = Battle.Begin(hero, new Dungeon(24, Route.Boss, [], [Foe(kind, 1), partner])) with { HeroReadiness = Initiative.Threshold };
        var turn = Face(hero, battle, Attack(SkillId.Basic), Move.Strike, Move.Strike);
        Assert.Null(partner.Inherited);
        Assert.Empty(battle.Wounds.Active);
        Assert.Equal(inherited, turn.Next.Enemies[1].Inherited);
        Assert.Equal(inherited, Assert.Single(turn.Next.Wounds.Active).Kind);
        Assert.Equal(new BattleEvent(EventKind.Inherit, 1, Status: inherited),
            Assert.Single(turn.Events, e => e.Kind == EventKind.Inherit));

        var clean = Play(hero, turn.Next, Flask);
        var guarded = Play(hero, clean.Next, Guard);
        Assert.Empty(guarded.Next.Wounds.Active);
        Assert.Equal(inherited, guarded.Next.Enemies[1].Inherited);
    }

    [Fact]
    public void PoisonTickCanPassOnALegacyBeforeTheSurvivorStrikes()
    {
        var hero = Hero();
        var widow = Foe(EnemyKind.Widow, 1);
        widow.Effects.Apply(Status.Poison, 2, 2);
        var battle = Battle.Begin(hero, new Dungeon(20, Route.Boss, [], [Foe(EnemyKind.Keeper), widow])) with { HeroReadiness = Initiative.Threshold };
        battle.Enemies[0].Readiness = 150_000;
        var turn = Enumerable.Range(0, 100).Select(seed => Play(hero, battle, Attack(SkillId.Basic), seed))
            .First(f => f.Events.Any(e => e.ExecutedMove == Move.Fracture));
        Assert.True(turn.Next.Wounds.Has(Status.Fracture));
        Assert.True(turn.Next.Wounds.Has(Status.Poison));
        Assert.Single(turn.Events, e => e.Kind == EventKind.Inherit);
    }

    [Fact]
    public void SimultaneousDeathsLeaveNobodyToInherit()
    {
        var hero = Hero(CharacterClassEnum.Mage);
        var battle = Battle.Begin(hero, new Dungeon(20, Route.Boss, [], [Foe(EnemyKind.Keeper, 1), Foe(EnemyKind.Kiln, 1)])) with { HeroReadiness = Initiative.Threshold };
        var turn = Play(hero, battle, Attack(SkillId.FireBall));
        Assert.True(turn.Next.Won);
        Assert.Equal(2, turn.Events.Count(e => e.Kind == EventKind.Death));
        Assert.DoesNotContain(turn.Events, e => e.Kind == EventKind.Inherit);
        Assert.Empty(turn.Next.Wounds.Active);
    }
}
