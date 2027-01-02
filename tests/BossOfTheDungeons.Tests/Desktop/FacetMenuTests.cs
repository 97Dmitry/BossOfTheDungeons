using BossOfTheDungeons.Desktop.Play;

namespace BossOfTheDungeons.Tests.Desktop;

public sealed class FacetMenuTests
{
    [Theory]
    [InlineData(CharacterClassEnum.Warrior, Facet.Cleave, "Цель и следующий враг", 3, Facet.OpenWound, "кровотечение", 3)]
    [InlineData(CharacterClassEnum.Mage, Facet.Firebolt, "Одна цель", 2, Facet.Detonation, "поджог", 4)]
    [InlineData(CharacterClassEnum.Shadow, Facet.Crosscut, "Последний удар по соседу", 1, Facet.VenomBurst, "одна доза яда", 3)]
    public void TheFirstSkillComparesTargetsAndWoundCostWithThrift(CharacterClassEnum kind,
        Facet redirect, string target, int price, Facet consume, string wound, int cost)
    {
        var run = Campaign.Start("Лис", kind, 37);
        var hero = run.Hero;
        hero.GainExperience(10000);
        var id = hero.Skills[0];
        var menu = Growth.Abilities(hero).Rows[0].Open!();
        var rows = menu.Rows.Single(c => c.Name == "Грани").Open!().Rows;
        var aimed = Assert.Single(rows, c => c.Order == new Decision.Shape(id, redirect));
        var spent = Assert.Single(rows, c => c.Order == new Decision.Shape(id, consume));
        Assert.Contains(target, aimed.Detail);
        Assert.Equal(price, aimed.Facet!.After!.Cost);
        Assert.Contains($"Расход · {wound}", spent.Detail);
        Assert.Equal(cost, spent.Facet!.After!.Cost);
        Assert.Equal(Facet.None, spent.Facet.Before.Facet);
        Assert.NotNull(rows[^1].Blocked);
        Assert.Empty(run.History);
    }

    [Fact]
    public void TheBookConfirmsOnlyTheLinksAndFacetThatWouldBeLostInThisSet()
    {
        var run = Campaign.Start("Ива", CharacterClassEnum.Mage, 37);
        var hero = run.Hero;
        hero.GainExperience(10000);
        hero.Study(SkillId.Web);
        Assert.True(run.Play(new Decision.Shape(SkillId.FireBall, Facet.Firebolt)));
        Assert.True(run.Play(new Decision.SwitchSkills()));
        Assert.True(run.Play(new Decision.Shape(SkillId.FireBall, Facet.Detonation)));
        var menu = Growth.Abilities(hero);
        var book = menu.Rows[0].Open!().Rows.Single(c => c.Name == "Заменить умение").Open!();
        var replacement = Assert.Single(book.Rows, c => c.Order == new Decision.SetSkill(0, SkillId.Web));
        Assert.Contains("Набор II", replacement.Confirmation);
        Assert.Contains("Взрыв", replacement.Confirmation);
        Assert.Contains("Бережливость", replacement.Confirmation);
        Assert.DoesNotContain("Огненная стрела", replacement.Confirmation);
        var free = menu.Rows.Single(c => c.Name == "Добавить умение").Open!();
        Assert.Null(Assert.Single(free.Rows, c => c.Order == new Decision.SetSkill(2, SkillId.Web)).Confirmation);
        Assert.Equal(3, run.History.Count);
    }

    [Fact]
    public void BloodPriceIsComparedInHealthAndTheFanConflictOffersNoImpossiblePlan()
    {
        var run = Campaign.Start("Ива", CharacterClassEnum.Warrior, 37);
        var hero = run.Hero;
        hero.GainExperience(10000);
        Assert.True(run.Play(new Decision.Unlink(Support.Thrift)));
        Assert.True(run.Play(new Decision.Link(Support.BloodPrice, SkillId.SteelStrike)));
        Assert.True(run.Play(new Decision.Link(Support.Fan, SkillId.SteelStrike)));
        var rows = Growth.Abilities(hero).Rows[0].Open!().Rows.Single(c => c.Name == "Грани").Open!().Rows;
        var cleave = Assert.Single(rows, c => c.Order == new Decision.Shape(SkillId.SteelStrike, Facet.Cleave));
        Assert.Contains("Веер", cleave.Blocked);
        Assert.Null(cleave.Facet!.After);
        var wound = Assert.Single(rows, c => c.Order == new Decision.Shape(SkillId.SteelStrike, Facet.OpenWound));
        Assert.Contains("здоровья", wound.Detail);
        Assert.True(wound.Facet!.Before.LifeCost > 0);
        Assert.Equal(wound.Facet.Before.LifeCost, wound.Facet.After!.LifeCost);
    }
}
