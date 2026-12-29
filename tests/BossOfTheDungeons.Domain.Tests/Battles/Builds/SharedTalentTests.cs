using static BossOfTheDungeons.Tests.Battles.TrainingExamples;
using static BossOfTheDungeons.Tests.Battles.Arena;
using static BossOfTheDungeons.Domain.Heroes.Talent;

namespace BossOfTheDungeons.Tests.Battles;

public sealed class SharedTalentTests
{
    [Fact]
    public void EverySharedPointChangesAnActionOrAStatOnTheSameClass()
    {
        var missing = new List<Talent>();
        foreach (var branch in Talents.Branches)
            foreach (var node in branch.Nodes)
            {
                var untrained = Example(branch, node);
                var trained = Example(branch, node);
                foreach (var step in Talents.ShortestPath(node, trained.Learned))
                {
                    if (step != node) Assert.True(untrained.Learn(step));
                    Assert.True(trained.Learn(step));
                }
                var preview = untrained.PreviewLearning(node)!;
                Assert.Equal(trained.Stats(), preview.Stats());
                foreach (var id in trained.Skills.Append(SkillId.Basic))
                    Assert.Equal(SkillPlan.Build(trained, trained.Stats(), id), SkillPlan.Build(preview, preview.Stats(), id));
                Assert.False(untrained.Has(node));
                if (!ChangesFight(untrained, trained)) missing.Add(node);
            }
        Assert.Empty(missing);
    }

    private static Character Example(TalentBranch branch, Talent node)
    {
        var hero = Veteran(CharacterClassEnum.Warrior);
        hero.Study(SkillId.FireBall);
        hero.Study(SkillId.DoubleStrike);
        Assert.True(hero.SetSkill(1, SkillId.FireBall));
        Assert.True(hero.SetSkill(2, SkillId.DoubleStrike));
        Assert.True(hero.Link(Support.OnGuard, SkillId.DoubleStrike));
        if (node == LingeringChill)
        {
            hero.Study(SkillId.Slow);
            Assert.True(hero.SetSkill(1, SkillId.Slow));
        }
        bool dual = branch.Root == Balance || node == TwinBlades;
        bool shield = branch.Root == IronFrame || node == Shieldcraft;
        var weapon = new Item(ItemTypeEnum.Weapon, dual || shield ? WeaponItemTypeEnum.OneHanded : WeaponItemTypeEnum.TwoHanded,
            12, ItemRate.Rare, [new(ItemPropertyType.AddedMagic, 6), new(ItemPropertyType.AddedChaos, 6),
                new(ItemPropertyType.AddedHoly, 6), new(ItemPropertyType.AddedFire, 6)]);
        Wear(hero, weapon);
        if (dual) Wear(hero, weapon);
        if (shield) Wear(hero, new Item(ItemTypeEnum.Weapon, WeaponItemTypeEnum.Shield, 12, ItemRate.Common, []));
        return hero;
    }

    private static Character Mage(Talent choice)
    {
        var hero = Veteran(CharacterClassEnum.Mage);
        foreach (var id in new[] { Spark, HotCore, FireTrail, choice }) Assert.True(hero.Learn(id));
        return hero;
    }

    [Fact]
    public void FireBonusAppliesToConvertedAreaHitsAndReactionsWithoutChangingTheirTargeting()
    {
        var hero = Mage(FireLance);
        Assert.False(hero.Learn(Pyre));
        var plan = SkillPlan.Build(hero, hero.Stats(), SkillId.FireBall);
        Assert.True(plan.Area);
        Assert.Equal(DamageType.ChaosDamage, plan.Type);
        var baseHero = Veteran(CharacterClassEnum.Mage);
        foreach (var id in new[] { Spark, HotCore, FireTrail }) Assert.True(baseHero.Learn(id));
        var original = SkillPlan.Build(baseHero, baseHero.Stats(), SkillId.FireBall);
        Assert.InRange(Math.Abs(plan.Hit - original.Hit * 1.4), 0, 1.2);
        Assert.Equal(original.Power(Status.Burn), plan.Power(Status.Burn));
        Assert.True(hero.Link(Support.OnGuard, SkillId.FireBall));
        Assert.True(baseHero.Link(Support.OnGuard, SkillId.FireBall));
        var state = Fight(hero, Foe(), Foe());
        foreach (var action in new[] { Command.Attack(SkillId.FireBall, 1), Command.Guard })
        {
            var control = Play(baseHero, state, action);
            var boosted = Play(hero, state, action);
            Assert.True(boosted.DamageTo(0) > control.DamageTo(0));
            Assert.True(boosted.DamageTo(1) > control.DamageTo(1));
        }
    }

    [Fact]
    public void PyreMarksPlayerBurnsAndChainsThroughTheDeathQueue()
    {
        var hero = Mage(Pyre);
        var state = Fight(hero, Foe(life: 1000), Foe(life: 1000), Foe(life: 1000));
        var lit = Play(hero, state, Command.Attack(SkillId.FireBall)).Next;
        foreach (var foe in lit.Enemies) Assert.True(foe.Effects.Has(Status.Burn));
        lit.Enemies[0].Health = 1;
        lit.Enemies[1].Health = 105;
        lit.Enemies[2].Health = 235;
        var blast = Play(hero, lit, Command.Attack(SkillId.Basic));
        Assert.True(blast.Next.Won);
        Assert.Equal(3, blast.Events.Count(e => e.Kind == EventKind.Death));
        Assert.Equal(3, blast.Events.Count(e => e.Kind == EventKind.Explosion));
        Assert.All(lit.Enemies, foe => Assert.True(foe.Alive));
        Assert.Equal(blast.Events, Play(hero, lit, Command.Attack(SkillId.Basic)).Events);

        var otherBurn = Fight(hero, Foe(life: 1000), Foe());
        otherBurn.Enemies[0].Health = 1;
        otherBurn.Enemies[0].Effects.Apply(Status.Burn, 5, 2);
        Assert.DoesNotContain(Play(hero, otherBurn, Command.Guard).Events, e => e.Kind == EventKind.Explosion);

        foreach (var talent in new[] { Tinder, Bellows, Scorch }) Assert.True(hero.Learn(talent));
        var storm = Play(hero, state, Command.Attack(SkillId.Storm)).Next;
        Assert.All(storm.Enemies, foe => Assert.True(Assert.Single(foe.Effects.Active, e => e.Kind == Status.Burn).Explosive));
    }

    [Fact]
    public void OnlyTheWinningBurnOwnsTheExplosion()
    {
        var hero = Mage(Pyre);
        var lit = Play(hero, Fight(hero, Foe(life: 3000), Foe()), Command.Attack(SkillId.FireBall)).Next;
        var burn = Assert.Single(lit.Enemies[0].Effects.Active);
        Assert.True(burn.Explosive);
        Assert.False(lit.Enemies[0].Effects.Apply(Status.Burn, burn.Power - 1, 5));
        Assert.True(lit.Enemies[0].Effects.Apply(Status.Burn, burn.Power + 1, 1));
        lit.Enemies[0].Health = 1;
        var turn = Play(hero, lit, Command.Guard);
        Assert.Contains(turn.Events, e => e.Kind == EventKind.Death);
        Assert.DoesNotContain(turn.Events, e => e.Kind == EventKind.Explosion);
    }

    [Fact]
    public void SharedMarksStackWithTheOriginalEffectButRespectBrutality()
    {
        var hero = Veteran(CharacterClassEnum.Warrior);
        foreach (var id in new[] { Barb, SaltWound, RedFangs, VenomSac, Spores, Envenom }) Assert.True(hero.Learn(id));
        var state = Fight(hero, Foe(life: 3000));
        var attack = Command.Attack(SkillId.Sunder);
        var wounds = Play(hero, state, attack).Next.Enemies[0].Effects;
        Assert.True(wounds.Has(Status.Poison));
        Assert.True(wounds.Has(Status.Bleed));
        Assert.True(wounds.Has(Status.Fracture));
        Assert.True(hero.Link(Support.Brutality, SkillId.Sunder));
        Assert.Empty(Play(hero, state, attack).Next.Enemies[0].Effects.Active);
    }

    [Fact]
    public void FireInvestmentsSurviveReplacingFireballWithAPhysicalSkillInTheReserveSet()
    {
        var hero = Mage(FireLance);
        SkillPlan Plan() => SkillPlan.Build(hero, hero.Stats(), hero.Skills[0]);
        int fireball = Plan().Hit;
        Assert.True(hero.SwitchSkills());
        hero.Study(SkillId.Hook);
        Assert.True(hero.SetSkill(0, SkillId.Hook));
        var hook = Plan().Parts;
        Assert.True(hook.Physical > 0 && hook.Chaos > 0);
        Assert.True(hero.SwitchSkills());
        Assert.Equal(fireball, Plan().Hit);
        hero.Gold = hero.RefundCost;
        Assert.True(hero.Refund());
        Assert.True(Plan().Hit < fireball);
        Assert.True(hero.SwitchSkills());
        Assert.Equal(hook.Physical, Plan().Parts.Physical);
        Assert.Equal(0, Plan().Parts.Chaos);
    }
}
