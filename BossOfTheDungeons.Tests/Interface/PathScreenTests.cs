using BossOfTheDungeons.GUI;
using BossOfTheDungeons.Tests.Simulation;

namespace BossOfTheDungeons.Tests.Interface;

public sealed class PathScreenTests
{
    [Theory]
    [InlineData(42, 16)]
    [InlineData(75, 16)]
    [InlineData(76, 16)]
    [InlineData(120, 36)]
    public void GiftsShowThreeBranchesAndConfirmSpendingAndIndependentRefunds(int width, int height)
    {
        var run = EchoCheckpoint.Before(13);
        var hero = run.Hero;
        hero.Gold = 80;
        var general = hero.Learned.ToArray();
        var term = new ScriptedTerminal("9", "1", "2", "1", "0", "3", "2", "4", "2", "5", "2",
            "1", "r", "1", "к", "2", "1", "2", "2", "2", "3", "2", "0", "0", "q")
        { Width = width, Height = height };
        int saves = 0;
        new CampScreen(new Session(run, new Menu(term), () => saves++)).Open();
        var tree = term.Frames[2];
        Assert.Contains("1→2  ·  3→4  ·  5→6", tree);
        Assert.Contains("Очки: 3", tree);
        Assert.Contains("R сброс", tree);
        foreach (var choice in PathTalents.For(hero.Path))
            Assert.Contains(PathTalents.Describe(choice).Name, tree);
        Assert.Contains("Сначала: Зарок крови", term.Frames[3]);
        Assert.Contains("Изучить за 1 очко", term.Frames[4]);
        Assert.Contains("Очки: 3", term.Frames[5]);
        Assert.Contains("Следующее очко: этаж 16", term.Frames[12]);
        Assert.Contains("Утрата: Рваная рана", term.Frames[13]);
        Assert.Contains("40 золота", term.Frames[13]);
        Assert.Equal(term.Frames[13], term.Frames[15]);
        Assert.Contains("Очки: 3", term.Frames[16]);
        Assert.True(hero.Disciplines.SetEquals([Discipline.Rend, Discipline.LastWall, Discipline.BloodOath]));
        Assert.True(hero.Learned.SetEquals(general));
        Assert.Equal(40, hero.Gold);
        Assert.Equal(7, saves);
        Assert.Equal(0, term.Remaining);
        var profile = CharacterSheet.Profile(hero);
        Assert.Contains(profile, line => line.Text.Contains("Рваная рана"));
        Assert.Contains(profile, line => line.Text.Contains("Кровавая стена"));
    }

    [Fact]
    public void AllPathsCanBeInspectedBeforeTheIrreversibleChoice()
    {
        foreach (var kind in Enum.GetValues<CharacterClassEnum>())
            foreach (var path in Talents.Paths(kind))
            {
                var panel = new Panel();
                PathScreen.Branches(panel, path);
                foreach (var choice in PathTalents.For(path))
                {
                    var node = PathTalents.Describe(choice);
                    Assert.Contains(panel, line => line.Text.Contains(node.Name) && line.Text.Contains(node.Effect));
                }
            }
    }

    [Theory]
    [InlineData(42)]
    [InlineData(75)]
    [InlineData(76)]
    [InlineData(120)]
    public void EngravingCanBePreviewedCancelledAndReplacedWithoutEquipping(int width)
    {
        var run = EchoCheckpoint.Before(9);
        var hero = run.Hero;
        hero.Shards = 8;
        var ring = new Item(ItemTypeEnum.Ring, null, 9, ItemRate.Common, []);
        hero.Inventory.Backpack.Add(ring);
        int index = hero.Inventory.Bag.Count - 1;
        var term = new ScriptedTerminal("3", "6", "0", "6", "2", "3", "1", "2", "0")
        { Width = width, Height = 16 };
        int saves = 0;
        new ForgeScreen(new Session(run, new Menu(term), () => saves++)).Open(index, Slot.Ring1);
        Assert.Contains("Нанести руну", term.Frames[0]);
        Assert.Contains("Обе руки свободны", term.Frames[1]);
        Assert.Contains("Колодец", term.Frames[2]);
        Assert.Contains("Утрата: Колодец", term.Frames[7]);
        Assert.Equal(2, saves);
        Assert.Equal(0, hero.Shards);
        Assert.Equal(ring with { Sigil = Sigil.Unarmed }, hero.Inventory.Bag[index]);
        Assert.Equal(Sigil.None, hero.Stats().ActiveSigils);
        Assert.Equal(0, term.Remaining);
    }

    [Fact]
    public void RemovingTheLastWeaponAndReservingManaExplainWhichRunesChange()
    {
        var run = EchoCheckpoint.Before(9);
        var hero = run.Hero;
        var ring = new Item(ItemTypeEnum.Ring, null, 9, ItemRate.Common, [], Sigil: Sigil.Unarmed);
        var well = ring with { Sigil = Sigil.Cistern };
        var preview = new Panel();
        GearInfo.Changes(preview, hero, [ring, well]);
        Assert.Contains(preview, x => x.Text.Contains("Включится: Пустые руки"));
        Assert.Contains(preview, x => x.Text.Contains("Включится: Колодец"));
        hero.Inventory.Backpack.Add(well);
        Assert.True(run.Play(new Decision.Equip(hero.Inventory.Bag.Count - 1, Slot.Ring1)));
        var term = new ScriptedTerminal("c", "s", "0", "0");
        new SkillScreen(new Session(run, new Menu(term), () => { })).Open();
        Assert.Contains("Погаснет: Колодец", term.Frames[2]);
        Assert.Equal(Aura.None, hero.ActiveSet.Aura);
        Assert.True(hero.Stats().Has(Sigil.Cistern));
    }

    [Theory]
    [InlineData(42)]
    [InlineData(75)]
    [InlineData(76)]
    [InlineData(120)]
    public void SetComparisonExplainsTheTwoRunesAffectedByChangingAura(int width)
    {
        var run = EchoCheckpoint.Before(9);
        var hero = run.Hero;
        foreach (var (sigil, slot) in new[] { (Sigil.Cistern, Slot.Ring1), (Sigil.Flame, Slot.Ring2) })
        {
            hero.Inventory.Backpack.Add(new Item(ItemTypeEnum.Ring, null, 9, ItemRate.Common, [], Sigil: sigil));
            Assert.True(run.Play(new Decision.Equip(hero.Inventory.Bag.Count - 1, slot)));
        }
        Assert.True(run.Play(new Decision.SwitchSkills()));
        Assert.True(run.Play(new Decision.Attune(Aura.Ward)));
        var term = new ScriptedTerminal("0") { Width = width, Height = 16 };
        int count = run.History.Count;
        SkillSets.Open(new Session(run, new Menu(term), () => { }));
        string frame = Assert.Single(term.Frames);
        Assert.Contains("Включится: Колодец", frame);
        Assert.Contains("Погаснет: Фитиль", frame);
        Assert.Equal(count, run.History.Count);
        Assert.True(hero.Stats().Has(Sigil.Flame));
    }
}
