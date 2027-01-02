using static BossOfTheDungeons.Tests.Battles.Arena;
using static BossOfTheDungeons.Tests.Battles.TrainingExamples;

namespace BossOfTheDungeons.Tests.Network;

public sealed class SkillImpactTests
{
    [Fact]
    public void TheRoomNamesTheCasterAndPreservesTheOwnerOfTheStrongerBurnInTheForecast()
    {
        var heroes = Enumerable.Range(0, 2).Select(_ => Veteran(CharacterClassEnum.Mage)).ToArray();
        foreach (var hero in heroes)
        {
            Assert.True(hero.Link(Support.Echo, SkillId.FireBall));
            Assert.True(hero.ActiveSet.Shape(SkillId.FireBall, Facet.Detonation));
        }
        var party = PartyBattle.Begin(heroes, new Dungeon(5, Route.Shelter, [], [Foe(life: 5000)]), 17);
        int caster = party.ActiveSeat!.Value;
        int ally = 1 - caster;
        var enemy = party.Enemies[0];
        enemy.Effects.Apply(Status.Burn, 500, 1, owner: ally);
        var cast = new PartyCommand(caster, Command.Attack(SkillId.FireBall));
        var preview = party.Preview(cast)!;
        var spent = Assert.Single(preview.Events, e => e.Event.Kind == EventKind.Discharge).Event;
        Assert.Equal(ally, Assert.Single(spent.Spent).Owner);
        Assert.Equal(caster, spent.Owner);
        Assert.Equal(500, spent.Amount);
        Assert.True(enemy.Effects.Has(Status.Burn));
        Assert.True(party.Play(cast));
        Assert.Equal(preview.Events, party.Events);
        var room = RoomBattle.Capture(party, _ => true);
        Assert.True(room.ValidFor(ally));
        var hits = room.Events.Where(e => e.Kind == EventKind.Strike).ToArray();
        Assert.Equal([0, 1], hits.Select(e => e.HitIndex));
        Assert.All(hits, e => Assert.Equal(0, e.PrimaryTarget));
        var entry = Assert.Single(room.Events, e => e.Kind == EventKind.Discharge);
        Assert.Equal(SkillId.FireBall, entry.Skill);
        Assert.Equal(caster, entry.Seat);
        Assert.False((room with { Events = [entry with { Status = Status.Poison }] }).ValidFor(ally));
        Assert.False((room with { Events = [entry with { Remaining = 2 }] }).ValidFor(ally));
        Assert.False((room with { Events = [hits[0] with { PrimaryTarget = 1 }] }).ValidFor(ally));
        Assert.False((room with { Events = [hits[1] with { HitIndex = -1 }] }).ValidFor(ally));
    }

    [Fact]
    public void TheRoomKeepsBothPassesAndTheBlastWhenLaterWoundsFillTheFrame()
    {
        var hit = new RoomEvent(0, 0, EventKind.Strike, 1, 25, null, SkillId.FireBall, false, 0)
        { PrimaryTarget = 1 };
        var reaction = hit with { Kind = EventKind.Reaction, PrimaryTarget = null, Amount = 0 };
        var blast = reaction with { Kind = EventKind.Discharge, Status = Status.Burn, Amount = 12 };
        RoomEvent[] opening = [reaction, hit, hit with { HitIndex = 1 }, blast];
        var responses = Enumerable.Range(1, 50).Select(i =>
            new RoomEvent(i, 0, EventKind.Ailment, 0, i, null, SkillId.Basic, false, 0)).ToArray();
        var shown = RoomBattle.VisibleEvents([.. opening, .. responses]);
        Assert.Equal(48, shown.Length);
        Assert.Equal(opening, shown[..4]);
        Assert.Equal(responses[^44..], shown[4..]);
    }
}
