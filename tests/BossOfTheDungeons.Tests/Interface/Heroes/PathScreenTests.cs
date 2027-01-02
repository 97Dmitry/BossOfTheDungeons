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
        var term = new ScriptedTerminal("9", "1", "2", "1", "0",
            "right", "1", "2", "2", "2", "right", "1", "2", "left", "left",
            "1", "r", "1", "к", "2", "1", "2", "2", "2", "right", "1", "2", "0", "0", "q")
        { Width = width, Height = height };
        int saves = 0;
        new CampScreen(new Session(run, new Menu(term), () => saves++)).Open();
        var tree = term.Frames[2];
        Assert.Contains("1→2→3→[4 или 5]", tree);
        Assert.Contains("Очки: 3", tree);
        Assert.Contains("R сброс", tree);
        Assert.Contains("Зарок крови", tree);
        Assert.Contains("Кровавая стена", tree);
        Assert.Contains("Рваная рана", term.Frames[6]);
        Assert.Contains("Жажда битвы", term.Frames[11]);
        Assert.Contains("Сначала: Зарок крови", term.Frames[3]);
        Assert.Contains("Изучить за 1 очко", term.Frames[4]);
        Assert.Contains("Очки: 3", term.Frames[5]);
        Assert.Contains("Следующее очко: этаж 16", term.Frames[16]);
        Assert.Contains("Утрата: Рваная рана", term.Frames[17]);
        Assert.Contains("40 золота", term.Frames[17]);
        Assert.Equal(term.Frames[17], term.Frames[19]);
        Assert.Contains("Очки: 3", term.Frames[20]);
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
    public void TheSmallestThreeBranchViewFitsEveryTalentName()
    {
        foreach (var kind in Enum.GetValues<CharacterClassEnum>())
            foreach (var path in Talents.Paths(kind))
            {
                var run = Campaign.Start("Лев", kind, 74000);
                run.Hero.GuardiansDefeated = 4;
                Assert.True(run.Hero.Specialize(path, Dungeon.CampaignDepth));
                var terminal = new ScriptedTerminal("right", "right", "0") { Width = 76, Height = 24 };
                PathScreen.Open(new Session(run, new Menu(terminal), () => Assert.Fail("Просмотр не меняет поход.")));
                foreach (string frame in terminal.Frames)
                {
                    Assert.Contains(Talents.Describe(path).Name, frame);
                    Assert.Contains("1→2→3→[4 или 5]", frame);
                    foreach (var branch in PathTalents.Branches(path))
                    {
                        Assert.Contains(branch.Name, frame);
                        foreach (var id in branch.Nodes) Assert.Contains(PathTalents.Describe(id).Name, frame);
                    }
                }
                Assert.Equal(4, run.Hero.PathPoints);
            }
    }

    [Fact]
    public void AllPathsCanBeInspectedBeforeTheIrreversibleChoice()
    {
        foreach (var kind in Enum.GetValues<CharacterClassEnum>())
            foreach (var path in Talents.Paths(kind))
            {
                var panel = new Panel();
                PathScreen.Branches(panel, path);
                foreach (var branch in PathTalents.Branches(path))
                {
                    Assert.Contains(panel, line => line.Text.Contains(branch.Name));
                    Assert.Contains(panel, line => line.Text == branch.Advice);
                }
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
