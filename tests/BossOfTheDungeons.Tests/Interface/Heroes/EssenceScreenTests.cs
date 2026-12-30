using BossOfTheDungeons.Tests.Battles;
using BossOfTheDungeons.Tests.Progression;
using BossOfTheDungeons.Tests.Simulation;
using static BossOfTheDungeons.Domain.Abilities.DamageType;

namespace BossOfTheDungeons.Tests.Interface;

public sealed class EssenceScreenTests
{
    [Theory]
    [InlineData(42)]
    [InlineData(75)]
    public void CompactFittingCyclesFromWornToCandidateAndBackWithoutMovingTheRing(int width)
    {
        var run = Campaign.Start("Искра", CharacterClassEnum.Mage, 37);
        var hero = run.Hero;
        var bag = hero.Inventory.Backpack;
        var plain = new Item(ItemTypeEnum.Ring, null, 3, ItemRate.Common, []);
        var first = plain with { Affixes = [new(ItemPropertyType.Strength, 1, 4)] };
        var second = plain with { Affixes = [new(ItemPropertyType.Life, 5, 4)] };
        bag.Add(first);
        Assert.True(hero.Inventory.Equip(bag.Count - 1, Slot.Ring1));
        bag.Add(second);
        Assert.True(hero.Inventory.Equip(bag.Count - 1, Slot.Ring2));
        bag.Add(plain);
        var snapshot = bag.ToArray();
        hero.Shards = 0;
        var terminal = new ScriptedTerminal("c", "c", "d", "с", "c", "0", "q") { Width = width, Height = 16 };
        new GearScreen(new Session(run, new Menu(terminal), () => Assert.Fail("Unexpected checkpoint"))).Bag();
        var frames = terminal.Frames;
        Assert.Contains(first.Name, frames[2]);
        Assert.DoesNotContain("ПРИМЕРКА", frames[2]);
        Assert.Contains(second.Name, frames[3]);
        Assert.Contains("ПРИМЕРКА", frames[4]);
        Assert.DoesNotContain(second.Name, frames[4]);
        Assert.Contains("жизнь -5", frames[4]);
        Assert.Contains("НАДЕТО", frames[5]);
        Assert.Contains("ПРИМЕРКА", frames[5]);
        Assert.All(frames[3..6], frame => Assert.Contains("Кольцо II", frame));
        Assert.Same(first, hero.Inventory.Equipped[Slot.Ring1]);
        Assert.Same(second, hero.Inventory.Equipped[Slot.Ring2]);
        Assert.Equal(snapshot, bag);
        Assert.Equal(0, hero.Shards);
        Assert.Equal(32, hero.Gold);
        Assert.Equal(3, hero.Flasks);
        Assert.Empty(run.History);
    }

    [Fact]
    public void RingFittingShowsTheWellOnlyForTheAuraFreeSet()
    {
        var hero = TrainingExamples.Veteran(CharacterClassEnum.Mage);
        Assert.True(hero.SwitchSkills());
        Assert.True(hero.ActiveSet.Attune(Aura.Miasma));
        var ring = new Item(ItemTypeEnum.Ring, null, 3, ItemRate.Common, [], Sigil: Sigil.Cistern);
        var lines = GearInfo.Compare(hero, ring, Slot.Ring1).Select(line => line.Text).ToArray();
        int reserve = Array.IndexOf(lines, "Набор I · Без ауры");
        Assert.Contains("Набор II · Миазмы", lines);
        Assert.True(reserve > 0);
        Assert.DoesNotContain("Включится: Колодец", lines[..reserve]);
        Assert.Contains("Включится: Колодец", lines[reserve..]);
        Assert.Contains(lines[reserve..], line => line.Contains("мана +3") && line.Contains("удары +12%"));
        Assert.Equal(Aura.Miasma, hero.ActiveSet.Aura);
        Assert.Empty(hero.Inventory.Equipped);
    }

    [Fact]
    public void SwitchingAnIdenticalBladeAtConfirmationDoesNotChargeForTheWrongItem()
    {
        var run = Campaign.Start("Искра", CharacterClassEnum.Mage, 37);
        var hero = run.Hero;
        var bag = hero.Inventory.Backpack;
        int index = bag.Count;
        bag.Add(ForgeItems.Blade);
        var replacement = ForgeItems.Blade with { };
        hero.Shards = 14;
        hero.AddEssence(FireDamage, 2);
        var terminal = new InterruptedPrompt("Закалить вещь?", () => bag[index] = replacement, "1", "6", "4", "2", "q");
        new EssenceScreen(new Session(run, new Menu(terminal), () => Assert.Fail("Unexpected checkpoint")))
            .Open(index, Slot.Weapon2);
        Assert.Same(replacement, bag[index]);
        Assert.Equal(14, hero.Shards);
        Assert.Equal(2, hero.EssenceCount(FireDamage));
        Assert.Empty(run.History);
        Assert.Contains(terminal.Keys.Frames, frame => frame.Contains("Сумка изменилась"));
    }

    [Theory]
    [InlineData("Покупка", "1")]
    [InlineData("Перековка", "2")]
    [InlineData("Разобрать", "x")]
    public void ANewDecisionInvalidatesThePendingPaymentEvenWhenTheItemDidNotMove(string prompt, string key)
    {
        var run = Campaign.Start("Лис", CharacterClassEnum.Mage, 37);
        var hero = run.Hero;
        hero.GainExperience(10000);
        hero.Gold = 100;
        hero.Inventory.Backpack.Add(ForgeItems.Blade);
        var terminal = new InterruptedPrompt(prompt, () => Assert.True(run.Play(new Decision.SwitchSkills())), key, "2", "q");
        var session = new Session(run, new Menu(terminal), () => Assert.Fail("Unexpected checkpoint"));
        if (prompt == "Покупка") new GearScreen(session).Shop();
        else if (prompt == "Разобрать") new GearScreen(session).Bag();
        else new ForgeScreen(session).Open(hero.Inventory.Bag.Count - 1, Slot.Weapon1);
        Assert.IsType<Decision.SwitchSkills>(Assert.Single(run.History));
        Assert.Same(ForgeItems.Blade, hero.Inventory.Bag[^1]);
        Assert.Equal(100, hero.Gold);
        Assert.Equal(3, hero.Shards);
    }

    [Fact]
    public void ReplacingTheDonorAtConfirmationDoesNotDestroyTheNewItem()
    {
        var run = Campaign.Start("Лис", CharacterClassEnum.Mage, 37);
        var bag = run.Hero.Inventory.Backpack;
        bag.Add(ForgeItems.Blade);
        var donor = new Item(ItemTypeEnum.Helmet, null, 15, ItemRate.Magical, [new(ItemPropertyType.Life, 15, 2)]);
        bag.Add(donor);
        run.Hero.Shards = TransferPlan.Cost;
        var terminal = new InterruptedPrompt("Закрепить свойство?", () => bag[^1] = donor with { }, "5", "2", "1", "2", "q");
        new ForgeScreen(new Session(run, new Menu(terminal), () => Assert.Fail("Unexpected checkpoint"))).Open(1, Slot.Weapon1);
        Assert.NotSame(donor, bag[^1]);
        Assert.Same(ForgeItems.Blade, bag[1]);
        Assert.Equal(TransferPlan.Cost, run.Hero.Shards);
        Assert.Empty(run.History);
    }

    [Fact]
    public void ANewRingCannotInheritAPendingRuneOrder()
    {
        var run = AtlasCheckpoint.OpenWithoutUniques(47800);
        var bag = run.Hero.Inventory.Backpack;
        var ring = new Item(ItemTypeEnum.Ring, null, 20, ItemRate.Common, []);
        bag.Add(ring);
        int start = run.History.Count;
        var terminal = new InterruptedPrompt("Нанести руну?", () => bag[^1] = ring with { }, "3", "1", "2", "q");
        new ForgeScreen(new Session(run, new Menu(terminal), () => Assert.Fail("Unexpected checkpoint")))
            .Open(bag.Count - 1, Slot.Ring2);
        Assert.NotSame(ring, bag[^1]);
        Assert.Equal(Sigil.None, bag[^1].Sigil);
        Assert.Equal(start, run.History.Count);
    }

    [Fact]
    public void ARewardCanBeTemperedOnceThenReviewedWithTheOtherSetAfterReload()
    {
        var run = AtlasCheckpoint.OpenWithoutUniques(47800);
        foreach (var slot in run.Hero.Inventory.Equipped.Keys.ToArray())
            Assert.True(run.Play(new Decision.Unequip(slot)));
        // Spend 13 shards on other gear to leave exactly 14 for the payment check.
        foreach (var order in new Decision[] { new Decision.Forge(3), new Decision.Forge(4), new Decision.Forge(8),
            new Decision.Forge(3, 0), new Decision.SwitchSkills(), new Decision.Attune(Aura.Miasma), new Decision.SwitchSkills() })
            Assert.True(run.Play(order));
        const int index = 2;
        var blade = run.Hero.Inventory.Bag[index];
        Assert.Equal(ItemRate.Rare, blade.Rarity);
        Assert.Equal(WeaponItemTypeEnum.OneHanded, blade.Weapon);
        Assert.Equal(new Modifier(ItemPropertyType.AddedFire, 10, 1), blade.Affixes[3]);
        Assert.Equal(14, run.Hero.Shards);
        Assert.Equal(2, run.Hero.EssenceCount(FireDamage));
        int start = run.History.Count;
        var file = Directory.CreateTempSubdirectory("botd-temper-");
        try
        {
            var store = new SaveStore(Path.Combine(file.FullName, "run.sqlite"));
            store.Write(run);
            using (var game = CampaignSession.Open(store))
            {
                var terminal = new ScriptedTerminal("7", "4", "6", "3", "4", "2", "enter", "enter")
                { Width = 120, Height = 36 };
                var session = new Session(game, new Menu(terminal), () => { });
                new ForgeScreen(session).Open(index, Slot.Weapon2);
                Assert.Contains("20%", terminal.Frames[4]);
                Assert.Contains("+3 урона огнём", terminal.Frames[4]);
                Assert.Contains("Набор I · Без ауры", terminal.Frames[4]);
                Assert.Contains("Набор II · Миазмы", terminal.Frames[4]);
                Assert.Contains("«Огонь» ×2 · 12 оск.", terminal.Frames[5]);
                SkillSets.Open(session);
                Assert.Equal(0, terminal.Remaining);
                Assert.Null(game.SaveError);
            }
            var restored = store.Read()!;
            var temper = new Decision.Temper(index, 3);
            Assert.Equal(new Decision[] { temper, new Decision.SwitchSkills() }, restored.History.Skip(start));
            Assert.Equal(2, restored.Hero.Shards);
            Assert.Equal(0, restored.Hero.EssenceCount(FireDamage));
            Assert.False(restored.Play(temper));
            Assert.True(restored.Play(new Decision.Equip(index, Slot.Weapon2)));
            Assert.True(restored.Play(new Decision.Venture(District.Gardens, false)));
            var review = new BattleReview(restored, restored.Encounters[^1]);
            Assert.Equal(Aura.Miasma, review.Hero.ActiveSet.Aura);
            var equipped = review.Hero.Inventory.Equipped[Slot.Weapon2];
            Assert.Equal(3, equipped.TemperedAffix);
            Assert.Equal(new Modifier(ItemPropertyType.AddedFire, 15, Modifier.ExceptionalTier), equipped.Affixes[3]);
        }
        finally
        {
            file.Delete(recursive: true);
        }
    }

    private sealed class InterruptedPrompt(string title, Action modify, params string[] keys) : ITerminal
    {
        public ScriptedTerminal Keys { get; } = new(keys);

        public Input Read(Page page, int selected, int scroll, bool editing = false)
        {
            if (page.Title == title) modify();
            return Keys.Read(page, selected, scroll, editing);
        }
    }

    [Theory]
    [InlineData(42, 16)]
    [InlineData(75, 24)]
    [InlineData(76, 16)]
    [InlineData(120, 36)]
    public void PreviewWithoutMaterialsSwitchesHandsAndShowsBothSetsWithoutChangingEither(int width, int height)
    {
        var run = Campaign.Start("Искра", CharacterClassEnum.Mage, 37);
        var hero = run.Hero;
        hero.GainExperience(10000);
        hero.Shards = 0;
        Assert.True(hero.SwitchSkills());
        Assert.True(hero.ActiveSet.Attune(Aura.Miasma));
        var original = hero.ActiveSet;
        var item = ForgeItems.Ring;
        hero.Inventory.Backpack.Add(item);
        var keys = "7 2 6 d ] ] ] ] ] ] ] ] ] ] ] ] ] ] ] ] ] ] 3 4 ] ] ] ] ] 0 0 0 0";
        var terminal = new ScriptedTerminal(keys.Split(' ')) { Width = width, Height = height };
        var session = new Session(run, new Menu(terminal), () => Assert.Fail("Unexpected checkpoint"));
        new ForgeScreen(session).Open(hero.Inventory.Bag.Count - 1, Slot.Ring1);
        Assert.Equal(0, terminal.Remaining);
        var frames = string.Join('\n', terminal.Frames);
        Assert.Contains("Кольцо I", frames);
        Assert.Contains("Кольцо II", frames);
        Assert.Contains("Набор I ·", frames);
        Assert.Contains("Набор II ·", frames);
        Assert.Contains("+70%", frames);
        Assert.Contains("+16%", frames);
        Assert.Contains("20%", frames);
        Assert.Contains("Не хватает", frames);
        Assert.Same(original, hero.ActiveSet);
        Assert.Same(item, hero.Inventory.Bag[^1]);
        Assert.Empty(run.History);
        Assert.Equal(0, run.EssenceCrafts);
    }

    [Theory]
    [InlineData(42, 16)]
    [InlineData(75, 24)]
    [InlineData(76, 16)]
    [InlineData(120, 36)]
    public void TheTwoPaymentsAndTheIrreversibleWarningMatchTheActualAmulet(int width, int height)
    {
        var run = Campaign.Start("Дозор", CharacterClassEnum.Warrior, 47134);
        var hero = run.Hero;
        hero.Shards = 27;
        hero.AddEssence(MagicalDamage, 3);
        int index = hero.Inventory.Bag.Count;
        hero.Inventory.Backpack.Add(new Item(ItemTypeEnum.Amulet, null, 24, ItemRate.Rare,
            [new(ItemPropertyType.HolyDamage, 46, 1), new(ItemPropertyType.Armor, 14, 3), new(ItemPropertyType.Mana, 1, 4)]));
        int history = run.History.Count, shards = hero.Shards, stock = hero.EssenceCount(MagicalDamage);
        int saves = 0;
        var terminal = new ScriptedTerminal("w enter 1 2 4 5 1 5 2 enter enter 1 6 3 4 1 4 2 enter".Split(' '))
        { Width = width, Height = height };
        new ForgeScreen(new Session(run, new Menu(terminal), () => saves++)).Open(index, Slot.Amulet);
        Assert.Equal(0, terminal.Remaining);
        Assert.Equal(2, saves);
        Assert.Collection(run.History.Skip(history),
            first => Assert.Equal(new Decision.Refine(index, 0, MagicalDamage), first),
            last => Assert.Equal(new Decision.Temper(index, 0), last));
        Assert.Equal(shards - 16, hero.Shards);
        Assert.Equal(stock - 3, hero.EssenceCount(MagicalDamage));
        Assert.Contains("T2: 75%", terminal.Frames[6]);
        Assert.Contains("T1: 25%", terminal.Frames[6]);
        Assert.Contains("«Магия» ×1 · 4 оск.", terminal.Frames[6]);
        Assert.Contains("Смена типа урона — раз на вещь.", terminal.Frames[6]);
        Assert.Contains("Кузня, перенос и руны", terminal.Frames[^2]);
        Assert.Contains("навсегда", terminal.Frames[^2]);
        Assert.Contains("20%: +47% → +16%", terminal.Frames[^2]);
        Assert.Contains("«Магия» ×2 · 12 оск.", terminal.Frames[^2]);
        var item = hero.Inventory.Bag[index];
        Assert.True(item.Refined);
        Assert.Equal(0, item.TemperedAffix);
        Assert.Equal(new Modifier(ItemPropertyType.MagicDamage, 70, Modifier.ExceptionalTier), item.Affixes[0]);
        var description = GearInfo.Describe(item);
        Assert.Contains(description, l => l.Text.Contains("Особое") && l.Text.Contains("+70%"));
        Assert.Contains(description, l => l.Text.Contains("Закалка №1"));
    }

    [Fact]
    public void TheProjectedWeaponIsComparedToItselfAtEveryBoundaryWithEachSetsOwnLinksAndAura()
    {
        var hero = TrainingExamples.Veteran(CharacterClassEnum.Mage);
        foreach (var point in new[] { Talent.WeaponSparks, Talent.PotentWounds, Talent.FractureIgnition, Talent.MagicToFire })
            Assert.True(hero.Learn(point));
        Assert.True(hero.ActiveSet.Shape(SkillId.FireBall, Facet.Tenacity));
        Assert.True(hero.SwitchSkills());
        Assert.True(hero.ActiveSet.Shape(SkillId.FireBall, Facet.Grace));
        Assert.True(hero.Link(Support.Echo, SkillId.FireBall));
        Assert.True(hero.ActiveSet.Attune(Aura.Miasma));
        var item = ForgeItems.Blade;
        foreach (var target in new DamageType?[] { MagicalDamage, null })
        {
            var plan = EssencePlan.Create(item, 0, target)!;
            for (int band = 0; band < plan.Bands.Length; band++)
                foreach (bool high in new[] { false, true })
                {
                    var result = plan.Preview(band, high);
                    var panel = new Panel();
                    GearInfo.CompareForge(panel, hero, item, result, Slot.Weapon2);
                    foreach (var set in new[] { hero.ActiveSet, hero.ReserveSet! })
                    {
                        SkillPlan Project(Item weapon) => SkillPlan.Preview(hero,
                            HeroStats.Calculate(hero, hero.Inventory.Preview(weapon, Slot.Weapon2), set.Aura),
                            SkillId.FireBall, set.Supports(SkillId.FireBall), set.FacetOf(SkillId.FireBall));
                        var before = Project(item);
                        var after = Project(result);
                        string heading = $"{SkillSets.Name(set)} · {Auras.Describe(set.Aura).Name}";
                        var lines = panel.SkipWhile(l => l.Text != heading)
                            .Skip(1).TakeWhile(l => l.Text != "").ToArray();
                        Assert.NotEmpty(lines);
                        if (before.Hit != after.Hit)
                            Assert.Contains(lines, l => l.Text.StartsWith("Огненный шар:", StringComparison.Ordinal)
                                && l.Text.Contains($"{before.Hit} → {after.Hit}") && l.Text.Contains(SkillInfo.Heat(after)));
                        if (before.Power(Status.Burn) != after.Power(Status.Burn))
                            Assert.Contains(lines, l => l.Text.Contains($"поджог {before.Power(Status.Burn)} → {after.Power(Status.Burn)}/такт"));
                        Assert.DoesNotContain(lines, l => l.Text.Contains("сила умений"));
                    }
                }
        }
        Assert.Empty(hero.Inventory.Equipped);
    }

    [Fact]
    public void ScoutingShowsOnlyTheChanceOnFloorsAndTheExactMaterialForBothAtlasStakes()
    {
        var run = AtlasCheckpoint.OpenWithoutUniques(47001);
        var room = new Dungeon(9, Route.Treasury, [], [Arena.Foe(EnemyKind.Oracle)]);
        var panel = new Panel();
        CampScreen.AppendThreats(panel, run.Hero, room);
        Assert.Contains(panel, l => l.Text == "Эссенция «Магия» · шанс 25%");
        panel.Clear();
        CampScreen.AppendThreats(panel, run.Hero, room with { Depth = 8 });
        Assert.DoesNotContain(panel, l => l.Text.Contains("Эссенция"));
        var terminal = new ScriptedTerminal("1", "s", "1") { Width = 120, Height = 36 };
        new AtlasScreen(new Session(run, new Menu(terminal), () => { })).Map();
        Assert.Contains("Эссенция: Физический урон", terminal.Frames[1]);
        Assert.Contains("Эссенция: Физический урон", terminal.Frames[2]);
        AtlasCheckpoint.Finish(run);
        var cargo = new ScriptedTerminal("4", "w", "0", "3", "2", "enter") { Width = 120, Height = 36 };
        Assert.True(new AtlasScreen(new Session(run, new Menu(cargo), () => { })).Continue());
        Assert.Contains("Эссенция «Физический урон»", cargo.Frames[2]);
        Assert.Contains("Эссенция: Физический урон", cargo.Frames[^1]);
        Assert.Equal(0, cargo.Remaining);
    }
}
