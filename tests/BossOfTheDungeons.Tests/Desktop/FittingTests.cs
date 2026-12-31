using BossOfTheDungeons.Desktop;
using BossOfTheDungeons.Desktop.Play;
using BossOfTheDungeons.Desktop.Rendering;
using BossOfTheDungeons.Tests.Progression;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace BossOfTheDungeons.Tests.Desktop;

public sealed class FittingTests
{
    [Fact]
    public void EngravingExplainsTheBonusEvenWhenOnlyTheReserveMeetsTheCondition()
    {
        var hero = Campaign.Start("Лис", CharacterClassEnum.Mage, 37).Hero;
        hero.GainExperience(10000);
        Assert.True(hero.SwitchSkills());
        Assert.True(hero.ActiveSet.Attune(Aura.Miasma));
        var ring = ForgeItems.Ring with { Sigil = Sigil.None };
        var engraving = new Fitting(hero, ring with { Sigil = Sigil.Cistern }, Slot.Ring2, "", ring);
        var page = engraving.Pages[0];
        Assert.Contains("Колодец · неактивна", page.Left.Lines);
        Assert.Contains("Колодец · активна", page.Right!.Lines);
        var rule = Sigils.Describe(Sigil.Cistern);
        var text = string.Join(" ", page.Left.Lines);
        Assert.Contains(rule.Condition, text);
        Assert.Contains(rule.Bonus, text);
        Assert.False(hero.Inventory.Equipped.ContainsKey(Slot.Ring2));
    }

    [Fact]
    public void FittingShowsOnlyTheWeaponsThatWillRemainInEachHand()
    {
        var hero = Campaign.Start("Лис", CharacterClassEnum.Warrior, 37).Hero;
        var inventory = hero.Inventory;
        var axe = ForgeItems.Blade with { Weapon = WeaponItemTypeEnum.TwoHanded };
        var shield = ForgeItems.Blade with { Weapon = WeaponItemTypeEnum.Shield, Affixes = [] };
        void Wear(Item item, Slot slot)
        {
            inventory.Backpack.Add(item);
            Assert.True(inventory.Equip(inventory.Bag.Count - 1, slot));
        }

        Wear(ForgeItems.Blade, Slot.Weapon1);
        Wear(shield, Slot.Weapon2);
        var replacement = ForgeItems.Blade with { Level = 21 };
        var sword = new Fitting(hero, replacement, Slot.Weapon1, "");
        Assert.Same(replacement, sword.Preview(Slot.Weapon1));
        Assert.Same(shield, sword.Preview(Slot.Weapon2));
        var both = new Fitting(hero, axe, Slot.Weapon1, "");
        Assert.Same(axe, both.Preview(Slot.Weapon1));
        Assert.Null(both.Preview(Slot.Weapon2));
        Assert.Same(shield, inventory.Equipped[Slot.Weapon2]);

        Wear(axe, Slot.Weapon1);
        var left = new Fitting(hero, replacement, Slot.Weapon2, "");
        Assert.Null(left.Preview(Slot.Weapon1));
        Assert.Same(replacement, left.Preview(Slot.Weapon2));
        Assert.Same(axe, inventory.Equipped[Slot.Weapon1]);
    }

    private static void Open(Journey game, string label)
    {
        int index = game.Choices.ToList().FindIndex(c => c.Name == label);
        Assert.True(index >= 0, label);
        game.Select(index);
        game.Confirm();
    }

    private static MouseState Mouse(Point p, bool down) =>
        new(p.X, p.Y, 0, down ? ButtonState.Pressed : ButtonState.Released, 0, 0, 0, 0);

    [Fact]
    public void DroppingARingOnTheSecondSlotWaitsForConfirmationBeforeEquipping()
    {
        var run = Campaign.Start("Лис", CharacterClassEnum.Mage, 37);
        run.Hero.Inventory.Backpack.Add(ForgeItems.Ring);
        using var session = CampaignSession.InMemory(run);
        var game = new Journey(session, 37);
        Open(game, "Снаряжение");
        var input = new Controls();
        var bounds = Stage.Fit(1440, 810);
        input.Read(game, bounds, default, Mouse(Stage.Option(1).Center, true), true);
        input.Read(game, bounds, default, Mouse(new(881, 200), true), true);
        input.Read(game, bounds, default, Mouse(new(1300, 320), false), true);
        Assert.Equal(new Decision.Equip(1, Slot.Ring2), game.Choices[game.Selected].Order);
        Assert.Empty(run.History);
        Assert.False(run.Hero.Inventory.Equipped.ContainsKey(Slot.Ring2));
        game.Confirm();
        Assert.Same(ForgeItems.Ring, run.Hero.Inventory.Equipped[Slot.Ring2]);
        Assert.Single(run.History);
    }

    [Fact]
    public void ADragConsumesConfirmationAndAResizeDoesNotChangeTheSlot()
    {
        var run = Campaign.Start("Лис", CharacterClassEnum.Mage, 37);
        run.Hero.Inventory.Backpack.Add(ForgeItems.Ring);
        using var session = CampaignSession.InMemory(run);
        var game = new Journey(session, 37);
        Open(game, "Снаряжение");
        var input = new Controls();
        var bounds = Stage.Fit(1440, 810);
        input.Read(game, bounds, default, Mouse(Stage.Option(1).Center, true), true);
        input.Read(game, bounds, new KeyboardState(Keys.Enter), Mouse(new(1110, 234), true), true);
        Assert.Empty(run.History);
        input.Read(game, Stage.Fit(720, 405), default, Mouse(new(555, 117), false), true);
        Assert.Equal(new Decision.Equip(1, Slot.Ring2), game.Choices[game.Selected].Order);
        Assert.Empty(run.History);
    }

    [Fact]
    public void EachTemperRollHasOneRowForBothSetsAndBackRestoresTheDetailsAndSlot()
    {
        var run = Campaign.Start("Лис", CharacterClassEnum.Mage, 37);
        run.Hero.GainExperience(10000);
        Assert.True(run.Hero.SwitchSkills());
        run.Hero.Inventory.Backpack.Add(ForgeItems.Ring);
        using var session = CampaignSession.InMemory(run);
        var game = new Journey(session, 37);
        Open(game, "Кузня");
        game.Select(1);
        game.Adjust(1);
        game.Compare(1);
        game.Confirm();
        Open(game, "2. Закалка");
        Assert.Equal(3, game.Choices.Count(c => c.Fitting != null));
        Assert.All(game.Choices.SkipLast(1), row =>
        {
            Assert.Equal(Slot.Ring2, row.Fitting!.Slot);
            Assert.NotNull(row.Fitting.Pages[0].Right);
        });
        game.Back();
        game.Back();
        Assert.Equal(1, game.Selected);
        Assert.Equal(1, game.FitPage);
        Assert.Equal(Slot.Ring2, game.Choices[1].Fitting!.Slot);
        Assert.Empty(run.History);
    }

    [Fact]
    public void ChangingTheSlotCannotRevalidateAReplacedItem()
    {
        var run = Campaign.Start("Лис", CharacterClassEnum.Mage, 37);
        var bag = run.Hero.Inventory.Backpack;
        bag.Add(ForgeItems.Ring);
        using var session = CampaignSession.InMemory(run);
        var game = new Journey(session, 37);
        Open(game, "Снаряжение");
        game.Select(1);
        var copy = ForgeItems.Ring with { };
        bag[1] = copy;
        game.Adjust(1);
        game.Confirm();
        Assert.Empty(run.History);
        Assert.Same(copy, bag[1]);
        Assert.Equal(Screen.Camp, game.Screen);
        Assert.NotNull(game.Notice);
    }

    [Fact]
    public void ReplacingTheBladeAfterTheLastPreviewCannotTemperItsTwin()
    {
        var run = Campaign.Start("Лис", CharacterClassEnum.Mage, 37);
        var hero = run.Hero;
        var bag = hero.Inventory.Backpack;
        bag.Add(ForgeItems.Blade);
        hero.Shards = 14;
        hero.AddEssence(DamageType.FireDamage, 2);
        using var session = CampaignSession.InMemory(run);
        var game = new Journey(session, 37);
        Open(game, "Кузня");
        game.Select(1);
        game.Confirm();
        Open(game, "1. Закалка");
        Open(game, "Начать ковку");
        Assert.Equal(Screen.Confirmation, game.Screen);
        var copy = ForgeItems.Blade with { };
        bag[1] = copy;
        Open(game, "Подтвердить");
        Assert.Equal(14, hero.Shards);
        Assert.Equal(2, hero.EssenceCount(DamageType.FireDamage));
        Assert.Same(copy, bag[1]);
        Assert.Empty(run.History);
    }

    [Fact]
    public void ANewDecisionInvalidatesTheShopEvenIfItsStockHasNotMoved()
    {
        var run = Campaign.Start("Лис", CharacterClassEnum.Mage, 37);
        run.Hero.GainExperience(10000);
        run.Hero.Gold = 200;
        using var session = CampaignSession.InMemory(run);
        var game = new Journey(session, 37);
        Open(game, "Лавка");
        game.Select(game.Choices.ToList().FindIndex(c => c.Order is Decision.Buy));
        Assert.IsType<Decision.Buy>(game.Choices[game.Selected].Order);
        Assert.True(run.Play(new Decision.SwitchSkills()));
        game.Confirm();
        Assert.Equal(200, run.Hero.Gold);
        Assert.IsType<Decision.SwitchSkills>(Assert.Single(run.History));
    }
}
