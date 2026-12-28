using BossOfTheDungeons.GUI;
using BossOfTheDungeons.Tests.Battles;

namespace BossOfTheDungeons.Tests.Interface;

public sealed class BuildTests
{
    [Fact]
    public void FittingAnEnvenomedFireBladePredictsThePartsAndPoisonOfTheEquippedSkill()
    {
        var hero = Arena.Hero();
        var sword = new Item(ItemTypeEnum.Weapon, WeaponItemTypeEnum.OneHanded, 1, ItemRate.Magical,
            [new(ItemPropertyType.AddedFire, 3), new(ItemPropertyType.PoisonOnHit, 8)]);
        var fitting = GearInfo.Compare(hero, sword, Slot.Weapon1);
        Assert.Empty(hero.Inventory.Equipped);
        Arena.Wear(hero, sword);
        var plan = SkillPlan.Build(hero, hero.Stats(), SkillId.SteelStrike);
        var line = Assert.Single(fitting, l => l.Text.StartsWith("Стальной удар:", StringComparison.Ordinal));
        Assert.Contains($"огонь 0 → {plan.Parts.Fire}", line.Text);
        Assert.Contains($"+яд {plan.Power(Status.Poison)}/ход · {plan.Duration} х.", line.Text);
        var panel = new Panel();
        SkillInfo.Append(panel, hero, plan);
        Assert.Contains(panel, l => l.Text.Contains($"{plan.Parts.Physical} физ. + {plan.Parts.Fire} огонь"));
        Assert.Contains(panel, l => l.Text == "Основной тип: физ.");
    }

    [Fact]
    public void FittingShowsTheRequiredPathAndDoesNotPromiseTwoRingPowers()
    {
        var hero = TrainingExamples.Veteran(CharacterClassEnum.Paladin);
        var ring = Uniques.For(Ascendancy.Cantor);
        var inactive = GearInfo.Compare(hero, ring, Slot.Ring1);
        Assert.Contains(inactive, l => l.Text.Contains("Только характеристики") &&
            l.Text.Contains(Talents.Describe(Ascendancy.Cantor).Name));
        Assert.True(hero.Specialize(Ascendancy.Cantor, 4));
        Assert.Contains(GearInfo.Compare(hero, ring, Slot.Ring1), l => l.Text.Contains($"Включится: {ring.Name}"));
        Arena.Wear(hero, ring);
        var copy = GearInfo.Compare(hero, ring, Slot.Ring2);
        Assert.Contains(copy, l => l.Text.Contains("не суммируется"));
        Assert.DoesNotContain(copy, l => l.Text.Contains("Включится"));
        var remove = new Panel();
        GearInfo.Changes(remove, hero, []);
        Assert.Contains(remove, l => l.Text.Contains($"Погаснет: {ring.Name}"));
        Assert.Single(hero.Inventory.Equipped);
    }

    [Theory]
    [InlineData(CharacterClassEnum.Mage, Ascendancy.Occultist, SkillId.Plague, "По горящей цели дополнительно: яд")]
    [InlineData(CharacterClassEnum.Mage, Ascendancy.Occultist, SkillId.Plague, "По цели с изломом дополнительно: яд")]
    [InlineData(CharacterClassEnum.Rogue, Ascendancy.Breaker, SkillId.Hook, "По цели с изломом дополнительно: кровь")]
    [InlineData(CharacterClassEnum.Ranger, Ascendancy.Falconer, SkillId.Volley, "По остальным целям: кровь")]
    [InlineData(CharacterClassEnum.Shadow, Ascendancy.Assassin, SkillId.DoubleStrike, "Крит по невредимой цели: шок")]
    public void SkillDetailsShowConditionalDosesAndHits(CharacterClassEnum kind, Ascendancy path, SkillId id, string effect)
    {
        var hero = TrainingExamples.Veteran(kind);
        Assert.True(hero.Specialize(path, 4));
        Arena.Wear(hero, Uniques.For(path));
        var panel = new Panel();
        SkillInfo.Append(panel, hero, SkillPlan.Build(hero, hero.Stats(), id));
        Assert.Contains(panel, l => l.Text.Contains(effect));
    }

    [Fact]
    public void BellPreviewIncludesBothDeathConditionsAndThePriceOfTheRelic()
    {
        var hero = TrainingExamples.Veteran(CharacterClassEnum.Mage);
        Assert.True(hero.Specialize(Ascendancy.Necromancer, 4));
        hero.GuardiansDefeated = 3;
        Assert.True(hero.Train(Discipline.Infection));
        Assert.True(hero.Train(Discipline.Tithe));
        Assert.True(hero.Train(Discipline.Detonation));
        foreach (var id in new[] { Talent.Spark, Talent.HotCore, Talent.FireTrail, Talent.Pyre })
            Assert.True(hero.Learn(id));
        var bell = new Item(ItemTypeEnum.Weapon, WeaponItemTypeEnum.TwoHanded, 10, ItemRate.Legendary, [], Relic.Bell);
        var preview = GearInfo.Compare(hero, bell, hero.Inventory.PreferredSlot(bell));
        Assert.Contains(preview, l => l.Text.Contains("12 → 32%"));
        Assert.Contains(preview, l => l.Text.Contains("28 → 48%"));
        Assert.Contains(preview, l => l.Text.Contains("мана -2"));
        Assert.Empty(hero.Inventory.Equipped);
    }

    [Fact]
    public void SealPreviewShowsBothConversionsAndLeavesTheLiveSetAlone()
    {
        var hero = Arena.Hero(CharacterClassEnum.Mage);
        var preview = GearInfo.Compare(hero, Uniques.Get(UniqueId.AshSeal), Slot.Amulet);
        Assert.Contains(preview, l => l.Text.Contains("Огненный шар:") && l.Text.Contains("→ хаос"));
        Assert.Contains(preview, l => l.Text.Contains("Поджог") && l.Text.Contains("→ хаос"));
        Assert.DoesNotContain(preview, l => l.Text.Contains("Грозовая сеть:") && l.Text.Contains("→ хаос"));
        Assert.Empty(hero.Inventory.Equipped);
    }

    [Fact]
    public void DescriptionAndStrikeIncludeTheSameSpecializationAndRelicChain()
    {
        var hero = Arena.Hero(CharacterClassEnum.Mage);
        Assert.True(hero.Specialize(Ascendancy.Elementalist, Dungeon.BossInterval));
        Arena.Wear(hero, Relic.Cinder);
        var plan = SkillPlan.Build(hero, hero.Stats(), SkillId.Storm);
        var panel = new Panel();
        SkillInfo.Append(panel, hero, plan);
        var result = Arena.Play(hero, Arena.Fight(hero, Arena.Foe()), Command.Attack(SkillId.Storm));
        var effects = result.Next.Enemies[0].Effects;
        var text = Assert.Single(panel, line => line.Text.StartsWith("При попадании", StringComparison.Ordinal));
        Assert.Equal(3, effects.Active.Count);
        foreach (var effect in effects.Active)
            Assert.Contains(Labels.StatusName(effect.Kind), text.Text);
        Assert.Contains($"поджог {plan.Power(Status.Burn)}/ход", text.Text);
    }

    [Fact]
    public void CriticalAndBurningConditionsDoNotPromiseGuaranteedShocks()
    {
        var hero = Arena.Hero(CharacterClassEnum.Mage);
        hero.GainExperience(500);
        foreach (var id in new[] { Talent.Insight, Talent.Reservoir, Talent.Conductivity })
            Assert.True(hero.Learn(id));
        Arena.Wear(hero, Relic.Rod);
        var panel = new Panel();
        SkillInfo.Append(panel, hero, SkillPlan.Build(hero, hero.Stats(), SkillId.FireBall));
        Assert.DoesNotContain(panel, l => l.Text.StartsWith("При попадании", StringComparison.Ordinal) && l.Text.Contains("шок"));
        Assert.Contains(panel, l => l.Text.Contains("При крите дополнительно: шок"));
        Assert.Contains(panel, l => l.Text.Contains("По горящей цели дополнительно: шок"));

        Assert.True(hero.Link(Support.Brutality, SkillId.FireBall));
        panel.Clear();
        SkillInfo.Append(panel, hero, SkillPlan.Build(hero, hero.Stats(), SkillId.FireBall));
        Assert.Contains(panel, l => l.Text.Contains("отключено"));
        Assert.DoesNotContain(panel, l => l.Text.Contains("шок") || l.Text.Contains("поджог"));
    }

    [Fact]
    public void TryingOnSaltShowsAddedAndRemovedPoisonWithoutTouchingTheBuild()
    {
        var hero = Arena.Hero();
        var salt = new Item(ItemTypeEnum.Gloves, null, 5, ItemRate.Legendary, [], Relic.Salt);
        var replacement = new Item(ItemTypeEnum.Gloves, null, 5, ItemRate.Common, []);
        var preview = GearInfo.Compare(hero, salt, Slot.Gloves);
        Assert.Contains(preview, l => l.Text.Contains("Стальной удар:") && l.Text.Contains("+яд"));
        Assert.Empty(hero.Inventory.Equipped);
        Arena.Wear(hero, Relic.Salt);
        preview = GearInfo.Compare(hero, replacement, Slot.Gloves);
        Assert.Contains(preview, l => l.Text.Contains("Стальной удар:") && l.Text.Contains("−яд"));
        Assert.True(hero.Wears(Relic.Salt));
    }

    [Fact]
    public void TalentWarningsFollowTheActualLoadout()
    {
        var hero = Arena.Hero();
        Assert.NotNull(TalentScreen.Caution(hero, Talent.Heavy));
        Assert.NotNull(TalentScreen.Caution(hero, Talent.Corrosion));
        Assert.Null(TalentScreen.Caution(hero, Talent.Shatter));
        Arena.Wear(hero, Relic.Bell);
        Arena.Wear(hero, Relic.Salt);
        Assert.Null(TalentScreen.Caution(hero, Talent.Heavy));
        Assert.Null(TalentScreen.Caution(hero, Talent.Corrosion));
        Assert.True(hero.Link(Support.Brutality, SkillId.Sunder));
        Assert.NotNull(TalentScreen.Caution(hero, Talent.Shatter));
        Assert.True(hero.Specialize(Ascendancy.Guardian, Dungeon.BossInterval));
        Assert.Null(TalentScreen.Caution(hero, Talent.Meteor));
    }

    [Fact]
    public void MapNumbersTheShortestUnlearnedPathAndShowsExcludedChoices()
    {
        var hero = Arena.Hero();
        var panel = new Panel();
        TalentScreen.Map(panel, hero, Talent.Outbreak);
        Assert.Contains(panel, l => l.Text.Contains("Урон состояниями"));
        Assert.Contains(panel, l => l.Text == "1──2──[3│·]──[·│4]");
        Assert.All(panel, l => Assert.InRange(l.Text.Length, 1, Layout.MinimumWidth - 7));

        hero.GainExperience(500);
        foreach (var id in new[] { Talent.Blood, Talent.Alchemy, Talent.Vigor, Talent.Plates, Talent.Shieldcraft })
            Assert.True(hero.Learn(id));
        panel.Clear();
        TalentScreen.Map(panel, hero, Talent.Shelter);
        Assert.Contains(panel, l => l.Text.Contains("Здоровье и броня"));
        Assert.Contains(panel, l => l.Text == "●──●──[×│●]──[◇│◇]");
        Assert.DoesNotContain(panel, l => l.Text.Contains("путь"));
    }

    [Fact]
    public void FittingARingUsesTheActualBagIndexAndChosenHand()
    {
        var run = Campaign.Start("Грач", CharacterClassEnum.Shadow, 90);
        var bag = run.Hero.Inventory.Backpack;
        bag.Clear();
        var ring = new Item(ItemTypeEnum.Ring, null, 1, ItemRate.Common, []);
        bag.Add(ring);
        bag.Add(new Item(ItemTypeEnum.Belt, null, 2, ItemRate.Common, []));
        var second = ring with { };
        bag.Add(second);
        var terminal = new ScriptedTerminal("7", "0", "7", "1", "0");
        var session = new Session(run, new Menu(terminal), () => { });
        new GearScreen(session).Equipment();
        Assert.Equal(0, terminal.Remaining);
        Assert.Contains("Примерка", terminal.Frames[1]);
        Assert.DoesNotContain("Пояс", terminal.Frames[1]);
        Assert.Equal(new Decision.Equip(2, Slot.Ring2), Assert.Single(run.History));
        Assert.Same(second, run.Hero.Inventory.Equipped[Slot.Ring2]);
        Assert.Same(ring, bag[0]);
    }

    [Fact]
    public void AShieldCanDisplaceTheAxeAndTheSlotMenuStillAllowsUnequipping()
    {
        var run = Campaign.Start("Грач", CharacterClassEnum.Shadow, 90);
        var inventory = run.Hero.Inventory;
        inventory.Backpack.Clear();
        var axe = new Item(ItemTypeEnum.Weapon, WeaponItemTypeEnum.TwoHanded, 1, ItemRate.Common, []);
        var shield = new Item(ItemTypeEnum.Weapon, WeaponItemTypeEnum.Shield, 2, ItemRate.Common, []);
        inventory.Backpack.Add(axe);
        Assert.True(inventory.Equip(0, Slot.Weapon1));
        inventory.Backpack.Add(shield);
        var terminal = new ScriptedTerminal("10", "1", "10", "2", "0");
        new GearScreen(new Session(run, new Menu(terminal), () => { })).Equipment();
        Assert.Contains("Снимется: Секира", terminal.Frames[1]);
        Assert.Equal(0, terminal.Remaining);
        Assert.Collection(run.History,
            d => Assert.Equal(new Decision.Equip(1, Slot.Weapon2), d),
            d => Assert.Equal(new Decision.Unequip(Slot.Weapon2), d));
        Assert.Empty(inventory.Equipped);
        Assert.Equal(3, inventory.Bag.Count);
    }
}
