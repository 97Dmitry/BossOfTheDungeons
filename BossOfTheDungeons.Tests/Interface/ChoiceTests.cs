using BossOfTheDungeons.GUI;

namespace BossOfTheDungeons.Tests.Interface;

public sealed class ChoiceTests
{
    [Theory]
    [InlineData(42, 16)]
    [InlineData(75, 16)]
    [InlineData(76, 16)]
    [InlineData(80, 24)]
    [InlineData(120, 36)]
    public void CampKeepsBalancesVisibleOnEverySelection(int width, int height)
    {
        var run = Start();
        run.Hero.Gold = 12452;
        run.Hero.Shards = 321;
        run.Hero.Flasks = 0;
        var page = new CampScreen(new Session(run, new Menu(new ScriptedTerminal()), () => { })).Build();
        for (int i = 0; i < page.Options.Count; i++)
        {
            var frame = Layout.Render(page, i, 0, width, height, false).Text;
            Assert.Contains("Золото 12452", frame);
            Assert.Contains("Осколки 321", frame);
            Assert.Contains("Фляга 0/3", frame);
        }
    }

    [Theory]
    [InlineData(42)]
    [InlineData(75)]
    [InlineData(76)]
    [InlineData(120)]
    public void BranchExplainsBothForksBeforeTheyAreReachable(int width)
    {
        var run = Start();
        var terminal = new ScriptedTerminal("1", "3", "4", "5", "6", "q") { Width = width, Height = 16 };
        new TalentScreen(new Session(run, new Menu(terminal), () => Assert.Fail("Открытие ветви"))).Open();
        Assert.All(terminal.Frames.Skip(1), f =>
        {
            Assert.Contains("3 или 4", f);
            Assert.Contains("5 или 6", f);
        });
        string[] excluded = ["Щитовик", "Убежище", "Ответный выпад", "Крепостная стена"];
        for (int i = 0; i < excluded.Length; i++)
            Assert.Contains("Исключит: " + excluded[i], terminal.Frames[i + 2]);
        Assert.Empty(run.History);
    }

    [Theory]
    [InlineData(42, "с")]
    [InlineData(75, "c")]
    [InlineData(76, "c")]
    [InlineData(120, "с")]
    public void CompareIsAvailableWhenBrokeAndIncludesBothOccupiedHands(int width, string compare)
    {
        var run = Enumerable.Range(1, 100).Select(Start)
            .First(r => r.Shop.Products[0].Weapon == WeaponItemTypeEnum.TwoHanded);
        var offer = run.Shop.Products[0];
        var inventory = run.Hero.Inventory;
        var blade = inventory.Equipped[Slot.Weapon1];
        var shield = new Item(ItemTypeEnum.Weapon, WeaponItemTypeEnum.Shield, 3, ItemRate.Common, []);
        inventory.Backpack.Add(shield);
        Assert.True(inventory.Equip(inventory.Bag.Count - 1, Slot.Weapon2));
        run.Hero.Gold = 0;
        var terminal = new ScriptedTerminal(compare, "0", "q") { Width = width, Height = 16 };
        int saves = 0;
        new GearScreen(new Session(run, new Menu(terminal), () => saves++)).Shop();
        Assert.Contains("C сравнить", terminal.Frames[0]);
        var sheet = terminal.Frames[1];
        foreach (var item in new[] { offer, blade, shield })
        {
            Assert.Contains(item.Name, sheet);
            Assert.Contains(item.Base.ToString(), sheet);
        }
        Assert.Equal(terminal.Frames[0], terminal.Frames[2]);
        Assert.Equal(0, saves);
        Assert.Same(shield, inventory.Equipped[Slot.Weapon2]);
        Assert.Same(offer, run.Shop.Products[0]);
    }

    [Fact]
    public void RingComparisonFollowsSelectedFingerWithoutEquippingOrPaying()
    {
        var run = Start();
        var gear = run.Hero.Inventory;
        var ring = new Item(ItemTypeEnum.Ring, null, 3, ItemRate.Common, []);
        gear.Backpack.Add(ring with { Affixes = [new(ItemPropertyType.Strength, 1, 4)] });
        gear.Backpack.Add(ring with { Affixes = [new(ItemPropertyType.Life, 5, 4)] });
        Assert.True(gear.Equip(1, Slot.Ring1));
        Assert.True(gear.Equip(1, Slot.Ring2));
        gear.Backpack.Add(ring);
        var terminal = new ScriptedTerminal("c", "d", "0", "q");
        new GearScreen(new Session(run, new Menu(terminal), () => Assert.Fail("Примерка"))).Bag();
        Assert.Contains("Кольцо титана", terminal.Frames[1]);
        Assert.DoesNotContain("Кольцо истока", terminal.Frames[1]);
        Assert.Contains("Кольцо истока", terminal.Frames[2]);
        Assert.Contains("жизнь −5", terminal.Frames[2].Replace('-', '−'));
        Assert.Same(ring, gear.Bag[^1]);
    }

    private static Campaign Start(int seed = 1) => Campaign.Start("Яр", CharacterClassEnum.Warrior, seed);
}
