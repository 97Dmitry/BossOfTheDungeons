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
            Assert.False(tile.Intersects(TalentMap.LeftLink));
            Assert.False(tile.Intersects(TalentMap.RightLink));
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
        game.Select(game.Choices.ToList().FindIndex(c => c.Order == new Decision.Learn(Talent.Vigor)));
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
        Assert.Contains("Выносливость → Клёпаная сталь → (Убежище или Щитовик) → Ответный выпад", locked.Detail);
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
    public void NeighbourKeysFollowTheMapInBothDirectionsWithoutBuyingATalent()
    {
        using var session = CampaignSession.Open();
        var game = new Journey(session, 37);
        game.Confirm();
        game.Select(game.Choices.ToList().FindIndex(c => c.Name == "Таланты"));
        game.Confirm();
        Assert.Equal(new Decision.Learn(Talent.Might), game.Choices[game.Selected].Order);
        int start = game.BranchIndex;
        var input = new Controls();
        var screen = Stage.Fit(1280, 720);
        input.Read(game, screen, new KeyboardState(Keys.E), default, true);
        Assert.NotEqual(start, game.BranchIndex);
        input.Read(game, screen, new KeyboardState(Keys.Q), default, true);
        Assert.Equal(start, game.BranchIndex);
        input.Read(game, screen, new KeyboardState(Keys.Left), default, true);
        Assert.NotEqual(start, game.BranchIndex);
        input.Read(game, screen, new KeyboardState(Keys.Home), default, true);
        Assert.Equal(start, game.BranchIndex);
        Assert.Empty(game.Run!.History);
        Assert.Equal(1, game.Run.Hero.Points);
    }

    [Theory]
    [InlineData(1280, 720)]
    [InlineData(1920, 1080)]
    public void FollowingTheLinkFromMeteorSelectsTheSecondNodeAndOnlyConfirmationSpendsAPoint(int width, int height)
    {
        using var session = CampaignSession.Open();
        var game = new Journey(session, 37);
        game.Confirm();
        var run = game.Run!;
        run.Hero.GainExperience(1000);
        foreach (var id in new[] { Talent.Might, Talent.Edge, Talent.Crusher, Talent.Meteor })
            Assert.True(run.Play(new Decision.Learn(id)));
        int points = run.Hero.Points;
        game.Select(game.Choices.ToList().FindIndex(c => c.Name == "Таланты"));
        game.Confirm();
        game.Select(game.Choices.ToList().FindIndex(c => c.Order == new Decision.Learn(Talent.Meteor)));

        var button = TalentMap.LeftLink.Center;
        new Controls().Read(game, Stage.Fit(width, height), default, new MouseState(
            button.X * width / Stage.Width, button.Y * height / Stage.Height, 0, ButtonState.Pressed,
            ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released), true);
        var selected = game.Choices[game.Selected];
        Assert.Equal(new Decision.Learn(Talent.SawEdge), selected.Order);
        Assert.Null(selected.Blocked);
        Assert.Contains("Метеор", selected.Detail);
        Assert.Equal(points, run.Hero.Points);
        Assert.Equal(4, run.History.Count);
        game.Confirm();
        Assert.True(run.Hero.Has(Talent.SawEdge));
        Assert.False(run.Hero.Has(Talent.Temper));
        Assert.Equal(points - 1, run.Hero.Points);
        Assert.Equal(5, run.History.Count);
    }

    [Fact]
    public void PreviewWarnsThatMeteorWillDisableTheAssassinsAbility()
    {
        var run = Campaign.Start("Лис", CharacterClassEnum.Shadow, 37);
        var hero = run.Hero;
        hero.GainExperience(1000);
        Assert.True(hero.Specialize(Ascendancy.Assassin, 4));
        foreach (var id in new[] { Talent.Might, Talent.Edge, Talent.Crusher }) Assert.True(hero.Learn(id));

        var option = Assert.Single(Growth.TalentsFor(hero).Rows, c => c.Order == new Decision.Learn(Talent.Meteor));
        Assert.Null(option.Blocked);
        Assert.Contains("Ассасина", option.Detail);
        Assert.False(hero.Has(Talent.Meteor));
        Assert.Empty(run.History);
    }

    [Fact]
    public void SearchFindsAGroupsTalentsAndCancellingANewQueryRestoresTheSelection()
    {
        using var client = new GameClient(Launch.Parse(["--no-save", "--seed", "37"])!);
        client.Page.Confirm();
        client.Page.Confirm();
        client.Page.Submit("");
        var game = client.Solo!;
        game.Confirm();
        game.Select(game.Choices.ToList().FindIndex(c => c.Name == "Таланты"));
        game.Confirm();
        var input = new Controls();
        void Press(Keys key)
        {
            input.Read(client, Stage.Fit(1280, 720), new KeyboardState(key), default, true, default);
            input.BeginInput(client);
            input.Read(client, Stage.Fit(1920, 1080), default, default, true, default);
            input.BeginInput(client);
        }

        Press(Keys.F);
        foreach (char ch in "СИЛА И УДАРЫ") input.Type(ch);
        Press(Keys.S); // The key for Ы must not advance to the second result.
        Assert.Equal(new Decision.Learn(Talent.Might), game.Choices[game.Selected].Order);
        Press(Keys.Escape);
        Press(Keys.F);
        foreach (char ch in "БОЙ СО ЩИТОМ") input.Type(ch);
        Press(Keys.Down);
        Assert.Equal(new Decision.Learn(Talent.Rivets), game.Choices[game.Selected].Order);
        Press(Keys.Enter);
        Assert.Equal(Screen.Talents, game.Screen);
        Press(Keys.F);
        foreach (char ch in "выносливость") input.Type(ch);
        Press(Keys.Enter);
        Assert.Equal(Screen.Talents, game.Screen);
        Assert.Equal(new Decision.Learn(Talent.Vigor), game.Choices[game.Selected].Order);
        Press(Keys.F);
        foreach (char ch in "метеорит") input.Type(ch);
        Press(Keys.Enter);
        Press(Keys.Escape);
        Assert.Equal(Screen.Talents, game.Screen);
        Assert.Equal(new Decision.Learn(Talent.Vigor), game.Choices[game.Selected].Order);
        Assert.Empty(game.Run!.History);
    }

    [Fact]
    public void GuardiansSeeWhenIronWallAlreadyAppliesTheFractureOfShieldBash()
    {
        var hero = Character.Create("Лев", CharacterClassEnum.Warrior);
        hero.GainExperience(1000);
        hero.GuardiansDefeated = 1;
        Assert.True(hero.Specialize(Ascendancy.Guardian, 4));
        foreach (var id in new[] { Talent.IronFrame, Talent.Rivets, Talent.ShieldLine, Talent.IronWall })
            Assert.True(hero.Learn(id));

        var option = Assert.Single(Growth.Path(hero).Rows, c => c.Order == new Decision.Train(Discipline.ShieldBash));
        Assert.Null(option.Blocked);
        Assert.Contains("Железная стена", option.Detail);
        Assert.False(hero.Has(Discipline.ShieldBash));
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
