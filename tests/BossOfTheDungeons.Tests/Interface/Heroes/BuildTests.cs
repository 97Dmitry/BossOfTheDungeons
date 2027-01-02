using BossOfTheDungeons.Tests.Battles;

namespace BossOfTheDungeons.Tests.Interface;

public sealed class BuildTests
{
    [Fact]
    public void WoundDescriptionsReflectTheActualAilmentAndPayment()
    {
        var hero = TrainingExamples.Veteran(CharacterClassEnum.Mage);
        foreach (var talent in new[] { Talent.WeaponSparks, Talent.PotentWounds, Talent.FractureIgnition, Talent.BurnToPoison })
            Assert.True(hero.Learn(talent));

        var panel = new Panel();
        var cauterize = SkillPlan.Build(hero, hero.Stats(), SkillId.Cauterize);
        SkillInfo.Append(panel, hero, cauterize);
        Assert.Contains(panel, line => line.Text.Contains("Снимает с героя весь яд"));
        Assert.Contains(panel, line => line.Text.Contains($"яд {cauterize.Power(Status.Poison)}/такт"));
        Assert.DoesNotContain(panel, line => line.Text.Contains("поджигает цель"));

        var paidWithLife = SkillPlan.Preview(hero, hero.Stats(), SkillId.DistillVenom, [Support.BloodPrice]);
        panel = new Panel();
        SkillInfo.Append(panel, hero, paidWithLife, [Support.BloodPrice]);
        Assert.Contains(panel, line => line.Text.Contains("При оплате жизнью обмена нет"));
        Assert.DoesNotContain(panel, line => line.Text.Contains("пробивает блок"));
    }

    [Theory]
    [InlineData(42, 16)]
    [InlineData(75, 24)]
    [InlineData(76, 16)]
    [InlineData(120, 36)]
    public void SpendingAWoundShowsTheFullPriceAndTheActualRefundBeforeConfirming(int width, int height)
    {
        foreach (var skill in new[] { SkillId.EmberWard, SkillId.DistillVenom })
        {
            bool fire = skill == SkillId.EmberWard;
            var hero = TrainingExamples.Veteran(CharacterClassEnum.Mage);
            hero.Study(skill);
            Assert.True(hero.SetSkill(2, skill));
            var enemy = Arena.Foe(life: 5000);
            if (fire) enemy.Effects.Apply(Status.Burn, 7, 1);
            else for (int i = 0; i < Effects.PoisonCap; i++) enemy.Effects.Apply(Status.Poison, i + 1, 3);
            var battle = Arena.Fight(hero, enemy);
            var before = battle.Enemies[0].Effects.Active.ToArray();
            var view = new BattleView(hero, battle, 12, 0);
            var command = Command.Attack(skill);
            int choice = view.IndexOfAction(command);
            var page = view.Build();
            Assert.Equal(fire ? "−3 м." : "−4 м.", page.Options[choice].Value);
            string spent = fire ? "поджог −1 т." : "−2 дозы яда";
            string gained = fire ? "барьер +7" : "мана +3";
            var summary = page.Details(choice).TakeWhile(l => l.Text != "Только ваше действие");
            var line = Assert.Single(summary, l => l.Text.Contains(spent));
            Assert.Contains(gained, line.Text);
            var frame = Layout.Render(page, choice, 0, width, height, false);
            var frames = Enumerable.Range(0, frame.MaxScroll + 1)
                .Select(scroll => Layout.Render(page, choice, scroll, width, height, false).Text).ToArray();
            Assert.Contains(frames, text => text.Contains(spent));
            Assert.Contains(frames, text => text.Contains(gained));
            var log = new Panel();
            var result = view.Combat.Preview(command)!;
            BattleLog.Append(log, result);
            Assert.Single(log, l => l.Text == line.Text);
            Assert.Equal(fire ? 0 : 4, result.Next.Enemies[0].Effects.Active.Count);
            Assert.Equal(before, battle.Enemies[0].Effects.Active);
        }
    }

    [Fact]
    public void FittingTheRingAndSwitchingSetsShowGuardManaWithoutPromisingARiposte()
    {
        var hero = TrainingExamples.Veteran(CharacterClassEnum.Mage);
        var ring = Uniques.Get(UniqueId.EmberRing);
        Assert.Contains(GearInfo.Compare(hero, ring, Slot.Ring1), l => l.Text.Contains("мана за защиту -3"));
        Arena.Wear(hero, ring);
        foreach (bool reserve in new[] { false, true })
        {
            if (reserve) Assert.True(hero.SwitchSkills());
            var enemy = Arena.Foe(life: 5000);
            enemy.Effects.Apply(Status.Burn, 7, 1);
            var view = new BattleView(hero, Arena.Fight(hero, enemy), 12, 0);
            int guard = view.IndexOfAction(Command.Guard);
            var page = view.Build();
            Assert.Equal("+0 м.", page.Options[guard].Value);
            Assert.Contains(page.Details(guard), l => l.Text.Contains("Кольцо углей:") && l.Text.Contains("поджог +1 т."));
        }
        var change = new Panel();
        GearInfo.Changes(change, hero, []);
        Assert.Contains(change, l => l.Text.Contains("мана за защиту +3"));
    }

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
        Assert.Contains($"+яд {plan.Power(Status.Poison)}/такт · {plan.Duration} т.", line.Text);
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
        Assert.Contains($"поджог {plan.Power(Status.Burn)}/такт", text.Text);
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
    public void TheCompactPreviewFitsTheSkillListAndLeavesEverySlotUntouched()
    {
        var hero = TrainingExamples.Veteran(CharacterClassEnum.Mage);
        hero.GuardiansDefeated = 2;
        hero.Study(SkillId.Sunder);
        hero.Study(SkillId.SteelStrike);
        Assert.True(hero.SetSkill(2, SkillId.Sunder));
        Assert.True(hero.SetSkill(3, SkillId.SteelStrike));
        var before = hero.Skills.ToArray();
        var summary = TalentPreview.Describe(hero, Talent.WeaponSparks);
        Assert.InRange(summary.Length, 1, 210);
        Assert.Contains("Огненный шар", summary);
        Assert.Equal(before, hero.Skills);
        Assert.Empty(hero.Learned);
    }

    [Theory]
    [InlineData(Ascendancy.Guardian, Discipline.ShieldBash, "Удар щитом")]
    [InlineData(Ascendancy.Breaker, Discipline.Pulse, "Сотрясение")]
    public void IronWallNamesTheExistingSourceOfFracture(Ascendancy path, Discipline talent, string name)
    {
        var hero = Arena.Hero(path == Ascendancy.Guardian ? CharacterClassEnum.Warrior : CharacterClassEnum.Rogue);
        Assert.True(hero.Specialize(path, Dungeon.BossInterval));
        hero.GuardiansDefeated = 2;
        var parent = PathTalents.Parent(path, talent);
        if (parent != Discipline.None) Assert.True(hero.Train(parent));
        Assert.True(hero.Train(talent));
        Assert.Contains(name, TalentPreview.Caution(hero, Talent.IronWall));
    }

    [Fact]
    public void TalentWarningsFollowTheActualLoadout()
    {
        var hero = Arena.Hero();
        Assert.NotNull(TalentPreview.Caution(hero, Talent.Heavy));
        Assert.NotNull(TalentPreview.Caution(hero, Talent.Corrosion));
        Assert.Null(TalentPreview.Caution(hero, Talent.Shatter));
        Arena.Wear(hero, Relic.Bell);
        Arena.Wear(hero, Relic.Salt);
        Assert.Null(TalentPreview.Caution(hero, Talent.Heavy));
        Assert.Null(TalentPreview.Caution(hero, Talent.Corrosion));
        Assert.True(hero.Link(Support.Brutality, SkillId.Sunder));
        Assert.NotNull(TalentPreview.Caution(hero, Talent.Shatter));
        Assert.True(hero.Specialize(Ascendancy.Guardian, Dungeon.BossInterval));
        Assert.Null(TalentPreview.Caution(hero, Talent.Meteor));
    }

    [Fact]
    public void MapNumbersTheShortestUnlearnedPathAndShowsExcludedChoices()
    {
        var hero = Arena.Hero();
        var panel = new Panel();
        TalentScreen.Map(panel, hero, Talent.Outbreak);
        Assert.Contains(panel, l => l.Text.Contains("Урон от состояний"));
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
