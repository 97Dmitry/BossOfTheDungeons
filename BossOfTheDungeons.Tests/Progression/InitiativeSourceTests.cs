using BossOfTheDungeons.GUI;
using static BossOfTheDungeons.Units.Talent;

namespace BossOfTheDungeons.Tests.Progression;

public sealed class InitiativeSourceTests
{
    [Theory]
    [InlineData(CharacterClassEnum.Warrior, 9f)]
    [InlineData(CharacterClassEnum.Paladin, 9f)]
    [InlineData(CharacterClassEnum.Mage, 9.5f)]
    [InlineData(CharacterClassEnum.ShadowMage, 9.5f)]
    [InlineData(CharacterClassEnum.Rogue, 10f)]
    [InlineData(CharacterClassEnum.Ranger, 10.5f)]
    [InlineData(CharacterClassEnum.Thief, 11f)]
    [InlineData(CharacterClassEnum.Shadow, 11f)]
    public void InitialBarrierAndCurrentBarrierAreDifferentInputs(CharacterClassEnum kind, float speed)
    {
        var hero = Campaign.Start("Шаг", kind, 15).Hero;
        Assert.Equal(speed, hero.Stats().Initiative);
        hero.GainExperience(1000);
        foreach (var node in new[] { Fleet, SteadyStride, BarrierStride })
            Assert.True(hero.Learn(node));
        var stats = hero.Stats();
        Assert.Equal(speed + (stats.Barrier > 0 ? .8f : .3f), stats.Initiative);
        Assert.Equal(speed + .3f, stats.InitiativeAt(0));
        Assert.Equal(speed + .8f, stats.InitiativeAt(1));
        Assert.Equal(25, stats.SlowResistance);
        Assert.Equal(Initiative.Calculate(speed + .8f, 15), stats.InitiativeAt(1, 20));
        Assert.False(hero.Learn(LightStep));
    }

    [Fact]
    public void AShieldCancelsLightStepAndHasteOnlyReducesHitStrength()
    {
        var hero = Campaign.Start("Шаг", CharacterClassEnum.Rogue, 15).Hero;
        hero.GainExperience(1000);
        foreach (var node in new[] { Fleet, SteadyStride, LightStep })
            Assert.True(hero.Learn(node));
        var shield = new Item(ItemTypeEnum.Weapon, WeaponItemTypeEnum.Shield, 1, ItemRate.Common, []);
        Assert.Equal(10.3f, HeroStats.Calculate(hero, [shield]).Initiative);
        Assert.Equal(10.8f, hero.Stats().Initiative);
        var before = SkillPlan.Build(hero, hero.Stats(), SkillId.Hook);
        var candidate = hero.PreviewLearning(Haste)!;
        Assert.Equal(11.8f, candidate.Stats().Initiative);
        Assert.True(hero.Learn(Haste));
        Assert.Equal(candidate.Stats(), hero.Stats());
        var after = SkillPlan.Build(hero, hero.Stats(), SkillId.Hook);
        Assert.InRange(after.Hit, before.Hit * .85 - 1, before.Hit * .85 + 1);
        Assert.Equal(before.AilmentBase, after.AilmentBase);
        Assert.False(hero.Learn(LingeringChill));
    }

    [Theory]
    [InlineData(SkillId.Slow, 3, 90, 20, false)]
    [InlineData(SkillId.HeavyAir, 5, 60, 10, true)]
    public void SlowingSpellsArePaidAndRespectBothTalentAndBrutality(SkillId id, int mana,
        int power, int percent, bool area)
    {
        var run = Campaign.Start("Стужа", CharacterClassEnum.Mage, 4);
        var hero = run.Hero;
        Assert.True(run.Play(new Decision.BuySkill(id)));
        Assert.Equal(2, hero.Gold);
        Assert.True(run.Play(new Decision.SetSkill(1, id)));
        var plan = SkillPlan.Build(hero, hero.Stats(), id);
        Assert.Equal(DamageType.MagicalDamage, plan.Type);
        Assert.Equal((mana, power, percent, area, 2000),
            (plan.Cost, Skill.Get(id).Percent, plan.SlowPercent, plan.Area, plan.SlowDuration));
        hero.GainExperience(1000);
        foreach (var node in new[] { Fleet, SteadyStride, LightStep, LingeringChill })
            Assert.True(run.Play(new Decision.Learn(node)));
        var multiple = SkillPlan.Preview(hero, hero.Stats(), id, [Support.Echo]);
        Assert.Equal((2, percent, 2500), (multiple.Hits, multiple.SlowPercent, multiple.SlowDuration));
        Assert.True(run.Play(new Decision.Link(Support.Echo, id)));
        var opening = Combat.Open(hero, Battles.Arena.Fight(hero, Battles.Arena.Foe(), Battles.Arena.Foe()), run.Seed);
        var combat = new Combat(hero, opening, run.Seed);
        var preview = combat.Preview(Command.Attack(id))!;
        Assert.All(opening.Enemies, enemy => Assert.Empty(enemy.Slows.Active));
        Assert.Equal(area ? 2 : 1, preview.Events.Count(e => e.Kind == EventKind.Slowed));
        var committed = combat.Commit(Command.Attack(id))!;
        var slow = new Slow(percent, opening.Time + 2500);
        Assert.Equal(slow, Assert.Single(preview.Next.Enemies[0].Slows.Active));
        Assert.Equal(slow, Assert.Single(committed.Next.Enemies[0].Slows.Active));
        Assert.Equal(area ? percent : 0, committed.Next.Enemies[1].Slows.Percent);
        var blocked = SkillPlan.Preview(hero, hero.Stats(), id, [Support.Brutality]);
        Assert.Equal((0, 0), (blocked.SlowPercent, blocked.SlowDuration));
        var description = new Panel();
        SkillInfo.Append(description, hero, blocked);
        Assert.DoesNotContain(description, line => line.Text.Contains("инициатив"));
    }

    [Fact]
    public void BootSuffixCannotTransferOffBootsAndThePreviewMatchesItsTier()
    {
        var run = Campaign.Start("Шаг", CharacterClassEnum.Ranger, 7);
        var hero = run.Hero;
        var dice = new Dice(107);
        var boots = new Item(ItemTypeEnum.Boots, null, 24, ItemRate.Common, []);
        var tiers = new HashSet<int>();
        for (int i = 0; i < 500; i++)
        {
            var donor = ItemGenerator.Generate(dice, 24, ItemRate.Rare, ItemTypeEnum.Boots, tactical: true);
            var speed = donor.Affixes.SingleOrDefault(m => m.Stat == ItemPropertyType.Initiative);
            if (speed == null || !tiers.Add(speed.Tier)) continue;
            var options = TransferPlan.Options(boots, donor);
            var upgrade = Assert.Single(options, p => p.Result.Affixes[0].Stat == speed.Stat);
            Assert.True(upgrade.Result.Affixes[0].Bound);
            var armor = boots with { Type = ItemTypeEnum.Armor };
            Assert.DoesNotContain(TransferPlan.Options(armor, donor), p => p.Source == upgrade.Source);
            Assert.Empty(TransferPlan.Options(boots, donor with { TemperedAffix = 0 }));
            float expected = 10.5f + (5 - speed.Tier) * .25f;
            var panel = GearInfo.Compare(hero, upgrade.Result, Slot.Boots);
            Assert.Contains(panel, line => line.Text.Contains($"инициатива 10,50 → {TacticalInfo.Speed(expected)}"));
            Assert.Equal(10.5f, hero.Stats().Initiative);
            Assert.Equal(expected, HeroStats.Calculate(hero, [upgrade.Result]).Initiative);
        }
        Assert.Equal([1, 2, 3, 4], tiers.Order());
    }

    [Fact]
    public void OldRulesRejectNewSkillsAndTalentsWithoutSpendingAnything()
    {
        var run = Campaign.Start("Шаг", CharacterClassEnum.Paladin, 9, tactical: false);
        Assert.False(run.Play(new Decision.Learn(Fleet)));
        Assert.Null(run.Hero.PreviewLearning(Fleet));
        foreach (var id in new[] { SkillId.Slow, SkillId.HeavyAir })
        {
            Assert.False(run.Play(new Decision.BuySkill(id)));
            Assert.False(run.Play(new Decision.SetSkill(0, id)));
        }
        Assert.Equal(32, run.Hero.Gold);
        Assert.Empty(run.History);
    }
}
