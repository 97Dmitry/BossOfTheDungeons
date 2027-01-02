using BossOfTheDungeons.Desktop.Audio;
using BossOfTheDungeons.Desktop.Play;
using BossOfTheDungeons.Desktop.Rendering;
using BossOfTheDungeons.Desktop.Rendering.Ranged;
using Microsoft.Xna.Framework;
using static BossOfTheDungeons.Tests.Battles.Arena;

namespace BossOfTheDungeons.Tests.Desktop;

public sealed class SkillMotionTests
{
    private static Character Trained(CharacterClassEnum kind, Facet facet)
    {
        var hero = Hero(kind);
        hero.GainExperience(10000);
        Assert.True(hero.ActiveSet.Shape(hero.Profile.First, facet));
        return hero;
    }

    private static (TurnFilm Film, Choice Choice) Cast(Character hero, Battle before, int target)
    {
        var board = BattleOrders.For(hero, before, 17, target, ActionKind.Attack);
        var command = Command.Attack(hero.Profile.First, target);
        var choice = Assert.Single(board.Choices, c => c.Order is Decision.Act act && act.Command == command);
        Assert.Null(choice.Blocked);
        var preview = Assert.IsType<Forecast>(choice.Forecast);
        var outcome = Assert.IsType<Forecast>(board.Combat.Commit(command));
        Assert.Equal(preview.Events, outcome.Events.Take(preview.Events.Count));
        var film = new TurnFilm(new(before, command, outcome), hero.Class);
        Assert.Equal(target, film.Current.Target);
        return (film, choice);
    }

    [Fact]
    public void OneFireballSplitsInFlightAndTheEchoOnlyVisitsSurvivors()
    {
        var mage = Trained(CharacterClassEnum.Mage, Facet.Detonation);
        Assert.True(mage.Link(Support.Echo, SkillId.FireBall));
        var before = Fight(mage, Foe(life: 1), Foe(EnemyKind.Bear));
        var (film, choice) = Cast(mage, before, 1);
        var shots = film.Marks.Where(m => m.Launches).ToArray();
        Assert.Equal([(0, 0), (1, 0), (1, 1)], shots.Select(m => (m.Target, m.Hit)));
        Assert.Null(shots[2].ForkSlot);
        Assert.Equal(shots[0].At, shots[1].At);

        var hand = new Vector2(358, 312);
        var first = FlightPath.FromHand(film, shots[0], hand);
        var second = FlightPath.FromHand(film, shots[1], hand);
        Assert.NotNull(first.Fork);
        Assert.Equal(first.Fork, second.Fork);
        Assert.Equal(first.Emitter(.32f), second.Emitter(.32f));
        Assert.NotEqual(first.Emitter(.78f), second.Emitter(.78f));
        var lights = new CombatLighting();
        foreach (var route in new[] { first, second }) lights.Cast(route, -.65f * route.Clip.Flight);
        Assert.Single(lights.Sources);
        lights.Clear();
        foreach (var route in new[] { first, second })
        {
            lights.Cast(route, 0);
            Assert.Contains(lights.Sources, source => Vector2.Distance(source.Position, route.Target) < .001f);
        }

        var explosion = Assert.Single(film.Marks, m => m.Event.Kind == EventKind.Discharge);
        Assert.True(explosion.Hurts);
        Assert.False(explosion.Launches);
        Assert.Equal(1, explosion.Target);
        Assert.True(explosion.At > shots[2].At);
        Assert.Contains(film.Marks, m => m.Target == 1 && m.Event.Kind == EventKind.Afflicted &&
            m.Event.Status == Status.Burn && m.At < explosion.At);
        Assert.Contains($"Взрыв −{explosion.Event.Amount}", choice.Hint);
        Assert.Contains("Удары 2", BattleOrders.ImpactAt(choice.Forecast, 1));
        Assert.Contains("Взрыв", CombatCue.Summary(choice.Forecast!.Events, before.Enemies));
    }

    [Fact]
    public void AFireboltIgnitesOnlyTheChosenEnemyWithoutAnExplosion()
    {
        var mage = Trained(CharacterClassEnum.Mage, Facet.Firebolt);
        var before = Fight(mage, Foe(), Foe(EnemyKind.Bear), Foe(EnemyKind.Hound));
        var (film, choice) = Cast(mage, before, 2);
        var missile = Assert.Single(film.Marks, m => m.Launches && m.Origin == film.Current);
        Assert.Equal(2, missile.Target);
        Assert.Null(missile.ForkSlot);
        Assert.Null(BattleOrders.ImpactAt(choice.Forecast, 0));
        Assert.Null(BattleOrders.ImpactAt(choice.Forecast, 1));
        Assert.Contains("Одна цель", choice.Hint);
        Assert.True(choice.Forecast!.Next.Enemies[2].Effects.Has(Status.Burn));
        Assert.DoesNotContain(film.Marks, m => m.Event.Kind == EventKind.Discharge);
    }

    [Theory]
    [InlineData(CharacterClassEnum.Warrior, Facet.Cleave)]
    [InlineData(CharacterClassEnum.Shadow, Facet.Crosscut)]
    public void ASecondCutWrapsFromTheLastEnemyToTheFirstWithoutHittingTheMiddle(
        CharacterClassEnum kind, Facet facet)
    {
        var hero = Trained(kind, facet);
        var before = Fight(hero, Foe(), Foe(EnemyKind.Bear), Foe(EnemyKind.Hound));
        var (film, choice) = Cast(hero, before, 2);
        var cuts = film.Marks.Where(m => m.Event.Kind == EventKind.Strike).ToArray();
        Assert.Equal([(2, 0), (0, 1)], cuts.Select(m => (m.Target, m.Hit)));
        Assert.True(cuts[1].At > cuts[0].At);
        Assert.Equal(2, film.Current.Hits);
        var clip = film.Current;
        Assert.True(clip.ChangesTarget);
        Assert.All(cuts, cut => Assert.InRange(film.Actor(cut.Target).Home.X - clip.Position(cut.At).X, 155, 226));
        Assert.InRange(Frames.Action(clip, (cuts[0].At + cuts[1].At) / 2), 5, 9);
        Assert.Equal(film.Actor(-1).Home, clip.Position(clip.End));
        Assert.Null(BattleOrders.ImpactAt(choice.Forecast, 1));
        Assert.DoesNotContain("Все враги", choice.Hint);
        var names = BattleOrders.Targets(choice.Forecast!.Events, i => before.Enemies[i].Name);
        Assert.StartsWith($"3 · {before.Enemies[2].Name}", names);
        Assert.Contains($"1 · {before.Enemies[0].Name}", names);
        Assert.DoesNotContain(before.Enemies[1].Name, names);
    }

    [Theory]
    [InlineData(CharacterClassEnum.Warrior, Facet.OpenWound, Status.Bleed)]
    [InlineData(CharacterClassEnum.Shadow, Facet.VenomBurst, Status.Poison)]
    public void SpendingAWoundShowsOneExtraDamageNumberWithoutAnotherSwing(
        CharacterClassEnum kind, Facet facet, Status effect)
    {
        var hero = Trained(kind, facet);
        var battle = Fight(hero, Foe(EnemyKind.Ringer));
        battle.Enemies[0].Effects.Apply(effect, 8, 3);
        var (film, choice) = Cast(hero, battle, 0);
        var spent = Assert.Single(film.Marks, m => m.Event.Kind == EventKind.Discharge);
        Assert.Equal(effect, spent.Event.Status);
        Assert.All(film.Marks.Where(m => m.Event.Kind == EventKind.Strike), hit => Assert.True(hit.At < spent.At));
        Assert.Equal(Skill.Get(hero.Profile.First).Hits, film.Current.Hits);
        Assert.Contains($"{Facets.Describe(facet).Name} −{spent.Event.Amount}", choice.Hint);
        if (effect == Status.Poison) Assert.Contains($"яд ×{spent.Event.Remaining}", choice.Hint);
    }

    [Fact]
    public void APartyFilmKeepsTheSelectedBackRankAndItsSingleExplosionThroughBothPasses()
    {
        var heroes = new[] { Trained(CharacterClassEnum.Mage, Facet.Detonation), Trained(CharacterClassEnum.Mage, Facet.Detonation) };
        foreach (var mage in heroes) Assert.True(mage.Link(Support.Echo, SkillId.FireBall));
        var party = PartyBattle.Begin(heroes, new Dungeon(5, Route.Shelter, [], [Foe(), Foe(EnemyKind.Bear)]), 17);
        var before = RoomBattle.Capture(party, _ => true);
        int seat = party.ActiveSeat!.Value;
        var command = new PartyCommand(seat, Command.Attack(SkillId.FireBall, 1));
        var preview = Assert.IsType<PartyForecast>(party.Preview(command));
        Assert.True(party.Play(command));
        var now = RoomBattle.Capture(party, _ => true);
        Assert.True(now.ValidFor(seat));
        var film = new PartyFilm(before, now);
        Assert.Equal((~seat, 1, 2), (film.Current.Actor, film.Current.Target, film.Current.Hits));
        Assert.Equal([(0, 0), (1, 0), (0, 1), (1, 1)],
            film.Marks.Where(m => m.Launches && m.Origin == film.Current).Select(m => (m.Target, m.Hit)));
        var spent = Assert.Single(preview.Events, e => e.Event.Kind == EventKind.Discharge).Event;
        var blast = Assert.Single(film.Marks, m => m.Event.Kind == EventKind.Discharge);
        Assert.Equal((1, spent.Amount, spent.Remaining), (blast.Target, blast.Event.Amount, blast.Event.Remaining));
        Assert.Contains($"Взрыв −{spent.Amount}", RoomPainter.LastAttack(now, now.Enemies[1]));
        Assert.Contains("Удары 2", RoomPainter.LastAttack(now, now.Enemies[0]));
    }

    [Fact]
    public void KindlingReplacesTheBleedSoTheBladeCannotOpenTheWound()
    {
        var warrior = Trained(CharacterClassEnum.Warrior, Facet.OpenWound);
        Assert.True(warrior.Link(Support.Kindling, SkillId.SteelStrike));
        var (film, choice) = Cast(warrior, Fight(warrior, Foe()), 0);
        Assert.DoesNotContain(film.Marks, m => m.Event.Kind == EventKind.Discharge);
        Assert.Contains("не сработает", choice.Hint);
        string? status = BattleOrders.ImpactAt(choice.Forecast, 0);
        Assert.Contains("поджог", status, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("0 т.", status);
    }

    [Fact]
    public void CrosscutStaysOnTheOnlyLivingTarget()
    {
        var hero = Trained(CharacterClassEnum.Shadow, Facet.Crosscut);
        var before = Fight(hero, Foe(EnemyKind.Ringer));
        var (film, choice) = Cast(hero, before, 0);
        Assert.Contains("Одна цель", choice.Hint);
        Assert.False(film.Current.ChangesTarget);
        Assert.Equal([0, 0], film.Marks.Where(m => m.Event.Kind == EventKind.Strike).Select(m => m.Target));
        Assert.Contains("яд ×2", BattleOrders.ImpactAt(choice.Forecast, 0));
    }

    [Fact]
    public void ARepeatedFanReachesBothRanksInEachSwingWithoutRunningBetweenThem()
    {
        var hero = Trained(CharacterClassEnum.Warrior, Facet.Tenacity);
        Wear(hero, new Item(ItemTypeEnum.Amulet, null, 15, ItemRate.Magical, [new(ItemPropertyType.Mana, 3, 1)]));
        Assert.True(hero.Link(Support.Fan, SkillId.SteelStrike));
        Assert.True(hero.Link(Support.Echo, SkillId.SteelStrike));
        var before = Fight(hero, Foe(), Foe(EnemyKind.Bear));
        var (film, _) = Cast(hero, before, 1);
        Assert.False(film.Current.ChangesTarget);
        Assert.Equal([(1, 0), (0, 0), (1, 1), (0, 1)], film.Marks.Where(m => m.Event.Kind == EventKind.Strike)
            .Select(m => (m.Target, m.Hit)));
    }
}
