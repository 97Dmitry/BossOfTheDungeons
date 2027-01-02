using BossOfTheDungeons.Tests.Progression;

namespace BossOfTheDungeons.Tests.Network;

public sealed class PartySetPreviewTests
{
    [Fact]
    public void TheHostShowsFireballCostsBeforeChangingTheFacetAndListsTheExactLossesBeforeReplacement()
    {
        var run = PartyCampaign.Start(
            [new("Лев", CharacterClassEnum.Warrior), new("Ива", CharacterClassEnum.Mage)], 37);
        var mage = run.Heroes[1];
        mage.GainExperience(10000);
        mage.Study(SkillId.Web);
        var board = new PartyBoard();
        BoardChoice Find(string id) => Assert.Single(board.Choices(run, 1, section: "skills"), c => c.Id == id);
        var burst = Find("facet:FireBall:Detonation");
        Assert.True(PartyBoard.NeedsTrainingReview(burst.Id));
        var preview = board.Preview(run, 1, burst, section: "skills")!;
        Assert.Contains(preview, line => line.Contains("Сейчас") && line.Contains("−3 м."));
        Assert.Contains(preview, line => line.Contains("Выбор") && line.Contains("−4 м."));
        Assert.Contains("Расход · нет → поджог", preview);
        Assert.Null(board.Preview(run, 0, burst, section: "skills"));
        Assert.Empty(run.History);
        Assert.True(run.Play(1, burst.Decision));
        var replace = Find("set:0:Web");
        Assert.True(PartyBoard.NeedsTrainingReview(replace.Id));
        var warning = board.Preview(run, 1, replace, section: "skills")!;
        Assert.Contains(warning, line => line.Contains("Взрыв") && line.Contains("Бережливость"));
        Assert.Contains("Расход · поджог", board.Describe(run, 1, section: "skills"));
        Assert.Equal(Facet.Detonation, mage.ActiveSet.FacetOf(SkillId.FireBall));
        Assert.Single(run.History);
    }

    [Fact]
    public void SwitchingPreviewComparesEachSetsDamageAndCostWithoutChangingTheActiveSet()
    {
        var run = PartyCampaign.Start(
            [new("Лис", CharacterClassEnum.Warrior), new("Ива", CharacterClassEnum.Mage)], 37);
        var hero = run.Heroes[1];
        hero.GainExperience(10000);
        Assert.True(hero.Inventory.Unequip(Slot.Weapon1));
        Assert.True(hero.SwitchSkills());
        Assert.True(hero.ActiveSet.Attune(Aura.Miasma));
        Assert.True(hero.Link(Support.Echo, SkillId.FireBall));
        var board = new PartyBoard();
        var option = Assert.Single(board.Choices(run, 1, section: "skills"), c => c.Id == "switch");
        var lines = board.Preview(run, 1, option, section: "skills")!;
        // Unarmed mage at level 20: base 37, Thrift ×0.8, Fireball ×1.1. Echo hits twice at ×0.56.
        Assert.Contains("Набор II · Миазмы · мана 7", lines);
        Assert.Contains("Набор I · Без ауры · мана 10", lines);
        Assert.Contains(lines, line => line.Contains("Огненный шар") && line.Contains("2×18") && line.Contains("−5 м."));
        Assert.Contains(lines, line => line.Contains("Огненный шар") && line.Contains("Сила 33") && line.Contains("−3 м."));
        Assert.Equal(2, hero.ActiveSet.Number);
        Assert.Empty(run.History);
    }

    [Fact]
    public void EngravingPreviewIdentifiesWhichSetCanUseTheWell()
    {
        var run = PartyCampaignTests.AtlasStart();
        var hero = run.Heroes[1];
        Assert.True(hero.SwitchSkills());
        Assert.True(hero.ActiveSet.Attune(Aura.Miasma));
        hero.Inventory.Backpack.Add(new Item(ItemTypeEnum.Ring, null, 15, ItemRate.Magical,
            [new(ItemPropertyType.Life, 33, 1)]));
        Assert.True(hero.Inventory.Equip(hero.Inventory.Bag.Count - 1, Slot.Ring2));
        int index = hero.Inventory.Bag.Count;
        var ring = new Item(ItemTypeEnum.Ring, null, 3, ItemRate.Common, []);
        hero.Inventory.Backpack.Add(ring);
        hero.Shards = Sigils.Cost;
        string section = $"forge.{index}";
        var board = new PartyBoard();
        var option = Assert.Single(board.Choices(run, 1, section: section), c => c.Id == $"rune:{index}:Cistern");
        var lines = board.Preview(run, 1, option, section: section)!;
        Assert.Contains(lines, line => line.Contains("Набор II") && line.Contains("Руна не действует"));
        Assert.Contains(lines, line => line.Contains("Набор I ·") && line.Contains("Руна действует"));
        Assert.DoesNotContain(lines, line => line.Contains("жизнь -"));
        Assert.Same(ring, hero.Inventory.Bag[index]);
        Assert.Equal(Sigils.Cost, hero.Shards);
    }

    [Fact]
    public void TransferComparesTheTargetWithItsOwnImprintInBothRingSlots()
    {
        var run = PartyCampaign.Start(
            [new("Лис", CharacterClassEnum.Warrior), new("Ива", CharacterClassEnum.Mage)], 37);
        var hero = run.Heroes[1];
        var bag = hero.Inventory.Backpack;
        bag.Clear();
        bag.Add(new Item(ItemTypeEnum.Ring, null, 15, ItemRate.Magical, [new(ItemPropertyType.Life, 9, 4)]));
        bag.Add(new Item(ItemTypeEnum.Amulet, null, 15, ItemRate.Magical, [new(ItemPropertyType.Life, 33, 1)]));
        hero.Shards = TransferPlan.Cost;
        var board = new PartyBoard();
        var option = Assert.Single(board.Choices(run, 1, section: "forge.0"), c => c.Id == "transfer:0:1:0:0");
        var lines = board.Preview(run, 1, option, section: "forge.0")!;
        Assert.Equal(2, lines.Count(line => line.Contains("жизнь +24")));
        Assert.Equal(TransferPlan.Cost, hero.Shards);
        Assert.Empty(run.History);
    }
}
