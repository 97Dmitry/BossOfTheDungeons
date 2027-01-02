using BossOfTheDungeons.Desktop.Audio;
using BossOfTheDungeons.Desktop.Play;
using BossOfTheDungeons.Desktop.Rendering;
using static BossOfTheDungeons.Domain.Heroes.Discipline;
using static BossOfTheDungeons.Tests.Battles.Arena;

namespace BossOfTheDungeons.Tests.Interface;

public sealed class PathContributionTests
{
    [Fact]
    public void TheFirstAmbushShowsItsExtraDamageInTheForecastAndChargesItOnlyOnce()
    {
        var hero = Hero(CharacterClassEnum.Shadow);
        hero.GuardiansDefeated = 4;
        Assert.True(hero.Specialize(Ascendancy.Assassin, 16));
        foreach (var id in new[] { AmbushPoison, Retreat, WindowKnife }) Assert.True(hero.Train(id));
        var target = Foe(life: 2000);
        var before = Fight(hero, target);
        var attack = Command.Attack(SkillId.Basic);
        var view = new BattleView(hero, before, 17, 0);
        int row = view.IndexOfAction(attack);
        var options = BattleOrders.For(hero, before, 17, 0, ActionKind.Attack);
        var actual = Play(hero, before, attack);
        var bonus = Assert.Single(actual.Events, e => e.Source == WindowKnife);
        string label = PathEffectText.Describe(WindowKnife, bonus.Amount, bonus.Status);
        Assert.Contains("урон +", label);
        Assert.Contains(view.Build().Details(row), line => line.Text.Contains(label));
        Assert.Contains("Одна цель", options.Choices[row].Hint);
        Assert.Contains(label, options.Choices[row].Hint);
        Assert.Contains(label, CombatCue.Summary(actual.Events, before.Enemies));
        Assert.Equal(target.Health - actual.Next.Enemies[0].Health, actual.DamageTo(0));
        Assert.Contains(new TurnFilm(new(before, attack, actual), hero.Class).Marks,
            mark => mark.Event == bonus && !mark.Hurts);
    }

    [Fact]
    public void TheAttackAndItsReactionShareOneWardEvenIfBothHitSeveralEnemies()
    {
        var mage = Hero(CharacterClassEnum.Mage);
        mage.GainExperience(10000);
        mage.GuardiansDefeated = 4;
        Assert.True(mage.Specialize(Ascendancy.Elementalist, 16));
        foreach (var id in new[] { Thunder, Wildfire, PilotArc, Insulator }) Assert.True(mage.Train(id));
        Assert.True(mage.Link(Support.OnCritical, SkillId.Storm));
        var before = Fight(mage, Foe(life: 5000), Foe(life: 5000));
        foreach (var foe in before.Enemies) foe.Effects.Apply(Status.Shock, 0, 3);
        var attack = Command.Attack(SkillId.FireBall);
        var cast = Enumerable.Range(1, 200).Select(seed => Preview(mage, before, attack, seed))
            .First(f => f.Events.Any(e => e.Kind == EventKind.Reaction));
        var gain = Assert.Single(cast.Events, e => e.Source == Insulator);
        Assert.True(gain.Amount > 0);
        Assert.Single(cast.Events, e => e.Kind == EventKind.Barrier);
        var entries = BattleLog.Entries(cast.Events, e => e).ToList();
        Assert.Contains(gain, entries);
        Assert.DoesNotContain(entries, e => e.Kind == EventKind.Barrier);
        Assert.Equal(before.Barrier + gain.Amount, cast.Next.Barrier);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PilotArcReportsTheWoundItActuallyAppliedInBothClients(bool convert)
    {
        var mage = Hero(CharacterClassEnum.Mage);
        mage.GainExperience(10000);
        mage.GuardiansDefeated = 3;
        Assert.True(mage.Specialize(Ascendancy.Elementalist, 12));
        foreach (var id in new[] { Thunder, Wildfire, PilotArc }) Assert.True(mage.Train(id));
        if (convert)
            foreach (var id in new[] { Talent.WeaponSparks, Talent.PotentWounds, Talent.FractureIgnition, Talent.BurnToPoison })
                Assert.True(mage.Learn(id));

        var before = Fight(mage, Foe(life: 5000));
        before.Enemies[0].Effects.Apply(Status.Shock, 0, 3);
        var attack = Command.Attack(SkillId.Basic);
        var view = new BattleView(mage, before, 17, 0);
        int row = view.IndexOfAction(attack);
        var orders = BattleOrders.For(mage, before, 17, 0, ActionKind.Attack);
        var result = Play(mage, before, attack);
        var arc = Assert.Single(result.Events, e => e.Source == PilotArc);
        Assert.Equal(convert ? Status.Poison : (Status?)null, arc.Status);
        string wound = convert ? $"яд силой {arc.Amount} вместо поджога" : $"поджог силой {arc.Amount}";
        string label = $"{PathTalents.Describe(PilotArc).Name} · {wound}";
        Assert.Contains(view.Build().Details(row), line => line.Text.Contains(label));
        Assert.Contains(label, orders.Choices[row].Hint);
        Assert.Contains(label, CombatCue.Summary(result.Events, before.Enemies));
    }

    [Fact]
    public void TheRoomAcceptsEveryDisciplineEffectButRejectsImpossibleGains()
    {
        var mage = Hero(CharacterClassEnum.Mage);
        var party = PartyBattle.Begin([mage, Hero()], new Dungeon(5, Route.Shelter, [], [Foe()]), 17);
        var room = RoomBattle.Capture(party, _ => true);
        int count = 0;
        foreach (var id in Enum.GetValues<Discipline>())
        {
            if (PathTalents.Bonus(id) is not { } bonus) continue;
            var amount = Enumerable.Range(1, 100).First(n => PathTalents.ValidContribution(id, n));
            var entry = new RoomEvent(10, 0, EventKind.PathEffect, 0, amount, null, SkillId.Basic, false, 0) { Source = id };
            Assert.True((room with { Events = [entry] }).ValidFor(0), id.ToString());
            foreach (var status in Enum.GetValues<Status>())
            {
                var annotated = room with { Events = [entry with { Status = status }] };
                Assert.Equal(bonus == PathBonus.Burn && status == Status.Poison, annotated.ValidFor(0));
            }
            Assert.False((room with { Events = [entry with { Amount = 0 }] }).ValidFor(0));
            Assert.False((room with { Events = [entry with { ProtectedSeat = 1 }] }).ValidFor(0));
            if (bonus is PathBonus.Slow or PathBonus.Fracture or PathBonus.Shock or PathBonus.Mana or PathBonus.Extend)
                Assert.False((room with { Events = [entry with { Amount = 101 }] }).ValidFor(0));
            Assert.Contains(PathTalents.Describe(id).Name, PathEffectText.Describe(id, amount, entry.Status));
            count++;
        }
        Assert.Equal(207, count);
    }

    [Fact]
    public void GuardWarnsTheTrapperWithoutPromisingThatTheEnemyWillStrike()
    {
        var trapper = Hero(CharacterClassEnum.Ranger);
        trapper.GuardiansDefeated = 2;
        Assert.True(trapper.Specialize(Ascendancy.Trapper, 8));
        Assert.True(trapper.Train(VenomTrail));
        Assert.True(trapper.Train(Antidote));
        var target = Foe();
        target.Effects.Apply(Status.Poison, 8, 3);
        var before = Fight(trapper, target);
        var view = new BattleView(trapper, before, 17, 0);
        int row = view.IndexOfAction(Command.Guard);
        Assert.Contains(view.Build().Details(row), line => line.Text.Contains("Противоядие"));
        var orders = BattleOrders.For(trapper, before, 17, 0, ActionKind.Attack);
        Assert.Contains("Противоядие", orders.Choices[row].Hint);
        Assert.DoesNotContain(orders.Choices[row].Forecast!.Events, e => e.Kind == EventKind.Antidote);
        Assert.True(target.Effects.Has(Status.Poison));
    }
}
