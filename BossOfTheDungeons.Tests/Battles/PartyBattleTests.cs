using static BossOfTheDungeons.Tests.Battles.Arena;
using static BossOfTheDungeons.Units.Characters.Enums.CharacterClassEnum;

namespace BossOfTheDungeons.Tests.Battles;

public sealed class PartyBattleTests
{
    private static Character Member(CharacterClassEnum kind, params SkillId[] skills)
    {
        var hero = Character.Create("Лис", kind);
        hero.InParty = true;
        for (int i = 0; i < skills.Length; i++)
        {
            hero.Study(skills[i]);
            Assert.True(hero.SetSkill(i, skills[i]));
        }
        return hero;
    }

    private static Dungeon Room(params Enemy[] foes) => new(1, Route.Shelter, [], foes);
    private static PartyBattle Begin(Character[] members, params Enemy[] foes) =>
        PartyBattle.Begin(members, Room(foes), 73);

    [Theory]
    [InlineData(2, 180)]
    [InlineData(3, 260)]
    [InlineData(4, 340)]
    public void SameClassTieMakesOneDecisionAtATimeWithoutChangingScout(int count, int health)
    {
        var room = Room(Foe(EnemyKind.Bear, life: 100));
        var heroes = Enumerable.Range(0, count).Select(_ => Member(Shadow)).ToArray();
        var party = PartyBattle.Begin(heroes, room, 27);
        int start = party.Time;
        Assert.Equal(910, start);
        Assert.Equal(health, party.Enemies[0].MaxHealth);
        Assert.Equal(100, room.Enemies[0].MaxHealth);
        var order = new List<int>();
        for (int i = 0; i < count; i++)
        {
            int seat = party.ActiveSeat!.Value;
            Assert.DoesNotContain(seat, order);
            order.Add(seat);
            Assert.Equal(start, party.Time);
            int other = (seat + 1) % count;
            Assert.False(party.Play(new(other, Command.Guard)));
            Assert.Null(party.Preview(new(other, Command.Attack(SkillId.Basic))));
            Assert.False(party.Play(new(-1, Command.Guard)));
            Assert.True(party.Play(new(seat, Command.Guard)));
        }
        Assert.True(party.Time > start);
        Assert.All(party.Members, m => Assert.Equal(1, m.HeroActions));
        Assert.All(party.Members, m => Assert.Same(party.Room, m.Room));
    }

    [Theory]
    [InlineData(2, 180, 97, 94)]
    [InlineData(3, 260, 100, 100)]
    [InlineData(4, 340, 108, 116)]
    public void LateAtlasPowerUsesTheOriginalRosterEvenWithOneSurvivor(int size, int life, int second, int third)
    {
        var heroes = Enumerable.Range(0, size).Select(_ => Member(Shadow)).ToArray();
        foreach (var hero in heroes.Skip(1)) hero.EndFight(0, 0, 0);
        var floor = Room(Foe(EnemyKind.Bear, life: 100, strength: 100));
        Assert.Equal(100, PartyBattle.Scale(floor, size).Enemies[0].Strength);

        void Check(int rank, bool trial, int strength)
        {
            var room = floor with
            {
                Visit = new Crossing(District.Foundry, rank, 1, true, 0, Rewards.Empty) { Trial = trial }
            };
            var scout = PartyBattle.Scale(room, size);
            var fight = PartyBattle.Begin(heroes, room, 99);
            Assert.Single(fight.Members, m => m.Life > 0);
            foreach (var enemy in new[] { scout.Enemies[0], fight.Enemies[0] })
            {
                Assert.Equal(strength, enemy.Strength);
                Assert.Equal(life, enemy.MaxHealth);
                Assert.Equal(room.Enemies[0].Initiative, enemy.Initiative);
            }
            Assert.Equal((100, 100), (room.Enemies[0].MaxHealth, room.Enemies[0].Strength));
        }

        Check(1, false, 100);
        Check(2, false, second);
        Check(3, false, third);
        Check(3, true, third);
        var half = Room(Foe(EnemyKind.Bear, strength: 50)) with
        {
            Visit = new Crossing(District.Gardens, 2, 1, false, 0, Rewards.Empty)
        };
        Assert.Equal((second + 1) / 2, PartyBattle.Scale(half, size).Enemies[0].Strength);
    }

    [Fact]
    public void TheHoundMovesBeforeTheMageAndTheChallengeExpiresAfterOneAction()
    {
        var tank = Member(Warrior);
        Assert.True(tank.Attune(Aura.Challenge));
        var mage = Member(Mage, SkillId.Bandage);
        var party = Begin([tank, mage], Foe(EnemyKind.Hound, strength: 25));
        Assert.Equal(1, party.ActiveSeat);
        Assert.Equal(1053, party.Time);
        var bite = Assert.Single(party.Events, e => e.Event.Kind == EventKind.EnemyStrike);
        Assert.Equal((834, 0), (bite.Time, bite.Seat));
        Assert.Null(party.ProvokerOf(0));
        Assert.True(party.Members[0].Life < tank.Health);
        Assert.Equal(mage.Health, party.Members[1].Life);
        int life = party.Members[0].Life, mana = party.Members[1].Mana;
        var aid = new PartyCommand(1, Command.Attack(SkillId.Bandage, 0));
        var preview = party.Preview(aid)!;
        Assert.Equal(4, preview.ManaCost);
        Assert.Equal(life, party.Members[0].Life);
        Assert.Equal(mana, party.Members[1].Mana);
        Assert.Equal(1053, preview.Next.Time);
        Assert.Equal(life + Math.Min(tank.Health - life, tank.Health * 12 / 100), preview.Next.Members[0].Life);
        Assert.Equal(0, Assert.Single(preview.Events).Seat);
        Assert.Equal(1, preview.Events[0].Event.Owner);
        Assert.True(party.Play(aid));
        Assert.Equal(0, party.ActiveSeat);
        Assert.Equal(preview.Next.Members[0].Life, party.Members[0].Life);
        Assert.Equal(mana - 4, party.Members[1].Mana);
        Assert.Null(party.Members[1].LastAttack);
    }

    [Theory]
    [InlineData(SkillId.Cover, 18, 20)]
    [InlineData(SkillId.Bandage, 12, 15)]
    public void SharedRecoveryBudgetBelongsToTheRecipient(SkillId skill, int percent, int limit)
    {
        var party = Begin([Member(Warrior), Member(Shadow, skill), Member(Shadow, skill), Member(Shadow, skill)],
            Foe(EnemyKind.Bear));
        var recipient = party.Members[0];
        recipient.Life = 40;
        for (int i = 0; i < 2; i++)
        {
            int actor = party.ActiveSeat!.Value;
            Assert.False(party.Play(new(actor, Command.Attack(skill, actor))));
            Assert.False(party.Play(new(actor, Command.Empower(skill, 0))));
            var order = new PartyCommand(actor, Command.Attack(skill, 0));
            var forecast = party.Preview(order)!;
            Assert.Equal(i == 0 ? percent : limit - percent, Assert.Single(forecast.Events).Event.Amount);
            Assert.True(party.Play(order));
            Assert.Equal(forecast.Events, party.Events);
            Assert.False(recipient.Guarded);
        }
        int third = party.ActiveSeat!.Value;
        int mana = party.Members[third].Mana;
        Assert.False(party.Play(new(third, Command.Attack(skill, 0))));
        Assert.Equal(mana, party.Members[third].Mana);
        Assert.Equal(third, party.ActiveSeat);
        Assert.Equal(910, party.Time);
    }

    [Fact]
    public void ShoutRespectsImmunityAndCannotBeRepeatedOnTheNextTurn()
    {
        var party = Begin([Member(Shadow, SkillId.Shout), Member(Warrior)],
            Foe(EnemyKind.Leech, strength: 1), Foe(EnemyKind.Bear, strength: 1));
        var shout = new PartyCommand(0, Command.Attack(SkillId.Shout, 1));
        Assert.False(party.Play(new(0, Command.Attack(SkillId.Shout, 0))));
        Assert.True(party.Play(shout));
        Assert.Equal(0, party.ProvokerOf(1));
        Assert.All(party.Options(1).Where(o => o.Action.Attacks), o => Assert.Equal(0, o.Action.Victim));
        Assert.True(party.Play(new(1, Command.Guard)));
        Assert.Null(party.ProvokerOf(1));
        Assert.Equal(1, party.ShoutCooldown(0));
        Assert.False(party.Play(shout));
        Assert.True(party.Play(new(0, Command.Guard)));
        Assert.Equal(0, party.ShoutCooldown(0));
    }

    [Fact]
    public void OneInterruptForTheWholeFieldAndNoForesightOfEnemyMoves()
    {
        var party = Begin([Member(Shadow), Member(Shadow)], Foe(EnemyKind.Keeper, strength: 20));
        int seat = party.ActiveSeat!.Value;
        var action = new PartyCommand(seat, Command.Interrupt(SkillId.Basic));
        var preview = party.Preview(action)!;
        Assert.DoesNotContain(preview.Events, e => e.Event.Kind == EventKind.EnemyMove);
        Assert.False(party.Enemies[0].Marked);
        Assert.True(preview.Next.Enemies[0].Marked);
        Assert.All(party.Members, m => Assert.False(m.InterruptSpent));
        Assert.True(party.Play(action));
        Assert.All(party.Members, m => Assert.True(m.InterruptSpent));
        Assert.Equal(1 - seat, party.ActiveSeat);
        Assert.Null(party.Preview(action with { Seat = 1 - seat }));
        Assert.False(party.Play(action with { Seat = 1 - seat }));
    }

    [Fact]
    public void FlaskLeavesTheTieAndReadinessUntouched()
    {
        var party = Begin([Member(Shadow), Member(Shadow)], Foe(EnemyKind.Bear));
        int actor = party.ActiveSeat!.Value;
        var member = party.Members[actor];
        member.Life--;
        int ready = member.HeroReadiness, time = party.Time;
        Assert.True(party.Play(new(actor, Command.Flask)));
        Assert.Equal((actor, time, ready), (party.ActiveSeat!.Value, party.Time, member.HeroReadiness));
        Assert.Equal(0, member.HeroActions);
        Assert.False(party.Play(new(actor, Command.Flask)));
        Assert.True(party.Play(new(actor, Command.Guard)));
        Assert.Equal(1 - actor, party.ActiveSeat);
        Assert.Equal(time, party.Time);
    }

    [Fact]
    public void AHelperKeepsPersonalStartOfTurnBonusesWithoutStealingTheirAllysBarrierBudget()
    {
        var party = Begin([Member(Paladin, SkillId.Cover), Member(Paladin, SkillId.Cover)], Foe(EnemyKind.Bear));
        int seat = party.ActiveSeat!.Value;
        var caster = party.Members[seat];
        var ally = party.Members[1 - seat];
        caster.BuffTurns = 2;
        caster.Barrier = ally.Barrier = 0;
        var order = new PartyCommand(seat, Command.Attack(SkillId.Cover, 1 - seat));
        var forecast = party.Preview(order)!;
        Assert.Equal(0, caster.Barrier);
        Assert.True(party.Play(order));
        Assert.Equal(forecast.Events, party.Events);
        Assert.Equal(1, caster.BuffTurns);
        Assert.Equal(party.StatsFor(seat).Life * 12 / 100, caster.BarrierGained);
        Assert.Equal(party.StatsFor(1 - seat).Life * 18 / 100, ally.BarrierGained);
        Assert.Equal(ally.BarrierGained, party.ThreatBySeat(0)[seat]);
        Assert.Equal(0, party.ThreatBySeat(0)[1 - seat]);
        Assert.Null(caster.LastAttack);
    }

    [Fact]
    public void DeadSeatsDoNotReceiveEntryEffectsOrInvalidateOtherHeroesContracts()
    {
        var fallen = Member(Mage);
        fallen.EndFight(0, 0, 0);
        var room = Room(Foe(EnemyKind.Bear)) with { Hazards = [Hazard.Miasma, Hazard.Shackles] };
        var party = PartyBattle.Begin([fallen, Member(Shadow)], room, 16);
        Assert.Equal(1, party.ActiveSeat);
        Assert.Empty(party.Members[0].Wounds.Active);
        Assert.NotEmpty(party.Members[1].Wounds.Active);
        Assert.False(party.BelowContractMinimum);
        var survivor = party.Members[1];
        survivor.Life = EchoContract.MinimumLife(party.StatsFor(1).Life) - 1;
        Assert.True(party.Preview(new(1, Command.Guard))!.Next.BelowContractMinimum);
        Assert.False(party.BelowContractMinimum);
        Assert.True(party.Play(new(1, Command.Guard)));
        Assert.True(party.BelowContractMinimum);
        var previous = party.Events;
        Assert.True(party.Play(new(1, Command.Flask)));
        Assert.True(survivor.Life >= EchoContract.MinimumLife(party.StatsFor(1).Life));
        Assert.True(party.BelowContractMinimum);
        Assert.Contains(previous, e => e.Event.Kind == EventKind.Guard);
        Assert.DoesNotContain(party.Events, e => e.Event.Kind == EventKind.Guard);
    }

    [Fact]
    public void TheLargestNonzeroThreatAddsFiveToAttacksAndExpiresAfterTwoTicks()
    {
        var party = Begin([Member(Shadow, SkillId.Shout), Member(Shadow, SkillId.Shout)], Foe(EnemyKind.Bear, strength: 1));
        int Score(int seat) => party.Options(0).Single(o => o.Action.Kind == Move.Strike && o.Action.Victim == seat).Score;
        Assert.Equal(Score(0), Score(1));
        party.Report(0, [new(EventKind.Strike, 0, 5)]);
        Assert.Equal(Score(1) + 5, Score(0));
        party.Report(1, [new(EventKind.Ailment, 0, 5)]);
        Assert.Equal(Score(0), Score(1));
        Assert.Equal([10, 10], party.ThreatBySeat(0));
        while (party.Time < 3000)
        {
            int i = party.ActiveSeat!.Value;
            Assert.True(party.Play(new(i, party.Members[i].Guarded ? Command.Attack(SkillId.Shout) : Command.Guard)));
        }
        Assert.Equal([0, 0], party.ThreatBySeat(0));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void GuardProtectsOneHeroAndAnInterruptCancelsTheWholeWave(bool interrupted)
    {
        var room = Room(Foe(EnemyKind.Bear, life: 5000, strength: 1)) with
        {
            Visit = new Crossing(District.Foundry, 1, 1, true, 0, Rewards.Empty)
        };
        var party = PartyBattle.Begin([Member(Warrior), Member(Warrior)], room, 5);
        while (party.Time < 3000)
        {
            int seat = party.ActiveSeat!.Value;
            if (party.Round == 3 && interrupted) party.Members[0].InterruptedThisTick = true;
            var order = seat == 0 && party.Round == 3 ? Command.Guard : Command.Attack(SkillId.Basic);
            Assert.True(party.Play(new(seat, order)));
        }
        var waves = party.Events.Where(e => e.Event.Kind is EventKind.Wave or EventKind.WaveStopped).ToArray();
        Assert.Equal(2, waves.Length);
        Assert.All(waves, e => Assert.Equal(3000, e.Time));
        Assert.Equal(EventKind.WaveStopped, waves.Single(e => e.Seat == 0).Event.Kind);
        Assert.Equal(interrupted ? EventKind.WaveStopped : EventKind.Wave, waves.Single(e => e.Seat == 1).Event.Kind);
        Assert.All(party.Members, m => Assert.False(m.InterruptedThisTick));
    }

    [Fact]
    public void TheClockCollapsesTheRoomOnceForEverySurvivor()
    {
        var party = Begin([Member(Warrior), Member(Warrior)], Foe(EnemyKind.Bear, life: 50000, strength: 1));
        while (party.ActiveSeat is int seat)
            Assert.True(party.Play(new(seat, Command.Attack(SkillId.Basic))));
        Assert.Equal(Battle.RoundLimit * Initiative.Tick, party.Time);
        Assert.True(party.Over);
        Assert.False(party.Won);
        Assert.All(party.Members, m => Assert.Equal(0, m.Life));
        Assert.Equal([0, 1], party.Events.Where(e => e.Event.Kind == EventKind.Collapse).Select(e => e.Seat));
    }
}
