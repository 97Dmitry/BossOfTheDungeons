using BossOfTheDungeons.Desktop;
using BossOfTheDungeons.Desktop.Play;
using BossOfTheDungeons.Desktop.Rendering;
using Microsoft.Xna.Framework.Input;

namespace BossOfTheDungeons.Tests.Desktop;

public sealed class GrowthTests
{
    [Theory]
    [InlineData(80)]
    [InlineData(100)]
    [InlineData(120)]
    public void ClickingANodeOrItsLabelCannotActivateTheZoomControls(int zoom)
    {
        for (int i = 0; i < 6; i++)
        {
            var tile = TalentMap.Tile(i, zoom);
            Assert.True(TalentMap.Bounds.Contains(tile));
            Assert.False(tile.Intersects(TalentMap.Expand));
            Assert.False(tile.Intersects(TalentMap.Shrink));
            Assert.False(tile.Intersects(TalentMap.Next));
            Assert.False(tile.Intersects(TalentMap.Previous));
        }
    }

    [Fact]
    public void MagnifiedMapSelectsTheVisibleKeystoneWithoutBuyingIt()
    {
        using var session = CampaignSession.Open();
        var game = new Journey(session, 37);
        game.Confirm();
        game.Select(game.Choices.ToList().FindIndex(c => c.Name == "Таланты"));
        game.Confirm();
        var input = new Controls();
        var screen = Stage.Fit(1440, 810);
        input.Read(game, screen, new KeyboardState(Keys.OemPlus), default, true);
        input.Read(game, screen, default, new MouseState(1365, 162, 0, ButtonState.Pressed,
            ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released), true);
        Assert.Equal(new Decision.Learn(Talent.Bastion), game.Choices[game.Selected].Order);
        Assert.Empty(game.Run!.History);
    }

    [Fact]
    public void LockedKeystoneShowsTheWholeRouteAndChangingBranchesKeepsItsTier()
    {
        using var session = CampaignSession.Open();
        var game = new Journey(session, 37);
        game.Confirm();
        game.Select(game.Choices.ToList().FindIndex(c => c.Name == "Таланты"));
        game.Confirm();
        int target = game.Choices.ToList().FindIndex(c => c.Order == new Decision.Learn(Talent.Riposte));
        Assert.True(target >= 0);
        game.Select(target);
        var locked = game.Choices[target];
        Assert.Contains("Выносливость → Клёпаная сталь → Убежище → Ответный выпад", locked.Detail);
        Assert.Contains("Крепостная стена", locked.Detail);
        Assert.NotNull(locked.Blocked);
        game.Confirm();
        game.Adjust(1);
        Assert.Equal(new Decision.Learn(Talent.Shatter), game.Choices[game.Selected].Order);
        game.Adjust(-1);
        Assert.Equal(target, game.Selected);
        Assert.Empty(game.Run!.History);
        Assert.Equal(1, game.Run.Hero.Points);
    }

    [Fact]
    public void PagesIncludeLockedTrophiesTheirSourcesAndTheSelectedSlotsPrice()
    {
        var run = Campaign.Start("Искра", CharacterClassEnum.Mage, 37);
        var hero = run.Hero;
        var replace = Growth.Abilities(hero).Rows[0].Open!().Rows.Single(c => c.Name == "Заменить умение");
        var book = replace.Open!();
        var page = Assert.Single(book.Rows, c => c.Order == new Decision.SetSkill(0, SkillId.Web));
        Assert.NotNull(page.Blocked);
        foreach (var source in Grimoire.Sources(SkillId.Web)) Assert.Contains(Bestiary.Get(source).Name, page.Detail);
        hero.Study(SkillId.Web);
        var learned = Assert.Single(replace.Open!().Rows, c => c.Order == new Decision.SetSkill(0, SkillId.Web));
        Assert.Null(learned.Blocked);
        Assert.Contains("маны", learned.Detail);
        Assert.Equal(SkillId.FireBall, hero.Skills[0]);
        Assert.Empty(run.History);
    }

    [Fact]
    public void ReserveComparisonUsesEachAuraFacetAndOwnSupportWithoutSwitching()
    {
        var run = Campaign.Start("Искра", CharacterClassEnum.Mage, 37);
        var hero = run.Hero;
        hero.GainExperience(1000);
        Assert.True(run.Play(new Decision.Attune(Aura.Ember)));
        Assert.True(run.Play(new Decision.Shape(SkillId.FireBall, Facet.Grace)));
        Assert.True(run.Play(new Decision.SwitchSkills()));
        Assert.True(run.Play(new Decision.Attune(Aura.Resonance)));
        Assert.True(run.Play(new Decision.Shape(SkillId.FireBall, Facet.Tenacity)));
        Assert.True(run.Play(new Decision.Link(Support.Leech, SkillId.FireBall)));
        var comparison = Growth.Switch(hero);
        Assert.Contains("Красный уголь", comparison.Detail);
        Assert.Contains("Камертон", comparison.Detail);
        Assert.Contains("2 маны", comparison.Detail);
        Assert.Contains("5 маны", comparison.Detail);
        Assert.Contains("Стойкость", comparison.Detail);
        Assert.Contains("Лёгкость", comparison.Detail);
        Assert.Equal(2, hero.ActiveSet.Number);
        Assert.Equal(6, run.History.Count);
    }
}
