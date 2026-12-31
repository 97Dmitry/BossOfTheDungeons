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
