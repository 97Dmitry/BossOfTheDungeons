using BossOfTheDungeons.Desktop.Play;
using BossOfTheDungeons.Tests.Interface;
using BossOfTheDungeons.Tests.Persistence;
using BossOfTheDungeons.Tests.Progression;
using BossOfTheDungeons.Tests.Simulation;

namespace BossOfTheDungeons.Tests.Desktop;

public sealed class ModeTests
{
    private static void Pick(Journey game, string label) =>
        Pick(game, game.Choices.ToList().FindIndex(c => c.Name == label));

    private static void Pick(Journey game, int index)
    {
        Assert.True(index >= 0, $"No choice on {game.Screen} · {game.Title}");
        game.Select(index);
        Assert.Equal(index, game.Selected);
        Assert.Null(game.Choices[index].Blocked);
        game.Confirm();
    }

    private static void Play(Journey game, Decision decision)
    {
        int count = game.Run!.History.Count;
        if (decision is Decision.Act { Command: var command })
        {
            if (command.TargetsEnemy()) game.Aim(command.Target);
            if (command.Kind == ActionKind.Interrupt) game.Interrupt();
            else if (command.Kind == ActionKind.Empower) game.Empower();
        }
        int index = game.Choices.ToList().FindIndex(c => c.Order == decision);
        Assert.True(index >= 0, $"Missing {decision} on {game.Screen} · {game.Title} at {count}");
        Pick(game, index);
        if (game.Screen == Screen.Confirmation) Pick(game, 1);
        Assert.Equal(count + 1, game.Run.History.Count);
        Assert.Equal(decision, game.Run.History[^1]);
        if (game.Screen == Screen.Loot) game.Confirm();
    }

    // Follow the reference player's accepted decisions using real menus. Neither
    // sessions nor campaign state are mutated by the navigation helper.
    private static void Prepare(Journey game, Decision decision)
    {
        var hero = game.Run!.Hero;
        switch (decision)
        {
            case Decision.Learn: Pick(game, "Таланты"); break;
            case Decision.Specialize or Decision.Train: Pick(game, "Путь героя"); break;
            case Decision.Equip gear:
                Pick(game, "Снаряжение");
                game.Select(gear.Index);
                if (game.Choices[game.Selected].Order != gear) game.Adjust(1);
                break;
            case Decision.Unequip: Pick(game, "Герой"); Pick(game, "Снять вещь"); break;
            case Decision.Inscribe rune:
                Pick(game, "Кузня");
                Pick(game, rune.Index);
                Pick(game, "Начертать руну");
                break;
            case Decision.Refine refine:
                Pick(game, "Кузня");
                Pick(game, refine.Index);
                string name = Essence.All.Single(e => e.Type == refine.Damage).Name;
                Pick(game, $"{refine.Affix + 1}. Замена · {name}");
                break;
            case Decision.Temper temper:
                Pick(game, "Кузня");
                Pick(game, temper.Index);
                Pick(game, $"{temper.Affix + 1}. Закалка");
                break;
            case Decision.Shape shape:
                Pick(game, "Умения");
                Pick(game, Skill.Get(shape.Skill).Name);
                Pick(game, "Грани");
                break;
            case Decision.Carry: Pick(game, "Оберег"); break;
            case Decision.Venture trip when game.Screen == Screen.Camp:
                Pick(game, Atlas.Describe(trip.District).Name);
                if (trip.District != District.Heart) Pick(game, "Обычный");
                break;
            case Decision.Buy: Pick(game, "Лавка"); break;
            case Decision.BuySkill: Pick(game, "Лавка"); Pick(game, "Книги умений"); break;
            case Decision.Trade trade: Pick(game, "Лавка"); Pick(game, trade.Salvage ? "Разобрать" : "Продать"); break;
            case Decision.SetSkill skill:
                Pick(game, "Умения");
                if (skill.Index == hero.Skills.Count) Pick(game, "Добавить умение");
                else { Pick(game, skill.Index); Pick(game, "Заменить умение"); }
                break;
            case Decision.Unlink or Decision.Link:
                var id = decision is Decision.Unlink unlink ? hero.Links[unlink.Support] : ((Decision.Link)decision).Skill;
                Pick(game, "Умения");
                Pick(game, Skill.Get(id).Name);
                Pick(game, "Связи");
                break;
        }
    }

    [Theory]
    [InlineData(CharacterClassEnum.Warrior, 104)]
    [InlineData(CharacterClassEnum.Shadow, 105)]
    [InlineData(CharacterClassEnum.Mage, 105)]
    [InlineData(CharacterClassEnum.ShadowMage, 104)]
    [InlineData(CharacterClassEnum.Rogue, 107)]
    [InlineData(CharacterClassEnum.Thief, 104)]
    [InlineData(CharacterClassEnum.Paladin, 104)]
    [InlineData(CharacterClassEnum.Ranger, 104)]
    public void EveryClassCanPlayTheEntireCampaignAndEchoThroughDesktopMenus(CharacterClassEnum kind, int seed)
    {
        var build = ClassBuilds.For(kind, Talents.Paths(kind)[0]);
        var source = new Expedition(kind, seed, Strategy.Tactical, build).Play(training: Training.Path);
        Assert.Equal(CampaignState.Completed, source.State);
        using var session = CampaignSession.Open();
        var game = new Journey(session, seed) { HeroName = source.Hero.Name };
        Pick(game, (int)kind);
        foreach (var decision in source.History)
        {
            Prepare(game, decision);
            Play(game, decision);
            if (game.Screen == Screen.Battle) Assert.Equal(Dungeon.Region(game.Run!.DisplayDepth), game.Title);
        }
        var actual = game.Run!;
        Assert.Equal(Screen.Completed, game.Screen);
        Assert.Equal(Dungeon.FinalDepth, actual.Cleared);
        Assert.Equal(source.History, actual.History);
        Assert.Equal(source.Hero.Gold, actual.Hero.Gold);
        Assert.Equal(source.Hero.Shards, actual.Hero.Shards);
        Assert.Equal(source.Hero.Stats(), actual.Hero.Stats());
        Assert.Equal(source.ElapsedTicks, actual.ElapsedTicks);
        Assert.Equal(source.LastTurn!.Events, actual.LastTurn!.Events);
        Play(game, new Decision.OpenAtlas());
        Assert.Equal(Screen.Camp, game.Screen);
        Pick(game, "Литейная");
        Pick(game, "Обычный");
        Play(game, new Decision.Venture(District.Foundry, false));
        Assert.Equal(Screen.Battle, game.Screen);
        Assert.Equal("Литейная", game.Title);
    }

    [Theory]
    [InlineData(RunMode.OneLife, ChallengeId.None)]
    [InlineData(RunMode.Challenge, ChallengeId.NoFlask)]
    [InlineData(RunMode.Challenge, ChallengeId.SelfReliant)]
    public void ModesUseTheRulesInTheJournalAndReviewCannotReplaceThem(RunMode mode, ChallengeId challenge)
    {
        var store = new MemoryCampaignStore();
        using var session = CampaignSession.Open(store);
        var game = new Journey(session, 37) { HeroName = "Лис" };
        var rules = new RunRules(mode, challenge);
        game.NewRun(rules);
        game.Confirm();
        Assert.Equal(rules, game.Run!.Rules);
        Pick(game, "Лавка");
        Assert.NotNull(game.Choices.Single(c => c.Name == "Молитвы").Blocked);
        game.Back();
        Play(game, new Decision.Enter(Route.Shelter));
        if (rules.NoFlask)
            Assert.NotNull(game.Choices.Single(c => c.Order == new Decision.Act(Command.Flask)).Blocked);
        Play(game, new Decision.Act(Command.Attack(SkillId.Basic)));
        var run = store.Read()!;
        Assert.Equal(rules, run.Rules);
        int saves = store.CheckpointAttempts;
        game.Review(readOnly: true);
        game.Confirm();
        Assert.Equal(Screen.Review, game.Screen);
        Assert.NotNull(game.Choices[0].Replay);
        Assert.Equal(run.LastTurn!.Events, game.Choices[0].Replay!.Result.Events);
        var original = game.Choices[0].Replay;
        game.Adjust(1);
        Assert.Contains("Вариант", game.Choices[0].Detail);
        Assert.Same(original, game.Choices[0].Replay);
        game.NewRun();
        Assert.Equal(Screen.Review, game.Screen);
        game.Back();
        game.Back();
        Assert.True(game.Exiting);
        Assert.Equal(saves, store.CheckpointAttempts);
    }

    [Theory]
    [InlineData(ChallengeId.NoFlask)]
    [InlineData(ChallengeId.SelfReliant)]
    public void TheLastMoveOfAChallengeStopsAtItsOwnGoal(ChallengeId challenge)
    {
        var expected = ModeReplayTests.Won(challenge);
        var run = expected.Restart();
        foreach (var decision in expected.History.SkipLast(1)) Assert.True(run.Play(decision));
        using var session = CampaignSession.InMemory(run);
        var game = new Journey(session, -1);
        Play(game, expected.History[^1]);
        Assert.Equal(Screen.Victory, game.Screen);
        Assert.DoesNotContain(game.Choices, choice => choice.Order != null);
        Assert.Equal(expected.Cleared, run.Cleared);
        Pick(game, "Повторить поход");
        game.Confirm();
        Assert.Equal(expected.Seed, game.Run!.Seed);
        Assert.Equal(expected.Rules, game.Run.Rules);
        Assert.Empty(game.Run.History);
    }

    [Fact]
    public void OneLifeOnlyOffersTheBreachAndDeathEndsTheRun()
    {
        var reference = AtlasCheckpoint.Open();
        var run = Campaign.Start(reference.Hero.Name, reference.Hero.Class, reference.Seed, new RunRules(RunMode.OneLife));
        foreach (var decision in reference.History) Assert.True(run.Play(decision));
        using var session = CampaignSession.InMemory(run);
        var game = new Journey(session, run.Seed);
        Pick(game, "Литейная");
        Pick(game, "Обычный");
        var order = new Decision.Venture(District.Foundry, true);
        Assert.Equal(order, Assert.Single(game.Choices).Order);
        do
        {
            Play(game, order);
            while (game.Screen == Screen.Battle)
                Play(game, new Decision.Act(Command.Attack(SkillId.Basic, game.Target)));
        } while (game.Screen == Screen.Crossroads);
        Assert.Equal(Screen.Defeat, game.Screen);
        Assert.Equal(CampaignState.Fallen, run.State);
    }

    [Fact]
    public void PrayerAndContractSelectionOnlySpendOnConfirmation()
    {
        var run = EchoCheckpoint.Before();
        using var session = CampaignSession.InMemory(run);
        var game = new Journey(session, 0);
        Pick(game, "Контракты");
        Pick(game, "Три тропы");
        var sign = EchoContract.Options(ContractKind.Pilgrimage).First();
        Play(game, sign);
        Assert.Equal(sign, run.Contract!.Order);
        Pick(game, "Лавка");
        Pick(game, "Молитвы");
        Play(game, new Decision.BuyPrayer(Prayer.Protection));
        int count = run.History.Count;
        game.Adjust(1);
        Assert.Equal(Prayer.Protection, game.Choices[0].Order!.ChosenPrayer);
        game.Confirm();
        Assert.Equal(Screen.Confirmation, game.Screen);
        game.Confirm();
        Assert.Equal(count, run.History.Count);
        Assert.Equal(1, run.Hero.Count(Prayer.Protection));
        Play(game, new Decision.Enter(Route.Shelter) { Prayer = Prayer.Protection });
        Assert.Equal(Prayer.Protection, run.Battle!.Prayer);
        Assert.Equal(0, run.Hero.Count(Prayer.Protection));
    }

    [Fact]
    public void AdvancedForgeComparesBothSlotsAndDoesNotChargeForPreviewOrCancel()
    {
        var run = Campaign.Start("Лис", CharacterClassEnum.Mage, 37);
        run.Hero.Inventory.Backpack.Add(ForgeItems.Ring);
        run.Hero.GainExperience(10000);
        Assert.True(run.Hero.SwitchSkills());
        Assert.True(run.Hero.ActiveSet.Attune(Aura.Miasma));
        using var session = CampaignSession.InMemory(run);
        var game = new Journey(session, 37);
        Pick(game, "Кузня");
        Pick(game, 1);
        Pick(game, "2. Закалка");
        Assert.Contains("Первое кольцо", game.Choices[0].Detail);
        Assert.Contains("Особое", game.Choices[0].Detail);
        game.Adjust(1);
        Assert.All(game.Choices.SkipLast(1), row => Assert.Contains("Второе кольцо", row.Detail));
        Assert.Contains("Набор 1", game.Choices[1].Detail);
        Assert.Contains("Набор 2", game.Choices[0].Detail);
        Assert.NotNull(game.Choices[^1].Blocked);
        Assert.Contains("20%", game.Choices[^2].Name);
        Assert.Empty(run.History);
        Assert.Same(ForgeItems.Ring, run.Hero.Inventory.Bag[1]);
        game.Back();
        game.Back();
        game.Back();
        Assert.Equal(Screen.Camp, game.Screen);
        Pick(game, "Лавка");
        Pick(game, "Разобрать");
        Pick(game, 1);
        Assert.Equal(Screen.Confirmation, game.Screen);
        game.Confirm();
        Assert.Empty(run.History);
        Assert.Equal(3, run.Hero.Shards);
    }

    [Fact]
    public void ConfirmedTemperingIdentifiesTheSealedPropertyAndSpendsExactlyOnce()
    {
        var run = Campaign.Start("Лис", CharacterClassEnum.Mage, 37);
        run.Hero.Inventory.Backpack.Add(ForgeItems.Ring);
        var plan = EssencePlan.Create(ForgeItems.Ring, 1, null)!;
        run.Hero.AddEssence(plan.Material.Type, plan.Units);
        run.Hero.Shards = plan.Shards;
        using var session = CampaignSession.InMemory(run);
        var game = new Journey(session, 37);
        Pick(game, "Кузня");
        Pick(game, 1);
        Pick(game, "2. Закалка");
        Pick(game, "Начать ковку");
        Assert.Empty(run.History);
        Assert.Equal(Screen.Confirmation, game.Screen);
        Pick(game, "Подтвердить");
        Assert.Equal(Screen.Loot, game.Screen);
        Assert.Contains("Закалка №2", game.Choices[0].Detail);
        Assert.Contains("Кузня закрыта", game.Choices[0].Detail);
        Assert.Equal(0, run.Hero.Shards);
        Assert.Equal(0, run.Hero.EssenceCount(plan.Material.Type));
        game.Confirm();
        Pick(game, "Кузня");
        Assert.NotNull(game.Choices[1].Blocked);
        Assert.Equal(new Decision.Temper(1, 1), Assert.Single(run.History));
    }

    [Fact]
    public void AtlasForkCanChangeSetsAndBankTheSameCargoAfterReload()
    {
        var run = AtlasCheckpoint.Open();
        var store = new MemoryCampaignStore();
        int expected;
        using (var session = CampaignSession.InMemory(run))
        {
            var game = new Journey(session, run.Seed);
            Pick(game, "Таланты Атласа");
            Play(game, new Decision.LearnAtlas(AtlasTalent.Supplies));
            Pick(game, "Солёные сады");
            Pick(game, "Прямой");
            Play(game, new Decision.Venture(District.Gardens, false, new AtlasRoute(Direct: true)));
            Finish(game);
            Assert.Equal(Screen.Crossroads, game.Screen);
            Assert.Equal(AtlasRoute.AlarmCost, run.Atlas!.Alarm);
            Assert.DoesNotContain(game.Choices, c => c.Name == "Лавка");
            expected = run.Hero.Gold + run.Atlas.Cargo.Gold;
            Play(game, new Decision.SwitchSkills());
            Assert.Equal(Screen.Crossroads, game.Screen);
            store.Write(run);
        }
        using var restored = CampaignSession.Open(store);
        var copy = new Journey(restored, -1);
        Assert.Equal(Screen.Crossroads, copy.Screen);
        Play(copy, new Decision.Extract());
        Assert.Equal(Screen.Camp, copy.Screen);
        Assert.Equal(expected, copy.Run!.Hero.Gold);
        Assert.Equal(ReturnKind.Extracted, store.Read()!.Atlas!.LastReturn!.Kind);
        Pick(copy, "Хроника");
        Pick(copy, "Открытия");
        Pick(copy, "Механики");
        Assert.Contains(copy.Choices, choice => choice.Name == DiscoveryGuide.Mechanic(EventKind.EnemyMove).Name);
        copy.Back();
        copy.Back();
        Pick(copy, "Последние походы");
        Assert.Single(copy.Choices);
    }

    [Theory]
    [InlineData(CharacterClassEnum.Warrior, Ascendancy.Inquisitor, true, 40000)]
    [InlineData(CharacterClassEnum.Shadow, Ascendancy.Raider, true, 77000)]
    [InlineData(CharacterClassEnum.Mage, Ascendancy.Necromancer, false, 77001)]
    [InlineData(CharacterClassEnum.Rogue, Ascendancy.Swashbuckler, false, 77001)]
    [InlineData(CharacterClassEnum.Thief, Ascendancy.Pickpocket, false, 77001)]
    [InlineData(CharacterClassEnum.Ranger, Ascendancy.Falconer, false, 77000)]
    [InlineData(CharacterClassEnum.ShadowMage, Ascendancy.Alchemist, true, 77006, District.Gardens, District.Foundry)]
    [InlineData(CharacterClassEnum.Paladin, Ascendancy.Templar, false, 77002, District.Foundry, District.Observatory)]
    public void ThreeAtlasCirclesAndEveryRulerUnlockTheArchiveAchievement(
        CharacterClassEnum kind, Ascendancy path, bool second, int seed,
        District first = District.Foundry, District next = District.Gardens)
    {
        // Each fixture starts at the end of Echo. Follow the reference decisions
        // through all three circles, including resupply and forge choices.
        var (a, b) = BuildPairs.For(kind, path);
        var reference = new Expedition(kind, seed, Strategy.Tactical, (second ? b : a).Plan)
        {
            IgnoreUniques = true,
            Forge = new ForgeStrategy()
        };
        var source = reference.Play(training: Training.Path);
        var run = AtlasVoyages.Copy(source);
        AtlasVoyages.Sail(source, new(), peril: true, refit: reference.Refit);
        Assert.True(source.Atlas!.Complete);
        using var session = CampaignSession.InMemory(run);
        var game = new Journey(session, run.Seed);
        foreach (var order in source.History.Skip(run.History.Count))
        {
            Prepare(game, order);
            Play(game, order);
        }
        Assert.Equal(source.History, run.History);
        Assert.Equal(source.Hero.Stats(), run.Hero.Stats());
        Assert.Equal(source.Hero.Gold, run.Hero.Gold);
        Assert.Equal(source.Hero.Shards, run.Hero.Shards);
        Assert.Equal(Atlas.LastRank, run.Atlas!.Crowns);
        Pick(game, "Четыре правителя");
        var third = Enum.GetValues<District>().Single(d => d != first && d != next && d != District.Heart);
        foreach (var district in new[] { first, next, third, District.Heart })
        {
            Play(game, new Decision.Trial(district));
            Assert.Equal(Atlas.Describe(district).Name, game.Title);
            Finish(game);
            if (district != District.Heart) Assert.Equal(Screen.Crossroads, game.Screen);
        }
        Assert.Equal(Screen.Camp, game.Screen);
        Assert.True(run.Atlas!.TrialComplete);
        Assert.Contains(Achievement.FourRulers, RunBook.Empty.Record(run).Achievements);
        game.Review();
        game.Confirm();
        Assert.Equal(run.LastTurn!.Events, game.Choices[0].Replay!.Result.Events);
    }

    private static void Finish(Journey game)
    {
        var run = game.Run!;
        while (run.Battle is { } battle)
            Play(game, new Decision.Act(Expedition.Move(run.Hero, battle, run.Seed, Strategy.Tactical,
                interrupt: true, empower: true)));
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("corrupt")]
    [InlineData("party")]
    [InlineData("book")]
    public void ArchiveCannotWriteToMissingOrIncompatibleSlots(string slot)
    {
        var directory = Directory.CreateTempSubdirectory("botd-archive-");
        try
        {
            var path = Path.Combine(directory.FullName, "run.sqlite");
            var store = new SaveStore(path);
            if (slot == "corrupt") File.WriteAllText(path, "not a database");
            if (slot == "party")
                store.CreateNetwork(NetworkJournal.Start(NetworkJournalJson.Instance,
                    PartyCampaign.Start([new("Лис", CharacterClassEnum.Rogue), new("Волк", CharacterClassEnum.Warrior)], 1)));
            if (slot is "party" or "book")
                store.WriteChronicle(RunBook.Empty.Record(Campaign.Start("Лис", CharacterClassEnum.Mage, 7)));
            var bytes = File.Exists(path) ? File.ReadAllBytes(path) : null;
            using (var session = CampaignSession.Open(store))
            {
                var game = new Journey(session, 37);
                game.Archive();
                Assert.Equal(Screen.Archive, game.Screen);
                Assert.DoesNotContain(game.Choices, choice => choice.OnAccept != null);
                if (slot is "party" or "book")
                {
                    Pick(game, "Последние походы");
                    var only = Assert.Single(game.Choices);
                    Assert.Null(only.OnAccept);
                    Assert.Null(only.Order);
                    game.Confirm();
                    Assert.Equal(Screen.Archive, game.Screen);
                }
                game.Back();
                Assert.True(game.Exiting);
                Assert.Null(game.Run);
                Assert.True(session.Flush());
            }
            if (bytes == null) Assert.False(File.Exists(path));
            else Assert.Equal(bytes, File.ReadAllBytes(path));
        }
        finally { directory.Delete(recursive: true); }
    }

    [Fact]
    public void ArchiveRepeatPreservesRulesAndNeedsExplicitReplacement()
    {
        var store = new MemoryCampaignStore();
        using var session = CampaignSession.Open(store);
        var rules = new RunRules(RunMode.OneLife);
        Assert.True(session.Start("Лис", CharacterClassEnum.Rogue, 6, rules));
        Assert.True(session.Start("Сова", CharacterClassEnum.Shadow, 7, replace: true));
        var game = new Journey(session, -1);
        Pick(game, "Хроника");
        Assert.DoesNotContain(game.Choices, c => c.Name == "Очистить хронику");
        game.Archive();
        Pick(game, "Очистить хронику");
        game.Confirm();
        Assert.Equal(2, store.ReadChronicle().Attempts.Length);
        Pick(game, "Последние походы");
        Pick(game, 1);
        Pick(game, 1);
        Assert.Equal(Screen.Classes, game.Screen);
        Assert.Equal((int)CharacterClassEnum.Rogue, game.Selected);
        game.Confirm();
        Assert.Equal(Screen.Replace, game.Screen);
        Assert.Equal(7, store.Read()!.Seed);
        Pick(game, 1);
        Assert.Equal(6, store.Read()!.Seed);
        Assert.Equal(rules, game.Run!.Rules);
        Assert.Equal("Лис", game.Run.Hero.Name);
        game.Archive();
        Pick(game, "Очистить хронику");
        Pick(game, 1);
        Assert.Empty(store.ReadChronicle().Attempts);
        Pick(game, "Обновить из сохранения");
        Assert.Equal(6, Assert.Single(store.ReadChronicle().Attempts).Start.Seed);
    }

    [Fact]
    public void PartyReviewDistinguishesTheTwinGatesInEcho()
    {
        var party = PartyRelease.Start(0, 2, 79400);
        Assert.True(new PartyRelease(party, PartyRelease.Arm.Complete).Measure().Won);
        var rows = Journey.PartyReview(party).Choices;
        Assert.Equal(4, rows.Count(r => r.Name.Contains("Врата хранителя")));
        Assert.Equal(2, rows.Count(r => r.Name.Contains("Парные врата")));
    }

    [Fact]
    public void ReadingAGroupDecisionRebuildsTheVoteAndDoesNotConfirmIt()
    {
        var party = PartyCampaign.Start([new("Лис", CharacterClassEnum.Rogue), new("Волк", CharacterClassEnum.Warrior)], 37);
        Assert.True(party.Play(0, new PartyDecision.Propose(0, new Decision.Enter(Route.Shelter))));
        var view = Journey.PartyReview(party);
        view.Confirm();
        Assert.Contains("Ждём", view.Choices[0].Detail);
        view.Back();
        view.Back();
        Assert.True(view.Exiting);
        Assert.Single(party.History);
        Assert.Empty(party.Pending!.Confirmed);
    }
}
