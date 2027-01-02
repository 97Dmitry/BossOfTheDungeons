using static BossOfTheDungeons.Tests.Battles.Arena;
using static BossOfTheDungeons.Tests.Battles.TrainingExamples;
using static BossOfTheDungeons.Domain.Heroes.Talent;

namespace BossOfTheDungeons.Tests.Battles;

public sealed class SchoolTests
{
    [Theory]
    [InlineData(Overhand, "−0,15")]
    [InlineData(Pavise, "−0,08")]
    public void TheInitiativePenaltyShowsOnlyTheMinusSign(Talent talent, string amount)
    {
        Assert.Contains($"{amount} к инициативе", Talents.Describe(talent).Effect);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void TheLancetCanTradeDamageForHealingOnlyWhenBothWoundsWerePresent(bool bleed, bool poison)
    {
        var hero = Veteran(CharacterClassEnum.Warrior);
        foreach (var id in new[] { Lancet, Basin, VeinNeedle }) Assert.True(hero.Learn(id));
        var healing = hero.PreviewLearning(Antivenom)!;
        var damage = hero.PreviewLearning(TaintedBlood)!;
        var battle = Fight(hero, Foe(life: 2000));
        battle.Life = 40;
        var target = battle.Enemies[0];
        if (bleed) target.Effects.Apply(Status.Bleed, 5, 3);
        if (poison) target.Effects.Apply(Status.Poison, 5, 3);
        var attack = Command.Attack(SkillId.Basic);
        var first = Preview(healing, battle, attack);
        var second = Preview(damage, battle, attack);
        Assert.Equal(bleed && poison, first.Next.Life > second.Next.Life);
        Assert.Equal(bleed && poison, first.DamageTo(0) < second.DamageTo(0));
        Assert.Equal(40, battle.Life);
        Assert.Equal(2000, target.Health);
        Assert.True(hero.Learn(Antivenom));
        Assert.False(hero.Learn(TaintedBlood));
        Assert.Equal(first.Events, Preview(hero, battle, attack).Events);
    }

    [Fact]
    public void AVolleyEarnsEachResourceOnceEvenWithAnEchoAndThreeTargets()
    {
        var hero = Veteran(CharacterClassEnum.Warrior);
        hero.Study(SkillId.FireBall);
        Assert.True(hero.SetSkill(1, SkillId.FireBall));
        Assert.True(hero.Link(Support.Echo, SkillId.FireBall));
        foreach (var id in new[] { HuntingBlind, CamouflageNet, HoldBreath, Crossfire, Quiver, Fletching, Broadhead, Hail })
            Assert.True(hero.Learn(id));
        var state = Fight(hero, Foe(life: 2000), Foe(life: 2000), Foe(life: 2000));
        var skill = SkillPlan.Build(hero, hero.Stats(), SkillId.FireBall);
        var cast = Command.Attack(skill.Id);
        var action = Preview(hero, state, cast);
        Assert.Equal(6, action.Events.Count(e => e.Kind == EventKind.Strike));
        Assert.Equal(2, Assert.Single(action.Events, e => e.Kind == EventKind.Mana).Amount);
        Assert.Equal(hero.Stats().Life * 8 / 100, Assert.Single(action.Events, e => e.Kind == EventKind.Barrier).Amount);
        Assert.Equal(state.Mana - skill.Cost + 2, action.Next.Mana);
        Assert.Equal(action.Events, Preview(hero, state, cast).Events);
        hero.Gold = hero.RefundCost;
        Assert.True(hero.Refund());
        Assert.DoesNotContain(Preview(hero, state, cast).Events, e => e.Kind is EventKind.Mana or EventKind.Barrier);
    }

    [Fact]
    public void AShortcutToPoisonPreservesBleedingButLeavesTheOpeningBonusUnpaid()
    {
        var hero = Veteran(CharacterClassEnum.Warrior);
        foreach (var id in new[] { Barb, SaltWound, RedFangs, BloodTrail, Spores, FirstArrow, Twinsign })
            Assert.True(hero.Learn(id));
        var armour = hero.PreviewLearning(Vigor)!.PreviewLearning(Plates)!;
        var poison = hero.PreviewLearning(Vigor)!.PreviewLearning(VenomSac)!;
        var first = SkillPlan.Build(armour, armour.Stats(), SkillId.Basic);
        var second = SkillPlan.Build(poison, poison.Stats(), SkillId.Basic);
        Assert.Equal(first.Power(Status.Bleed), second.Power(Status.Bleed));
        Assert.True(second.Power(Status.Poison) > first.Power(Status.Poison));
        Assert.Equal(25, armour.Stats().Defense.Armor - poison.Stats().Defense.Armor);
        var target = Preview(armour, Fight(armour, Foe()), Command.Attack(SkillId.Basic)).Next.Enemies[0];
        Assert.True(target.Effects.Has(Status.Bleed));
        Assert.True(target.Effects.Has(Status.Poison));
    }
}
