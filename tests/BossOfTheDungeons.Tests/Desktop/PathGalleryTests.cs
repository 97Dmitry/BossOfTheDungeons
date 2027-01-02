using BossOfTheDungeons.Desktop.Play;

namespace BossOfTheDungeons.Tests.Desktop;

public sealed class PathGalleryTests
{
    [Fact]
    public void EveryPathShowsItsSignatureItemAndSourcesBeforeTheCommitment()
    {
        foreach (var kind in Enum.GetValues<CharacterClassEnum>())
        {
            var run = Campaign.Start("Весна", kind, 37);
            var gallery = Growth.Path(run.Hero);
            foreach (var path in Talents.Paths(kind))
            {
                var choice = Assert.Single(gallery.Rows, c => c.Order == new Decision.Specialize(path));
                Assert.Contains(Uniques.For(path).Name, choice.Detail);
                foreach (var source in MonsterLoot.SourcesFor(path))
                    Assert.Contains(Bestiary.Get(source).Name, choice.Detail);
                Assert.NotNull(choice.Confirmation);
            }
            Assert.Empty(run.History);
            Assert.Equal(Ascendancy.None, run.Hero.Path);
        }
    }

    [Fact]
    public void TheGalleryShowsEveryTalentBeforeCommittingToThePath()
    {
        foreach (var kind in Enum.GetValues<CharacterClassEnum>())
        {
            var hero = Character.Create("Игнат", kind);
            var choices = Growth.Path(hero).Rows;
            foreach (var path in Talents.Paths(kind))
            {
                var page = choices.Single(c => c.Order == new Decision.Specialize(path));
                string overview = page.Detail;
                foreach (var branch in PathTalents.Branches(path))
                    foreach (var id in branch.Nodes)
                    {
                        page = page.Adjust!(1);
                        Assert.Contains(branch.Name, page.Detail);
                        Assert.Contains(branch.Advice, page.Detail);
                        Assert.Contains(PathTalents.Describe(id).Name, page.Detail);
                        Assert.Contains(PathTalents.Describe(id).Effect, page.Detail);
                        var other = PathTalents.Excludes(id);
                        if (other != Discipline.None)
                            Assert.Contains(PathTalents.Describe(other).Name, page.Detail);
                        Assert.NotNull(page.Confirmation);
                    }
                Assert.Equal(overview, page.Adjust!(1).Detail);
            }
            Assert.Equal(Ascendancy.None, hero.Path);
        }
    }

    [Fact]
    public void EachForkOffersEitherChoiceAndRefundingReopensBoth()
    {
        foreach (var kind in Enum.GetValues<CharacterClassEnum>())
            foreach (var path in Talents.Paths(kind))
            {
                var run = Campaign.Start("Игнат", kind, 37);
                var hero = run.Hero;
                hero.GuardiansDefeated = 4;
                Assert.True(hero.Specialize(path, Dungeon.CampaignDepth));
                foreach (var branch in PathTalents.Branches(path))
                {
                    hero.Gold = PathTalents.RefundPrice;
                    foreach (var node in branch.Nodes.Take(3)) Assert.True(run.Play(new Decision.Train(node)));
                    var before = Growth.Path(hero);
                    foreach (var id in branch.Nodes.Skip(3))
                    {
                        var choice = before.Rows.Single(c => c.Order == new Decision.Train(id));
                        Assert.Null(choice.Blocked);
                        Assert.Contains(PathTalents.Describe(PathTalents.Excludes(id)).Name, choice.Confirmation);
                        Assert.Contains(branch.Advice, choice.Detail);
                    }
                    var last = branch.Nodes[^1];
                    Assert.True(run.Play(new Decision.Train(last)));
                    var after = Growth.Path(hero);
                    var other = after.Rows.Single(c => c.Order == new Decision.Train(branch.Nodes[^2]));
                    Assert.Contains(PathTalents.Describe(last).Name, other.Blocked);
                    var refund = after.Rows.Single(c => c.Order is Decision.RefundPath);
                    Assert.Contains(PathTalents.Describe(last).Name, refund.Confirmation);
                    Assert.Contains("Останется 0 золота", refund.Confirmation);
                    Assert.True(run.Play(new Decision.RefundPath()));
                    Assert.Equal(4, hero.PathPoints);
                    Assert.Empty(hero.Disciplines);
                    Assert.Equal(path, hero.Path);
                }
            }
    }

    [Fact]
    public void TheAcrobatCanSeeWhyNeitherFinalTalentWouldTriggerAndFixTheActiveSet()
    {
        var hero = Character.Create("Лис", CharacterClassEnum.Thief);
        hero.GainExperience(10000);
        hero.GuardiansDefeated = 4;
        Assert.True(hero.Specialize(Ascendancy.Acrobat, Dungeon.CampaignDepth));
        foreach (var id in new[] { Talent.Might, Talent.Edge, Talent.Crusher, Talent.Meteor }) Assert.True(hero.Learn(id));
        foreach (var node in PathTalents.Branches(hero.Path)[0].Nodes.Take(3)) Assert.True(hero.Train(node));
        var gallery = Growth.Path(hero);
        var reaction = Assert.Single(gallery.Rows, c => c.Order == new Decision.Train(Discipline.BlindThrow));
        var critical = Assert.Single(gallery.Rows, c => c.Order == new Decision.Train(Discipline.CatchKnife));
        Assert.Contains("нет реакций", reaction.Detail);
        Assert.Contains("Метеор", critical.Detail);
        Assert.Null(reaction.Blocked);
        Assert.Null(critical.Blocked);
        Assert.True(hero.Link(Support.OnGuard, hero.Skills[0]));
        Assert.Null(PathPreview.Inspect(hero, Discipline.BlindThrow).Warning);
        Assert.Contains("Метеор", PathPreview.Inspect(hero, Discipline.CatchKnife).Warning);
        Assert.Equal(1, hero.PathPoints);
    }

    [Fact]
    public void AuraPreviewExposesManaBeforeAndAfterAndNeverSpendsIt()
    {
        var run = Campaign.Start("Искра", CharacterClassEnum.Mage, 37);
        var hero = run.Hero;
        hero.GainExperience(1000);
        int before = hero.Stats().Mana;
        var auras = Growth.Abilities(hero).Rows.Single(c => c.Name == "Аура").Open!();
        var preview = Assert.Single(auras.Rows, c => c.Order == new Decision.Attune(Aura.Miasma));
        Assert.Contains($"{before} → {before - 3}", preview.Detail);
        Assert.Equal(Aura.None, hero.ActiveSet.Aura);
        Assert.Empty(run.History);
    }
}
