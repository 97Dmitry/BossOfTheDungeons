using BossOfTheDungeons.Tests.Simulation;

namespace BossOfTheDungeons.Tests.Interface;

public sealed class GearFocusTests
{
    [Theory]
    [InlineData("d", "f")]
    [InlineData("d", "enter")]
    [InlineData("enter", "d")]
    public void CancellingAnItemActionKeepsTheRingSlotForQuickEquip(string first, string second)
    {
        var run = Campaign.Start("Лис", CharacterClassEnum.Mage, 37);
        var gear = run.Hero.Inventory;
        var ring = new Item(ItemTypeEnum.Ring, null, 3, ItemRate.Common, []);
        gear.Backpack.Add(ring);
        Assert.True(gear.Equip(gear.Bag.Count - 1, Slot.Ring1));
        gear.Backpack.Add(ring with { });
        Assert.True(gear.Equip(gear.Bag.Count - 1, Slot.Ring2));
        int index = gear.Bag.Count;
        var replacement = ring with { Affixes = [new(ItemPropertyType.Strength, 1, 4)] };
        gear.Backpack.Add(replacement);
        var terminal = new ScriptedTerminal(first, second, "0", "e", "q");
        new GearScreen(new Session(run, new Menu(terminal), () => { })).Bag();
        Assert.Equal(new Decision.Equip(index, Slot.Ring2), Assert.Single(run.History));
        Assert.Same(replacement, gear.Equipped[Slot.Ring2]);
        Assert.Same(ring, gear.Equipped[Slot.Ring1]);
    }

    [Fact]
    public void ReorderingSimilarRingsDuringASlotFittingNeverEquipsTheNewOccupant()
    {
        var run = Campaign.Start("Лис", CharacterClassEnum.Mage, 37);
        var inventory = run.Hero.Inventory;
        var bag = inventory.Backpack;
        var first = new Item(ItemTypeEnum.Ring, null, 3, ItemRate.Common, []);
        var second = first with { };
        bag.Add(first);
        bag.Add(second);
        var terminal = new ReorderedBag(() => (bag[^2], bag[^1]) = (bag[^1], bag[^2]), "6", "1", "q");
        new GearScreen(new Session(run, new Menu(terminal), () => { })).Equipment();
        Assert.Empty(run.History);
        Assert.DoesNotContain(Slot.Ring1, inventory.Equipped.Keys);
        Assert.Same(second, bag[^2]);
        Assert.Same(first, bag[^1]);
        Assert.Contains(terminal.Keys.Frames, frame => frame.Contains("Сумка изменилась"));
    }

    [Fact]
    public void TheNewOccupantOfABagRowCannotInheritAnIncompatibleSlot()
    {
        var run = Campaign.Start("Лис", CharacterClassEnum.Mage, 37);
        var bag = run.Hero.Inventory.Backpack;
        var helmet = new Item(ItemTypeEnum.Helmet, null, 3, ItemRate.Common, []);
        bag.Add(helmet);
        bag.Add(new Item(ItemTypeEnum.Ring, null, 3, ItemRate.Common, []));
        var terminal = new ReorderedBag(() => (bag[^2], bag[^1]) = (bag[^1], bag[^2]), "c", "0", "q");
        new GearScreen(new Session(run, new Menu(terminal), () => { })).Bag();
        Assert.Empty(run.History);
        Assert.Same(helmet, bag[^1]);
        Assert.Contains("Шлем", terminal.Keys.Frames[^1]);
    }

    [Fact]
    public void EngravingListsTheConditionForEachSetBeforePayment()
    {
        var run = AtlasCheckpoint.OpenWithoutUniques(47800);
        var hero = run.Hero;
        Assert.True(hero.SwitchSkills());
        Assert.True(hero.ActiveSet.Attune(Aura.Miasma));
        hero.Inventory.Backpack.Add(new Item(ItemTypeEnum.Ring, null, 15, ItemRate.Magical,
            [new(ItemPropertyType.Life, 33, 1)]));
        Assert.True(hero.Inventory.Equip(hero.Inventory.Bag.Count - 1, Slot.Ring2));
        int index = hero.Inventory.Bag.Count;
        hero.Inventory.Backpack.Add(new Item(ItemTypeEnum.Ring, null, 3, ItemRate.Common, []));
        var terminal = new ScriptedTerminal("3", "s", "s", "s", "s", "s", "q") { Width = 120, Height = 36 };
        new ForgeScreen(new Session(run, new Menu(terminal), () => Assert.Fail("Unexpected checkpoint")))
            .Open(index, Slot.Ring2);
        Assert.Contains("Набор II · Миазмы · Руна не действует", terminal.Frames[^1]);
        Assert.Contains("Набор I · Без ауры · Руна действует", terminal.Frames[^1]);
        Assert.DoesNotContain("жизнь -", terminal.Frames[^1]);
        Assert.Equal(Sigil.None, hero.Inventory.Bag[index].Sigil);
    }

    [Fact]
    public void TransferShowsOnlyTheImprovementOverTheOriginalAffix()
    {
        var run = Campaign.Start("Лис", CharacterClassEnum.Mage, 37);
        var bag = run.Hero.Inventory.Backpack;
        bag.Clear();
        bag.Add(new Item(ItemTypeEnum.Ring, null, 15, ItemRate.Magical, [new(ItemPropertyType.Life, 9, 4)]));
        bag.Add(new Item(ItemTypeEnum.Amulet, null, 15, ItemRate.Magical, [new(ItemPropertyType.Life, 33, 1)]));
        run.Hero.Shards = TransferPlan.Cost;
        var terminal = new ScriptedTerminal("3", "1", "q") { Width = 120, Height = 36 };
        new ForgeScreen(new Session(run, new Menu(terminal), () => Assert.Fail("Unexpected checkpoint")))
            .Open(0, Slot.Ring2);
        Assert.Contains("жизнь +24", terminal.Frames[^1]);
        Assert.Equal(TransferPlan.Cost, run.Hero.Shards);
        Assert.Empty(run.History);
    }

    private sealed class ReorderedBag(Action reorder, params string[] keys) : ITerminal
    {
        public ScriptedTerminal Keys { get; } = new(keys);

        public Input Read(Page page, int selected, int scroll, bool editing = false)
        {
            var input = Keys.Read(page, selected, scroll, editing);
            if (Keys.Frames.Count == 2) reorder();
            return input;
        }
    }
}
