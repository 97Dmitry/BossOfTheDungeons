using BossOfTheDungeons.Tests.Interface;
using BossOfTheDungeons.Tests.Progression;

namespace BossOfTheDungeons.Tests.Network;

public sealed class PartyForgePreviewTests
{
    private static readonly PartyBoard Board = new();
    private static PartyCampaign Camp() => PartyCampaign.Start(
        [new("Лис", CharacterClassEnum.Warrior), new("Ива", CharacterClassEnum.Mage)], 37);

    [Fact]
    public void EquipAndForgeCompareBothSetsAndIdentifyTheDisplacedRingEvenWithoutMaterials()
    {
        var run = Camp();
        var hero = run.Heroes[1];
        hero.GainExperience(10000);
        Assert.True(hero.SwitchSkills());
        Assert.True(hero.ActiveSet.Attune(Aura.Miasma));
        hero.Shards = 0;
        var bag = hero.Inventory.Backpack;
        var old = new Item(ItemTypeEnum.Ring, null, 3, ItemRate.Common,
            [new(ItemPropertyType.Life, 5, 4)], Sigil: Sigil.Cistern);
        bag.Add(old);
        Assert.True(hero.Inventory.Equip(bag.Count - 1, Slot.Ring2));
        int index = bag.Count;
        bag.Add(ForgeItems.Ring);
        var choice = Assert.Single(Board.Choices(run, 1, section: "bag"),
            c => c.Decision == new PartyDecision.Personal(1, new Decision.Equip(index, Slot.Ring2)));
        var equipment = Board.Preview(run, 1, choice, section: "bag")!;
        Assert.Contains("Набор II · Миазмы", equipment);
        Assert.Contains("Набор I · Без ауры", equipment);
        Assert.Single(equipment, line => line == "Погаснет: Колодец");
        string section = $"forge.{index}";
        var left = Board.FittingPreview(run, 1, section, $"fit:{index}:1:temper:Ring1")!;
        var right = Board.FittingPreview(run, 1, section, $"fit:{index}:1:temper:Ring2")!;
        Assert.DoesNotContain(left, line => line.Contains(old.Name));
        Assert.Contains(right, line => line.Contains(old.Name));
        Assert.Contains(right, line => line.Contains("20%") && line.Contains("+16%"));
        Assert.Same(old, hero.Inventory.Equipped[Slot.Ring2]);
        Assert.Same(ForgeItems.Ring, bag[index]);
        Assert.Equal(0, hero.Shards);
        Assert.Equal(0, hero.EssenceCount(DamageType.FireDamage));
        Assert.Empty(run.History);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void PaymentForecastComparesEveryFittingSlotBeforeTheIrreversibleChoice(bool ring)
    {
        var run = Camp();
        var hero = run.Heroes[1];
        var item = ring ? ForgeItems.Ring : ForgeItems.Blade;
        int index = hero.Inventory.Bag.Count;
        hero.Inventory.Backpack.Add(item);
        hero.Shards = 12;
        hero.AddEssence(DamageType.FireDamage, 2);
        var section = $"forge.{index}";
        var option = Assert.Single(Board.Choices(run, 1, section: section),
            c => c.Decision is PartyDecision.Personal { Action: Decision.Temper });
        var preview = Board.Preview(run, 1, option, section: section)!;
        foreach (var slot in Inventory.Slots(item))
            Assert.Contains(preview, line => line.Contains($"Примерка · {Labels.SlotName(slot)} ·"));
        Assert.Same(item, hero.Inventory.Bag[index]);
        Assert.Equal(12, hero.Shards);
        Assert.Equal(2, hero.EssenceCount(DamageType.FireDamage));
        Assert.Empty(run.History);
    }

    [Theory]
    [InlineData(42, 16)]
    [InlineData(75, 24)]
    [InlineData(76, 16)]
    [InlineData(120, 36)]
    public void TemperingPreviewShowsPriceAndWarningBeforeScrolling(int width, int height)
    {
        var run = Camp();
        var hero = run.Heroes[1];
        string section = $"forge.{hero.Inventory.Bag.Count}";
        hero.Inventory.Backpack.Add(ForgeItems.Blade);
        hero.Shards = 12;
        hero.AddEssence(DamageType.FireDamage, 2);
        var choice = Assert.Single(Board.Choices(run, 1, section: section),
            c => c.Decision is PartyDecision.Personal { Action: Decision.Temper });
        var preview = Board.Preview(run, 1, choice, section: section);
        var view = new RoomView(run.AttemptId, 1, 0, 3, 1, Board.Describe(run, 1, section: section),
            [new(choice.Id, choice.Label)]);
        var terminal = new ScriptedTerminal("q") { Width = width, Height = height };
        new Menu(terminal).Choose(PartyTerminal.PageFor(view, null, preview));
        string frame = Assert.Single(terminal.Frames);
        Assert.Contains("12 оск.", frame);
        Assert.Contains("Закалка необратима", frame);
        Assert.Contains("Enter", frame);
        Assert.Contains("Esc", frame);
        Assert.All(frame.Split('\n'), line => Assert.True(line.Length < width));
        Assert.Empty(run.History);
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public void FittingWithoutMaterialsUsesTheChosenSlotAndBothSetsAtEveryBoundary(bool ring, bool temper)
    {
        var run = Camp();
        var hero = run.Heroes[1];
        hero.GainExperience(10000);
        Assert.True(hero.SwitchSkills());
        Assert.True(hero.ActiveSet.Attune(Aura.Miasma));
        var active = hero.ActiveSet;
        var reserve = hero.ReserveSet;
        hero.Shards = 0;
        var item = ring ? ForgeItems.Ring : ForgeItems.Blade;
        int affix = ring ? 1 : 0;
        var plan = EssencePlan.Create(item, affix, temper ? null : DamageType.HolyDamage)!;
        var bag = hero.Inventory.Backpack;
        bag.Add(item);
        var slots = Inventory.Slots(item);
        Assert.True(hero.Inventory.Equip(bag.Count - 1, slots[0]));
        var equipped = hero.Inventory.Equipped.ToArray();
        int index = bag.Count;
        bag.Add(item);
        string section = $"forge.{index}";
        var options = Board.Fittings(run, 1, section);
        Assert.Distinct(options.Select(c => c.Id));
        var payable = Board.Choices(run, 1, section: section);
        Assert.DoesNotContain(payable, c => c.Decision == new PartyDecision.Personal(1, plan.Order(index)));
        foreach (var slot in slots)
        {
            string target = temper ? "temper" : plan.Material.Type.ToString();
            var choice = Assert.Single(options, c => c.Id == $"fit:{index}:{affix}:{target}:{slot}");
            Assert.True(choice.PreviewOnly());
            Assert.DoesNotContain(payable, c => c.Id == choice.Id);
            var lines = Board.FittingPreview(run, 1, section, choice.Id)!;
            Assert.Contains(lines, line => line.Contains("Не хватает"));
            Assert.Contains(lines, line => line.Contains(temper ? "20%" : "75%"));
            Assert.Contains(lines, line => line.Contains(temper ? "Особое" : "25%"));
            var expected = new Panel();
            for (int i = 0; i < plan.Bands.Length; i++)
            {
                Add(plan.Preview(i, false));
                if (plan.Bands[i].Minimum != plan.Bands[i].Maximum) Add(plan.Preview(i, true));
            }
            void Add(Item result)
            {
                expected.Add($"Примерка · {Labels.SlotName(slot)} · {result.Affixes[affix]}");
                GearInfo.CompareForge(expected, hero, item, result, slot);
            }
            Assert.Equal(expected.Select(l => l.Text), lines.TakeLast(expected.Count));
            Assert.Contains(lines, line => line.Contains("Набор I ·"));
            Assert.Contains(lines, line => line.Contains("Набор II ·"));
            Assert.Null(Board.FittingPreview(run, 0, section, choice.Id));
            Assert.Null(Board.FittingPreview(run, 1, null, choice.Id));
            Assert.Null(Board.FittingPreview(run, 1, section, choice.Id + "x"));
            Assert.Null(Board.FittingPreview(run, 1, section, $"fit:{index}:{affix}:{target}:Helmet"));
            var view = new RoomView(run.AttemptId, 1, 0, 3, 1, Board.Describe(run, 1, section: section), [.. options]);
            Assert.True(PartyServer.Fits(new Reply(true, "Примерка", view, Guid.NewGuid(), lines)));
        }
        Assert.Equal(equipped, hero.Inventory.Equipped);
        Assert.Same(active, hero.ActiveSet);
        Assert.Same(reserve, hero.ReserveSet);
        Assert.Same(item, bag[index]);
        Assert.Equal(0, hero.Shards);
        Assert.Equal(0, hero.EssenceCount(plan.Material.Type));
        Assert.Empty(run.History);
        bag[index] = item with { TemperedAffix = affix };
        Assert.Empty(Board.Fittings(run, 1, section));
        Assert.Null(Board.FittingPreview(run, 1, section, options[0].Id));
    }

    [Fact]
    public void SelectingAFittingWithoutTheQuestionMarkStillOnlyRequestsAPreview()
    {
        var view = new RoomView(Guid.NewGuid(), 1, 0, 3, 1, [],
            [new("fit:5:1:temper:Ring2", "Примерка · Кольцо II")]);
        Assert.True(PartyTerminal.Parse(view, "3.1")!.Preview);
        Assert.True(PartyTerminal.Parse(view, "?3.1")!.Preview);
    }
}
