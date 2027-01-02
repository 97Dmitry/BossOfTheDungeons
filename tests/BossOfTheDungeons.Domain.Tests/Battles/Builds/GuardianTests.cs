using static BossOfTheDungeons.Domain.Heroes.Discipline;
using static BossOfTheDungeons.Tests.Battles.Arena;

namespace BossOfTheDungeons.Tests.Battles;

public sealed class GuardianTests
{
    private static Character Guardian(params Discipline[] training)
    {
        var hero = Hero();
        hero.GuardiansDefeated = 4;
        Assert.True(hero.Specialize(Ascendancy.Guardian, Dungeon.CampaignDepth));
        foreach (var choice in training) Assert.True(hero.Train(choice));
        return hero;
    }

    [Fact]
    public void RefundingTheRimReopensTheHookAndKeepsTheShieldAndGeneralTalent()
    {
        var hero = Guardian(ShieldBash, Counter, ShieldRim, IronRim);
        Wear(hero, Uniques.Get(UniqueId.IronEcho));
        Assert.True(hero.Learn(Talent.Vigor));
        hero.Gold = PathTalents.RefundPrice;
        Assert.Equal(ShieldHook, PathTalents.Excludes(IronRim));
        Assert.Equal(IronRim, PathTalents.Excludes(ShieldHook));
        Assert.Contains(PathTalents.Describe(IronRim).Name, PathTalents.Blocked(hero, ShieldHook));
        Assert.True(hero.RefundPath());
        Assert.Equal(0, hero.Gold);
        Assert.Equal(4, hero.PathPoints);
        Assert.Equal(Ascendancy.Guardian, hero.Path);
        Assert.True(hero.Has(Talent.Vigor));
        Assert.True(hero.Stats().Has(UniqueId.IronEcho));
        foreach (var choice in new[] { ShieldBash, Counter, ShieldRim, ShieldHook })
            Assert.True(hero.Train(choice));
        Assert.False(hero.Has(IronRim));
    }

    [Theory]
    [InlineData(StandFirm, 10, 0)]
    [InlineData(Relief, 15, 2)]
    public void TheFirstSoloStrikeSpendsTheInterceptionEvenWhenTheBarrierCoversIt(Discipline last, int first, int mana)
    {
        var hero = Guardian(Shelter, Mirror, Intercept, last);
        var battle = Fight(hero, Foe(strength: 80), Foe(strength: 80));
        battle.Mana = 0;
        var turn = Face(hero, battle, Command.Guard, Move.Strike, Move.Strike);
        Assert.Equal([first, 20], turn.Events.Where(e => e.Kind == EventKind.EnemyStrike).Select(e => e.Amount));
        var stopped = Assert.Single(turn.Events, e => e.Source is Intercept or StandFirm);
        Assert.Null(stopped.ProtectedSeat);
        Assert.Equal(20 - first, stopped.Amount);
        Assert.Equal(mana, turn.Events.Where(e => e.Source == Relief).Sum(e => e.Amount));
        Assert.Equal(turn.Events, Face(hero, battle, Command.Guard, Move.Strike, Move.Strike).Events);
        Assert.False(battle.InterceptSpent);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void TheGuardianTakesTheRingersLethalTollUnlessTheMageInterruptsIt(bool intercept, bool interrupt)
    {
        var hero = intercept ? Guardian(Shelter, Mirror, Intercept) : Guardian(Shelter, Mirror);
        var mage = Hero(CharacterClassEnum.Mage);
        var ringer = Foe(EnemyKind.Ringer, strength: 40);
        // Both heroes act before the bell. Only Toll can kill the exposed mage.
        ringer.Slows.Apply(20, Initiative.Tick * 3);
        var room = new Dungeon(16, Route.Boss, [], [ringer]);
        var party = PartyBattle.Begin([hero, mage], room, 37);
        Assert.Equal(1, party.ActiveSeat);
        party.Members[1].Life = 48;
        party.Members[1].Barrier = 0;
        var cast = interrupt ? Command.Interrupt(SkillId.Basic) : Command.Attack(SkillId.Basic);
        Assert.True(party.Play(new(1, cast)));
        var defend = new PartyCommand(0, Command.Guard);
        Assert.NotNull(party.Preview(defend));
        Assert.False(party.Members[0].Guarded);
        Assert.True(party.Play(defend));
        Assert.Equal(intercept ? 48 : 0, party.Members[1].Life);
        if (interrupt)
        {
            Assert.Contains(party.Events, e => e.Event.InterruptedMove == Move.Toll && e.Seat == 1);
            Assert.False(party.Members[0].InterceptSpent);
            Assert.DoesNotContain(party.Events, e => e.Event.Kind is EventKind.EnemyStrike or EventKind.PathEffect);
            return;
        }
        var strike = Assert.Single(party.Events, e => e.Event.Kind == EventKind.EnemyStrike);
        Assert.Equal(intercept ? 0 : 1, strike.Seat);
        Assert.Contains(party.Events, e => e.Event.ExecutedMove == Move.Toll && e.Seat == strike.Seat);
        if (!intercept) return;
        var rescue = Assert.Single(party.Events, e => e.Event.Source == Intercept);
        Assert.Equal(1, rescue.Event.ProtectedSeat);
        Assert.Equal(0, rescue.Seat);
        Assert.Equal(0, rescue.Event.Owner);
        Assert.Equal(3, rescue.Event.Amount);
        // 54 from Toll, 53 after resistance, 13 on guard and 10 after interception.
        Assert.Equal(10, strike.Event.Amount);
        Assert.Contains(party.Events, e => e.Event.Kind == EventKind.Reflection && e.Seat == 0);
    }

    [Fact]
    public void OnlyTheFirstReadyGuardianSpendsAnInterceptionWhenTheScoutDrawsTheBear()
    {
        var scout = Hero(CharacterClassEnum.Shadow);
        scout.InParty = true;
        scout.Study(SkillId.Shout);
        Assert.True(scout.SetSkill(0, SkillId.Shout));
        var first = Guardian(Shelter, Mirror, Intercept);
        var second = Guardian(Shelter, Mirror, Intercept);
        var room = new Dungeon(1, Route.Shelter, [], [Foe(EnemyKind.Bear, strength: 40)]);
        var party = PartyBattle.Begin([scout, first, second], room, 73);
        Assert.True(party.Play(new(0, Command.Attack(SkillId.Shout, 0))));
        Assert.Equal(0, party.ProvokerOf(0));
        Assert.True(party.Play(new(party.ActiveSeat!.Value, Command.Guard)));
        Assert.True(party.Play(new(party.ActiveSeat!.Value, Command.Guard)));
        var rescue = Assert.Single(party.Events, e => e.Event.Source == Intercept);
        Assert.Equal(1, rescue.Seat);
        Assert.Equal(0, rescue.Event.ProtectedSeat);
        Assert.True(party.Members[1].InterceptSpent);
        Assert.False(party.Members[2].InterceptSpent);
        Assert.Null(party.ProvokerOf(0));
    }

    [Fact]
    public void TheHookRemovesBlockBeforeTheReactionAndOnlyWithAShield()
    {
        var hero = Guardian(ShieldBash, Counter, ShieldRim, ShieldHook);
        hero.GainExperience(10000);
        Assert.True(hero.Link(Support.OnGuard, hero.Profile.Second));
        var foe = Foe(blocking: true);
        var bare = Preview(hero, Fight(hero, foe), Command.Guard);
        Assert.DoesNotContain(bare.Events, e => e.Source == ShieldHook);
        Wear(hero, Uniques.Get(UniqueId.IronEcho));
        var armed = Preview(hero, Fight(hero, foe), Command.Guard);
        Assert.False(armed.Next.Enemies[0].Blocking);
        var events = armed.Events.ToList();
        Assert.True(events.FindIndex(e => e.Source == ShieldHook) >= 0);
        Assert.True(events.FindIndex(e => e.Source == ShieldHook) < events.FindIndex(e => e.Kind == EventKind.Reaction));
        Assert.True(armed.DamageTo(0) > bare.DamageTo(0));
        Assert.True(foe.Blocking);
    }

    [Fact]
    public void TheIronRimAndIronEchoAddArmourOnceAndReportOnlyDamageTheEnemyCanTake()
    {
        var hero = Guardian(ShieldBash, Counter, ShieldRim, IronRim);
        Wear(hero, Uniques.Get(UniqueId.IronEcho));
        int armor = hero.Stats().Defense.Armor;
        int original = 56 + armor * 35 / 100;
        var opening = Fight(hero, Foe(life: original + 1, strength: 80));
        var turn = Face(hero, opening, Command.Guard, Move.Strike);
        Assert.Equal(1, Assert.Single(turn.Events, e => e.Source == IronRim).Amount);
        Assert.Equal(original + 1, turn.DamageTo(0));
        Assert.Single(turn.Events, e => e.Kind == EventKind.Death);
        Assert.Contains(turn.Events, e => e.Source == ShieldRim && e.Amount > 0);
    }

    [Fact]
    public void ThunderclapReportsOnlyTheExtraTickOnAnExistingThreeTickShock()
    {
        var hero = Guardian(ThunderGuard, Discharge, Aftershock, Thunderclap);
        var foe = Foe();
        foe.Effects.Apply(Status.Shock, 0, 3);
        var turn = Preview(hero, Fight(hero, foe), Command.Guard);
        Assert.Equal(4, Assert.Single(turn.Next.Enemies[0].Effects.Active).Turns);
        Assert.Equal(1, Assert.Single(turn.Events, e => e.Source == Thunderclap).Amount);
        Assert.Equal(3, Assert.Single(foe.Effects.Active).Turns);
    }

    [Fact]
    public void AnAnswerToAShockedEnemyCanOnlyReturnTheMissingMana()
    {
        var hero = Guardian(ThunderGuard, Discharge, Aftershock, LightningRod);
        var start = Fight(hero, Foe(strength: 40));
        start.Mana = hero.Stats().Mana - hero.GuardManaGain - 1;
        var turn = Face(hero, start, Command.Guard, Move.Strike);
        Assert.Equal(1, Assert.Single(turn.Events, e => e.Source == LightningRod).Amount);
        Assert.Equal(8, Assert.Single(turn.Events, e => e.Source == Aftershock).Amount);
        Assert.Equal(46, turn.DamageTo(0));
        Assert.Equal(hero.Stats().Mana, turn.Next.Mana);
    }
}
