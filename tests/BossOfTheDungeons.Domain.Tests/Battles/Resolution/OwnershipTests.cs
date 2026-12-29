using static BossOfTheDungeons.Tests.Battles.Arena;
using static BossOfTheDungeons.Domain.Battles.Status;
using BossOfTheDungeons.Domain.Battles.Resolution;

namespace BossOfTheDungeons.Tests.Battles;

public sealed class OwnershipTests
{
    [Theory]
    [InlineData(Burn)]
    [InlineData(Bleed)]
    public void TheCurrentWoundBelongsToTheLastEquallyStrongApplication(Status kind)
    {
        int id = 0;
        var effects = new Effects { NextId = () => ++id };
        Assert.True(effects.Apply(kind, 10, 3, owner: 0));
        Assert.False(effects.Apply(kind, 9, 4, owner: 1));
        Assert.Equal(0, Assert.Single(effects.Active).Owner);
        effects.Time = 100;
        Assert.True(effects.Apply(kind, 10, 3, owner: 1));
        var active = Assert.Single(effects.Active);
        Assert.Equal(1, active.Owner);
        Assert.Equal(2, active.Id);
        Assert.Equal(Initiative.Tick, active.NextAt);
        var copy = effects.Copy();
        Assert.Null(copy.NextId);
        Assert.Equal(active, Assert.Single(copy.Active));
        Assert.True(copy.Apply(kind, 12, 3, owner: 2));
        Assert.Equal(2, id);
        Assert.Equal(active, Assert.Single(effects.Active));
    }

    private static PartyBattle Begin(Enemy[] enemies, Action<Character>? prepare = null, int seats = 2)
    {
        var heroes = Enumerable.Range(0, seats).Select(_ =>
        {
            var hero = Character.Create("Дозор", CharacterClassEnum.Mage);
            hero.GainExperience(10000);
            prepare?.Invoke(hero);
            return hero;
        }).ToArray();
        return PartyBattle.Begin(heroes, new Dungeon(5, Route.Shelter, [], enemies), 17, scaleLife: false);
    }

    private static void AlmostCharged(PartyBattle party)
    {
        foreach (var member in party.Members)
        {
            member.Flasks = 1;
            member.KillsToCharge = 1;
        }
    }

    [Fact]
    public void TheSixDosesAreSharedByFourCastersAndTiesRemoveTheOldest()
    {
        var party = Begin([Foe()], seats: 4);
        var effects = party.Enemies[0].Effects;
        for (int i = 0; i < Effects.PoisonCap; i++) Assert.True(effects.Apply(Poison, 5, 3, owner: i % 4));
        Assert.False(effects.Apply(Poison, 3, 3, owner: 2));
        Assert.True(effects.Apply(Poison, 5, 3, owner: 3));
        Assert.Equal([1, 2, 3, 0, 1, 3], effects.Active.Select(e => e.Owner));
        Assert.Equal([2, 3, 4, 5, 6, 7], effects.Active.Select(e => e.Id));
    }

    [Fact]
    public void TheKillingDoseWinsEvenWhenItsOwnerIsNotFirstAndAnotherDoseWouldKill()
    {
        var party = Begin([Foe(life: 10), Foe(life: 10)], seats: 3);
        AlmostCharged(party);
        void Apply(int target, int caster, int power) =>
            party.Enemies[target].Effects.Apply(Poison, power, 2, nextAt: party.Time, owner: caster);
        Apply(1, 2, 4);
        Apply(1, 1, 8);
        Apply(0, 0, 11);
        Apply(1, 0, 40);
        TurnResolver.TickPartyEnemies(party);
        var damage = party.Events.Select(p => p.Event).Where(e => e.Kind == EventKind.Ailment);
        Assert.Equal([(1, 2, 4), (1, 1, 6), (0, 0, 10)], damage.Select(e => (e.Subject, e.Owner!.Value, e.Amount)));
        var deaths = party.Events.Where(p => p.Event.Kind == EventKind.Death);
        Assert.Equal([(1, 1), (0, 0)], deaths.Select(p => (p.Event.Subject, p.Seat)));
        Assert.Equal([2, 2, 1], party.Members.Select(m => m.Flasks));
        Assert.True(party.Won);
    }

    [Fact]
    public void PoisonSurvivesItsCasterWithoutHealingOrRechargingTheDead()
    {
        var party = Begin([Foe(life: 20)], hero =>
        {
            foreach (var talent in Talents.ShortestPath(Talent.DarkSustenance, hero.Learned))
                Assert.True(hero.Learn(talent));
        });
        AlmostCharged(party);
        var fallen = party.Members[1];
        fallen.Life = 0;
        var target = party.Enemies[0];
        target.Effects.Apply(Poison, 10, 2, nextAt: party.Time, owner: 1);
        TurnResolver.TickPartyEnemies(party);
        Assert.Equal(10, target.Health);
        Assert.Equal(1, Assert.Single(target.Effects.Active).Turns);
        Assert.Equal(0, fallen.Life);
        foreach (var member in party.Members) member.Time += Initiative.Tick;
        target.Effects.Time = party.Time;
        TurnResolver.TickPartyEnemies(party);
        Assert.True(party.Won);
        Assert.Equal(1, Assert.Single(party.Events, p => p.Event.Kind == EventKind.Death).Event.Owner);
        Assert.Equal(0, fallen.Life);
        Assert.DoesNotContain(party.Events, p => p.Event.Kind is EventKind.Leech or EventKind.Recharge);
        Assert.All(party.Members, m => Assert.Equal(1, m.KillsToCharge));
    }

    [Fact]
    public void SimultaneousPoisonCanEliminateBothSidesAndStillCountsAsDefeat()
    {
        var party = Begin([Foe(life: 10)]);
        int due = party.Time + 1;
        party.Enemies[0].Effects.Apply(Poison, 50, 1, nextAt: due, owner: 1);
        foreach (var member in party.Members)
        {
            member.Barrier = 0;
            member.Life = 1;
            member.Wounds.Apply(Poison, 50, 1, nextAt: due);
        }
        for (int i = 0; i < 2 && !party.Over; i++)
            Assert.True(party.Play(new(party.ActiveSeat!.Value, Command.Guard)));
        Assert.Equal(due, party.Time);
        Assert.True(party.Over);
        Assert.False(party.Won);
        Assert.All(party.Members, m => Assert.Equal(0, m.Life));
        Assert.Equal(0, party.Enemies[0].Health);
        Assert.Single(party.Events, p => p.Event.Kind == EventKind.Death);
    }

    [Fact]
    public void PyreCreditsTheBurnOwnerOnceAndTheOriginalKillStaysWithTheAttacker()
    {
        var party = Begin([Foe(life: 1000), Foe(life: 100)], hero =>
        {
            foreach (var talent in Talents.ShortestPath(Talent.Pyre, hero.Learned)) Assert.True(hero.Learn(talent));
        });
        AlmostCharged(party);
        int actor = party.ActiveSeat!.Value;
        int mage = 1 - actor;
        party.Enemies[0].Health = 1;
        party.Enemies[0].Effects.Apply(Burn, 3, 3, explosive: true, owner: mage);
        var command = new PartyCommand(actor, Command.Attack(SkillId.Basic));
        var preview = party.Preview(command)!;
        Assert.True(preview.Next.Won);
        Assert.True(party.Play(command));
        Assert.Equal(preview.Events, party.Events);
        Assert.Equal(mage, Assert.Single(party.Events, p => p.Event.Kind == EventKind.Explosion).Event.Owner);
        Assert.Equal([actor, mage], party.Events.Where(e => e.Event.Kind == EventKind.Death).Select(e => e.Seat));
        Assert.All(party.Members, m => Assert.Equal(2, m.Flasks));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void OutbreakTransfersForeignPoisonWithoutChangingItsAuthorOrRepayingATick(bool periodic)
    {
        var party = Begin([Foe(life: 1), Foe()], hero =>
        {
            foreach (var talent in Talents.ShortestPath(Talent.Outbreak, hero.Learned)) Assert.True(hero.Learn(talent));
        }, seats: 3);
        int actor = party.ActiveSeat!.Value;
        int caster = (actor + 1) % 3;
        var origin = party.Enemies[0].Effects;
        if (periodic) origin.Apply(Bleed, 5, 1, nextAt: party.Time, owner: actor);
        origin.Apply(Poison, 10, 3, nextAt: party.Time + (periodic ? 0 : 500), owner: caster);
        var original = origin.Active[^1];
        if (periodic) TurnResolver.TickPartyEnemies(party);
        else Assert.True(party.Play(new(actor, Command.Attack(SkillId.Basic))));
        var target = party.Enemies[1];
        Assert.Equal(target.MaxHealth, target.Health);
        var copy = Assert.Single(target.Effects.Active);
        Assert.Equal(caster, copy.Owner);
        Assert.Equal(periodic ? 2 : 3, copy.Turns);
        Assert.Equal(original.NextAt + (periodic ? Initiative.Tick : 0), copy.NextAt);
        Assert.True(copy.Id > original.Id);
        Assert.Equal(caster, Assert.Single(party.Events, p => p.Event.Kind == EventKind.Afflicted).Event.Owner);
    }

    [Theory]
    [InlineData(SkillId.DistillVenom, 2)]
    [InlineData(SkillId.EmberWard, 1)]
    [InlineData(SkillId.Harvest, 4)]
    public void PreviewNamesTheSpentDosesAndHarvestCreditsOnlyItsCaster(SkillId id, int count)
    {
        var party = Begin([Foe(life: 5000)], hero =>
        {
            hero.Study(id);
            Assert.True(hero.SetSkill(2, id));
        });
        AlmostCharged(party);
        int actor = party.ActiveSeat!.Value;
        int ally = 1 - actor;
        var target = party.Enemies[0];
        target.Effects.Apply(Poison, 40, 2, owner: actor);
        target.Effects.Apply(Poison, 3000, 2, owner: ally);
        target.Effects.Apply(Poison, 20, 2, owner: ally);
        target.Effects.Apply(Burn, 20, 1, owner: ally);
        var command = new PartyCommand(actor, Command.Attack(id));
        var preview = party.Preview(command)!;
        Assert.Equal(4, target.Effects.Active.Count);
        var spent = Assert.Single(preview.Events, p => p.Event.Spent.Count > 0).Event;
        Assert.Equal(count, spent.Spent.Count);
        Assert.Equal(actor, spent.Owner);
        int[] expected = id switch
        {
            SkillId.DistillVenom => [3, 1],
            SkillId.EmberWard => [4],
            _ => [1, 2, 3, 4]
        };
        Assert.Equal(expected, spent.Spent.Select(e => e.Id));
        Assert.Equal(expected.Select(i => target.Effects.Active[i - 1]), spent.Spent);
        Assert.True(party.Play(command));
        Assert.Equal(preview.Events, party.Events.Take(preview.Events.Count));
        Assert.Equal(4 - count, target.Effects.Active.Count);
        if (id != SkillId.Harvest) return;
        Assert.Equal(actor, Assert.Single(party.Events, p => p.Event.Kind == EventKind.Death).Event.Owner);
        Assert.Equal(2, party.Members[actor].Flasks);
        Assert.Equal(1, party.Members[ally].Flasks);
        Assert.Single(party.Events, p => p.Event.Kind == EventKind.Harvest);
    }
    [Fact]
    public void OnKillRetargetsAfterProvokerDiesAndBothHitsBelongToTheActingHero()
    {
        var party = Begin([Foe(life: 1), Foe(life: 5000)], hero =>
            Assert.True(hero.Link(Support.OnKill, SkillId.FireBall)));
        int seat = party.ActiveSeat!.Value;
        party.Members[seat].Provoker = 0;
        var command = new PartyCommand(seat, Command.Attack(SkillId.Basic));
        var preview = party.Preview(command)!;
        Assert.Equal(1, Assert.Single(preview.Events, p => p.Event.Kind == EventKind.Reaction).Event.Subject);
        Assert.All(preview.Events.Where(p => p.Event.Kind is EventKind.Strike or EventKind.Afflicted or EventKind.Death),
            p => Assert.Equal(seat, p.Event.Owner));
        Assert.True(party.Play(command));
        Assert.Equal(preview.Events, party.Events.Take(preview.Events.Count));
        Assert.Equal(seat, Assert.Single(party.Enemies[1].Effects.Active, e => e.Kind == Burn).Owner);
        Assert.Null(party.Members[seat].Provoker);
    }

    [Fact]
    public void MirroredPoisonBelongsToTheDrinkerAndPreviewsDoNotAdvanceTheCounter()
    {
        var party = Begin([Foe(), Foe()], hero => Assert.True(hero.Infuse(Infusion.Mirror, 8)));
        int seat = party.ActiveSeat!.Value;
        party.Members[seat].Wounds.Apply(Poison, 10, 3);
        var command = new PartyCommand(seat, Command.Flask);
        var forecast = party.Preview(command)!;
        var again = party.Preview(command)!;
        Assert.All(party.Enemies, enemy => Assert.Empty(enemy.Effects.Active));
        Assert.True(party.Play(command));
        Assert.Equal(forecast.Events, party.Events);
        for (int i = 0; i < party.Enemies.Count; i++)
        {
            var dose = Assert.Single(party.Enemies[i].Effects.Active);
            Assert.Equal(seat, dose.Owner);
            Assert.Equal(i + 1, dose.Id);
            Assert.Equal(dose, Assert.Single(forecast.Next.Enemies[i].Effects.Active));
            Assert.Equal(dose, Assert.Single(again.Next.Enemies[i].Effects.Active));
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void PurifierChecksTheLastInstantOfShockAndAFixedBarrierPaysOncePerTarget(bool stunned)
    {
        var party = Begin([Foe() with { Catalyst = Catalyst.Purifier }, Foe()], hero =>
        {
            foreach (var talent in Talents.ShortestPath(Talent.BlackVeil, hero.Learned)) Assert.True(hero.Learn(talent));
        });
        foreach (var member in party.Members) member.Barrier = 0;
        var bearer = party.Enemies[0];
        if (stunned) bearer.Effects.Apply(Shock, 0, 1, nextAt: party.Time, owner: 0);
        var target = party.Enemies[1];
        for (int i = 0; i < 3; i++)
            target.Effects.Apply(Poison, 10, 2, nextAt: party.Time, owner: 1);
        TurnResolver.TickPartyEnemies(party);
        Assert.Equal(0, party.Members[0].Barrier);
        Assert.Equal(party.Heroes[1].Stats().Life * 4 / 100, party.Members[1].Barrier);
        Assert.Single(party.Events, p => p.Event.Kind == EventKind.Barrier);
        Assert.Equal(470, target.Health);
        Assert.False(bearer.Effects.Has(Shock));
        Assert.Equal(stunned ? 3 : 0, target.Effects.Active.Count);
        Assert.Equal(!stunned, party.Events.Any(p => p.Event.Kind == EventKind.Purge));
    }

    [Fact]
    public void ADeadCasterGetsNoHealingWhenPoisonAndBothDeathsShareATimestamp()
    {
        var party = Begin([Foe(life: 10)], hero =>
        {
            foreach (var talent in Talents.ShortestPath(Talent.DarkSustenance, hero.Learned))
                Assert.True(hero.Learn(talent));
        });
        AlmostCharged(party);
        int target = 1 - party.ActiveSeat!.Value;
        int due = party.Time + 1;
        var member = party.Members[target];
        member.Barrier = 0;
        member.Life = 1;
        member.Wounds.Apply(Poison, 100, 1, nextAt: due);
        party.Enemies[0].Effects.Apply(Poison, 100, 1, nextAt: due, owner: target);
        for (int i = 0; i < 2 && !party.Over; i++)
            Assert.True(party.Play(new(party.ActiveSeat!.Value, Command.Guard)));
        Assert.True(party.Won);
        Assert.Equal(0, member.Life);
        Assert.Equal(1, member.Flasks);
        Assert.Equal(1, member.KillsToCharge);
        Assert.Equal(0, member.HeroReadiness);
        Assert.Equal(target, Assert.Single(party.Events, e => e.Event.Kind == EventKind.Death).Event.Owner);
        Assert.DoesNotContain(party.Events, e => e.Event.Kind is EventKind.Leech or EventKind.Recharge);
    }

    [Fact]
    public void SuccessivePyresCanPassTheKillingBlowBetweenThreeDifferentHeroes()
    {
        var party = Begin([Foe(life: 1000), Foe(life: 600), Foe(life: 250)], hero =>
        {
            foreach (var talent in Talents.ShortestPath(Talent.Pyre, hero.Learned)) Assert.True(hero.Learn(talent));
        }, seats: 3);
        AlmostCharged(party);
        int actor = party.ActiveSeat!.Value;
        int first = (actor + 1) % 3, second = (actor + 2) % 3;
        party.Enemies[0].Health = 1;
        party.Enemies[0].Effects.Apply(Burn, 1, 3, explosive: true, owner: first);
        party.Enemies[1].Health = 100;
        party.Enemies[1].Effects.Apply(Burn, 1, 3, explosive: true, owner: second);
        var command = new PartyCommand(actor, Command.Attack(SkillId.Basic));
        var preview = party.Preview(command)!;
        Assert.True(party.Play(command));
        Assert.True(party.Won);
        Assert.Equal(preview.Events, party.Events);
        Assert.Equal([actor, first, second], party.Events.Where(e => e.Event.Kind == EventKind.Death).Select(e => e.Seat));
        Assert.Equal([100, 160, 90], party.Events.Where(e => e.Event.Kind == EventKind.Explosion).Select(e => e.Event.Amount));
        Assert.All(party.Members, m => Assert.Equal(2, m.Flasks));
    }
}
