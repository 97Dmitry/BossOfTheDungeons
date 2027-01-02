using static BossOfTheDungeons.Tests.Battles.Arena;
using static BossOfTheDungeons.Tests.Battles.TrainingExamples;

namespace BossOfTheDungeons.Tests.Battles;

public sealed class SkillFacetTests
{
    private static Character Prepared(SkillId skill, Facet facet, params Support[] supports)
    {
        var hero = Veteran(CharacterClassEnum.Mage);
        if (!hero.Knows(skill)) hero.Study(skill);
        if (!hero.Skills.Contains(skill)) Assert.True(hero.SetSkill(2, skill));
        foreach (var support in supports) Assert.True(hero.Link(support, skill));
        Assert.True(hero.ActiveSet.Shape(skill, facet));
        return hero;
    }

    [Theory]
    [InlineData(SkillId.FireBall, Facet.Firebolt, -1)]
    [InlineData(SkillId.FireBall, Facet.Detonation, 1)]
    [InlineData(SkillId.SteelStrike, Facet.Cleave, 1)]
    [InlineData(SkillId.SteelStrike, Facet.OpenWound, 1)]
    [InlineData(SkillId.DoubleStrike, Facet.Crosscut, -1)]
    [InlineData(SkillId.DoubleStrike, Facet.VenomBurst, 1)]
    public void TheFirstCastCostsExactlyThePriceShownForTheActiveSet(SkillId id, Facet facet, int difference)
    {
        var hero = Prepared(id, facet);
        var plan = SkillPlan.Build(hero, hero.Stats(), id);
        var standard = SkillPlan.Preview(hero, hero.Stats(), id, [], Facet.None);
        Assert.Equal(standard.Cost + difference, plan.Cost);
        var state = Fight(hero, Foe(life: 3000), Foe(life: 3000), Foe(life: 3000));
        var command = Command.Attack(id, 2);
        state.Mana = plan.Cost - 1;
        Assert.Null(new Combat(hero, state, 17).Preview(command));
        Assert.All(state.Enemies, enemy => Assert.Empty(enemy.Effects.Active));
        state.Mana++;
        var result = Preview(hero, state, command);
        Assert.Equal(0, result.Next.Mana);
        Assert.Equal(plan.Cost, state.Mana);
        var hits = result.Events.Where(e => e.Kind == EventKind.Strike).ToArray();
        Assert.All(hits, e => Assert.True(e.PrimaryTarget == 2 && e.Skill == id));
        int[] expected = facet switch
        {
            Facet.Detonation => [0, 1, 2],
            Facet.Cleave or Facet.Crosscut => [2, 0],
            Facet.VenomBurst => [2, 2],
            _ => [2]
        };
        Assert.Equal(expected, hits.Select(e => e.Subject));
        Assert.Equal(facet == Facet.Detonation ? [0, 0, 0] : Enumerable.Range(0, hits.Length), hits.Select(e => e.HitIndex));
        var commit = Play(hero, state, command);
        Assert.Equal(result.Events, commit.Events.Take(result.Events.Count));
    }

    [Theory]
    [InlineData(SkillId.FireBall, Facet.Detonation, Support.Echo, Status.Burn)]
    [InlineData(SkillId.SteelStrike, Facet.OpenWound, Support.Fan, Status.Bleed)]
    [InlineData(SkillId.DoubleStrike, Facet.VenomBurst, Support.Fan, Status.Poison)]
    public void OnlyTheChosenTargetPaysOneWoundAfterItsLastHit(SkillId id, Facet facet, Support support, Status kind)
    {
        var hero = Prepared(id, facet, support, Support.BloodPrice);
        var plan = SkillPlan.Build(hero, hero.Stats(), id);
        var state = Fight(hero, Foe(life: 5000), Foe(EnemyKind.Keeper, life: 5000));
        var result = Preview(hero, state, Command.Attack(id, 1));
        Assert.Equal(state.Life - plan.LifeCost, result.Next.Life);
        Assert.Equal(state.Mana, result.Next.Mana);
        var burst = Assert.Single(result.Events, e => e.Kind == EventKind.Discharge);
        Assert.Equal(1, burst.Subject);
        Assert.Equal(kind, burst.Status);
        Assert.Equal(id, burst.Skill);
        int power = Assert.Single(burst.Spent).Power;
        Assert.Equal(2 * power, burst.Amount);
        Assert.Equal(plan.Hits, result.Events.Count(e => e.Kind == EventKind.Strike && e.Subject == 1));
        Assert.Equal(kind == Status.Poison ? 1 : 0, burst.Remaining);
        Assert.Equal(burst.Remaining, result.Next.Enemies[1].Effects.Active.Count(e => e.Kind == kind));
        Assert.True(result.Next.Enemies[0].Effects.Has(kind));
        Assert.Equal(state.Enemies[1].Health - result.Next.Enemies[1].Health, result.DamageTo(1));
        Assert.DoesNotContain(result.Events.SkipWhile(e => e != burst), e => e.Kind == EventKind.Strike && e.Subject == 1);
    }

    [Theory]
    [InlineData(SkillId.SteelStrike, Facet.Cleave)]
    [InlineData(SkillId.DoubleStrike, Facet.Crosscut)]
    public void ASecondBladeSkipsTheDeadAndCannotCompeteWithFan(SkillId id, Facet facet)
    {
        var hero = Prepared(id, facet);
        var dead = Foe();
        dead.Health = 0;
        var state = Fight(hero, Foe(life: 1), dead, Foe());
        var hits = Preview(hero, state, Command.Attack(id)).Events.Where(e => e.Kind == EventKind.Strike);
        Assert.Equal([0, 2], hits.Select(e => e.Subject));
        var alone = Preview(hero, Fight(hero, Foe(life: 5000)), Command.Attack(id));
        Assert.Equal(id == SkillId.DoubleStrike ? 2 : 1, alone.Events.Count(e => e.Kind == EventKind.Strike));
        Assert.False(hero.Link(Support.Fan, id));
        Assert.True(hero.ActiveSet.Shape(id, Facet.None));
        Assert.True(hero.Link(Support.Fan, id));
        Assert.False(hero.ActiveSet.Shape(id, facet));
        Assert.Equal(id, hero.Links[Support.Fan]);
        Assert.Equal(Facet.None, hero.ActiveSet.FacetOf(id));
    }

    [Fact]
    public void TheGuardReactionSpendsOneBurnEvenWhenTheFireballEchoes()
    {
        var mage = Prepared(SkillId.FireBall, Facet.Detonation, Support.Echo, Support.OnGuard);
        var result = Preview(mage, Fight(mage, Foe(life: 5000)), Command.Guard);
        Assert.Single(result.Events, e => e.Kind == EventKind.Reaction);
        Assert.Equal(2, result.Events.Count(e => e.Kind == EventKind.Strike));
        Assert.Single(result.Events, e => e.Kind == EventKind.Discharge);
        Assert.False(result.Next.Enemies[0].Effects.Has(Status.Burn));
    }

    [Fact]
    public void AConvertedBurnLeavesPoisonAndCannotFuelTheBlast()
    {
        var mage = Prepared(SkillId.FireBall, Facet.Detonation);
        foreach (var node in Talents.ShortestPath(Talent.BurnToPoison, mage.Learned)) Assert.True(mage.Learn(node));
        var result = Preview(mage, Fight(mage, Foe()), Command.Attack(SkillId.FireBall));
        Assert.True(result.Next.Enemies[0].Effects.Has(Status.Poison));
        Assert.DoesNotContain(result.Events, e => e.Kind == EventKind.Discharge);
    }

    [Fact]
    public void KeepingTheBurnLetsCrucibleOutdamageAnImmediateBlastOnTheNextTurn()
    {
        var mage = Prepared(SkillId.FireBall, Facet.Detonation);
        mage.Study(SkillId.Crucible);
        Assert.True(mage.SetSkill(2, SkillId.Crucible));
        var before = Fight(mage, Foe(life: 5000));
        var burst = Play(mage, before, Command.Attack(SkillId.FireBall));
        var cold = Preview(mage, burst.Next, Command.Attack(SkillId.Crucible));
        Assert.True(mage.ActiveSet.Shape(SkillId.FireBall, Facet.Tenacity));
        var slow = Play(mage, before, Command.Attack(SkillId.FireBall));
        var hot = Preview(mage, slow.Next, Command.Attack(SkillId.Crucible));
        Assert.Equal((63, 54), (burst.DamageTo(0), cold.DamageTo(0)));
        Assert.Equal((52, 113), (slow.DamageTo(0), hot.DamageTo(0)));
        Assert.True(burst.DamageTo(0) > slow.DamageTo(0));
        Assert.True(hot.DamageTo(0) + slow.DamageTo(0) > cold.DamageTo(0) + burst.DamageTo(0));
        Assert.Single(hot.Events, e => e.Kind == EventKind.Extinguish);
        Assert.DoesNotContain(cold.Events, e => e.Kind == EventKind.Extinguish);
    }

    [Fact]
    public void TheReserveShowsItsOwnAuraAndBurnWithoutAlteringTheFocusedEcho()
    {
        var mage = Prepared(SkillId.FireBall, Facet.Detonation);
        Assert.True(mage.Attune(Aura.Miasma));
        Assert.True(mage.SwitchSkills());
        Assert.True(mage.Attune(Aura.None));
        Assert.True(mage.ActiveSet.Shape(SkillId.FireBall, Facet.Firebolt));
        Assert.True(mage.Link(Support.Echo, SkillId.FireBall));
        var reserve = mage.ReserveSet!;
        var stats = HeroStats.Calculate(mage, mage.Inventory.Equipped.Values, reserve.Aura);
        var preview = SkillPlan.Preview(mage, stats, SkillId.FireBall, reserve.Supports(SkillId.FireBall),
            reserve.FacetOf(SkillId.FireBall));
        var active = SkillPlan.Build(mage, mage.Stats(), SkillId.FireBall);
        Assert.Equal(Aura.Miasma, preview.Aura);
        Assert.Equal(Status.Burn, preview.Spends);
        Assert.True(preview.Area);
        Assert.Equal(1, preview.Hits);
        Assert.Equal(2, active.Hits);
        Assert.False(active.Area);
        Assert.Null(active.Spends);
        Assert.Equal(3, mage.Stats().Mana - stats.Mana);
        Assert.True(mage.SwitchSkills());
        Assert.Equal(preview, SkillPlan.Build(mage, mage.Stats(), SkillId.FireBall));
        var cast = Preview(mage, Fight(mage, Foe()), Command.Attack(SkillId.FireBall));
        var blast = Assert.Single(cast.Events, e => e.Kind == EventKind.Discharge);
        Assert.Equal(2 * preview.Power(Status.Burn), blast.Amount);
    }

    [Fact]
    public void TheLethalBlastCannotSpreadOrExplodeTheSameBurnAgain()
    {
        var mage = Prepared(SkillId.FireBall, Facet.Detonation);
        foreach (var node in Talents.ShortestPath(Talent.Pyre, mage.Learned)) Assert.True(mage.Learn(node));
        var state = Fight(mage, Foe(), Foe());
        state.Enemies[0].Effects.Apply(Status.Burn, 1000, 3, explosive: true);
        var result = Preview(mage, state, Command.Attack(SkillId.FireBall));
        Assert.Equal(500, result.DamageTo(0));
        Assert.Single(result.Events, e => e.Kind == EventKind.Discharge);
        Assert.Single(result.Events, e => e.Kind == EventKind.Death);
        Assert.DoesNotContain(result.Events, e => e.Kind == EventKind.Explosion);
        Assert.True(result.Next.Enemies[1].Alive);
    }
}
