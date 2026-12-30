using BossOfTheDungeons.Tests.Battles;
using BossOfTheDungeons.Tests.Progression;
using BossOfTheDungeons.Tests.Simulation;
using static BossOfTheDungeons.Domain.Abilities.DamageType;

namespace BossOfTheDungeons.Tests.Interface;

public sealed class EssenceScreenTests
{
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
