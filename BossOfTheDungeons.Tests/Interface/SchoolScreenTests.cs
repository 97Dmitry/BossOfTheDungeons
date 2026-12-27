using BossOfTheDungeons.GUI;
using BossOfTheDungeons.Tests.Simulation;

namespace BossOfTheDungeons.Tests.Interface;

public sealed class SchoolScreenTests
{
    [Theory]
    [InlineData(42, 16)]
    [InlineData(75, 16)]
    [InlineData(76, 16)]
    [InlineData(120, 36)]
    public void GiftsShowBothForksAndConfirmOnlyTheChangedTier(int width, int height)
    {
        var run = EchoCheckpoint.Before(13);
        var hero = run.Hero;
        hero.Gold = 80;
        var term = new ScriptedTerminal("9", "1", "1", "2", "4", "2", "2", "0", "2", "2", "0", "0", "q")
        { Width = width, Height = height };
        int saves = 0;
        new CampScreen(new Session(run, new Menu(term), () => saves++)).Open();
        var school = term.Frames[2];
        Assert.Contains("Школа: 1 или 2", school);
        Assert.Contains("Мастерство: 3 или 4", school);
        foreach (var choice in Schools.For(hero.Path))
            Assert.Contains(Schools.Describe(choice).Name, school);
        Assert.Contains("Утрата: Зарок крови", term.Frames[7]);
        Assert.Contains("Рваная рана", term.Frames[7]);
        Assert.Contains("40 золота", term.Frames[7]);
        Assert.Equal(Discipline.Rend, hero.School);
        Assert.Equal(Discipline.LastWall, hero.Mastery);
        Assert.Equal(40, hero.Gold);
        Assert.Equal(3, saves);
        Assert.Equal(0, term.Remaining);
        var profile = CharacterSheet.Profile(hero);
        Assert.Contains(profile, line => line.Text.Contains("Рваная рана"));
        Assert.Contains(profile, line => line.Text.Contains("Последний рубеж"));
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
