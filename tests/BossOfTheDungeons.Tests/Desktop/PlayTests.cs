using BossOfTheDungeons.Desktop.Play;
using BossOfTheDungeons.Tests.Interface;
using BossOfTheDungeons.Tests.Simulation;

namespace BossOfTheDungeons.Tests.Desktop;

public sealed class PlayTests
{
    private static void Pick(Journey game, int index)
    {
        game.Select(index);
        Assert.Equal(index, game.Selected);
        Assert.Null(game.Choices[index].Blocked);
        game.Confirm();
    }

    private static void Play(Journey game, Command command)
    {
        if (command.TargetsEnemy()) game.Aim(command.Target);
        if (command.Kind == ActionKind.Interrupt) game.Interrupt();
        if (command.Kind == ActionKind.Empower) game.Empower();
        Pick(game, game.Choices.ToList().FindIndex(c => c.Order == new Decision.Act(command)));
    }

    private static Journey SecondFloor(CampaignSession session)
    {
        var game = new Journey(session, 37);
        Pick(game, (int)CharacterClassEnum.Mage);
        Pick(game, 4);
        Assert.Equal(Screen.Talents, game.Screen);
        Pick(game, 0);
        Assert.True(game.Run!.Hero.Has(Talent.Vigor));
        Pick(game, 3);
        Assert.Equal(Screen.Gear, game.Screen);
        Pick(game, 0);
        Pick(game, 1); // Treasury
        Play(game, Command.Attack(SkillId.FireBall));
        Play(game, Command.Attack(SkillId.FireBall));
        Assert.Equal(Screen.Loot, game.Screen);
        Assert.Equal(54, game.Run.Hero.Gold);
        game.Confirm();
        Pick(game, 0);
        Assert.Equal(Screen.Battle, game.Screen);
        return game;
    }

    [Fact]
    public void SelectingAnyClassKeepsTheSeedAndOpensCombatOnTheBasicAttack()
    {
        foreach (var heroClass in Enum.GetValues<CharacterClassEnum>())
        {
            using var session = CampaignSession.Open();
            var game = new Journey(session, 57);
            Assert.Equal(Screen.Classes, game.Screen);
            Assert.Equal(8, game.Choices.Count);
            Pick(game, (int)heroClass);
            Assert.Equal(Screen.Camp, game.Screen);
            Assert.Equal(heroClass, game.Run!.Hero.Class);
            Assert.Equal(57, game.Run.Seed);
            Assert.Empty(game.Run.History);
            Pick(game, 0);
            Assert.Equal(Screen.Battle, game.Screen);
            Assert.Equal(Command.Attack(SkillId.Basic), game.Action);
        }
    }

    [Fact]
    public void PreviewAndTargetingAreFreeAndJournalSeparatesDamageOverTime()
    {
        using var session = CampaignSession.Open();
        var game = SecondFloor(session);
        var run = game.Run!;
        var before = run.History.Count;
        game.Adjust(1);
        Assert.Equal(1, game.Target);
        game.Aim(99);
        Assert.Equal(1, game.Target);
        game.Aim(0);
        game.Select(1);
        game.Interrupt();
        game.Empower();
        Assert.Equal(Command.Attack(SkillId.FireBall), game.Action);
        Assert.Equal([29, 35], game.Preview!.Next.Enemies.Select(e => e.Health));
        Assert.Equal(7, game.Preview.Next.Mana);
        Assert.Equal(60, game.Preview.Next.Life);
        Assert.Contains("−41", game.Choices[game.Selected].Detail);
        Assert.Equal(before, run.History.Count);
        game.Confirm();
        Assert.Equal(before + 1, run.History.Count);
        Assert.Equal(1, game.Selected);
        Assert.Equal(49, run.Battle!.Life);
        Assert.Equal([24, 30], run.Battle.Enemies.Select(e => e.Health));
        Assert.Same(game.LastTurn, run.LastAction);
        game.Log();
        Assert.Equal(Screen.Log, game.Screen);
        Assert.Contains("−51", game.Choices[0].Detail);
        Assert.Contains("Урон от состояний 10", game.Choices[0].Detail);
        game.Back();
        Assert.Equal(Screen.Battle, game.Screen);
        Assert.Equal(before + 1, run.History.Count);
    }

    [Fact]
    public void ABlockedActionNeverEntersTheJournal()
    {
        using var session = CampaignSession.Open();
        var game = SecondFloor(session);
        Pick(game, 3);
        Assert.Equal(0, game.Selected);
        game.Select(3);
        var count = game.Run!.History.Count;
        Assert.NotNull(game.Choices[3].Blocked);
        Assert.Null(game.Preview);
        game.Confirm();
        Assert.Equal(count, game.Run.History.Count);
        Assert.Equal(Screen.Battle, game.Screen);
    }

    [Fact]
    public void GuardianVictoryUnlocksTheSecondRegionAndResumesItsBattle()
    {
        using var session = CampaignSession.Open();
        var game = SecondFloor(session);
        var run = game.Run!;
        var fire = Command.Attack(SkillId.FireBall);
        var flask = Command.Flask;
        void FinishRoom(params Command[] commands)
        {
            foreach (var command in commands) Play(game, command);
            Assert.Equal(Screen.Loot, game.Screen);
            game.Confirm();
        }

        FinishRoom(fire, fire, flask, Command.Attack(SkillId.FireBall, 1));
        Pick(game, 0);
        FinishRoom(fire, fire, Command.Empower(SkillId.FireBall, 1), flask, fire, fire);
        foreach (var talent in new[] { Talent.Plates, Talent.Spark, Talent.Insight })
        {
            Pick(game, 2);
            Pick(game, game.Choices.ToList().FindIndex(c => c.Order == new Decision.Learn(talent)));
        }
        foreach (var item in run.Hero.Inventory.Bag.ToArray())
        {
            Pick(game, 1);
            Pick(game, run.Hero.Inventory.Bag.ToList().IndexOf(item));
        }
        Pick(game, 0);
        game.Select(1);
        game.Interrupt();
        Assert.Equal(Command.Interrupt(SkillId.FireBall), game.Action);
        Assert.False(run.Battle!.InterruptSpent);
        game.Confirm();
        Assert.True(run.Battle!.InterruptSpent);
        while (run.Battle is { } battle)
            Play(game, Expedition.Move(run.Hero, battle, run.Seed, Strategy.Tactical, empower: true));
        Assert.Equal(Screen.Loot, game.Screen);
        game.Confirm();
        Assert.Equal(Screen.Camp, game.Screen);
        Assert.Equal(5, run.DisplayDepth);
        Pick(game, 0);
        var history = run.History.Count;
        var later = new Journey(session, -1);
        Assert.Equal(Screen.Battle, later.Screen);
        Assert.Equal(Dungeon.Region(5), later.Title);
        Assert.Equal(history, run.History.Count);
        later.Confirm();
        Assert.Equal(history + 1, run.History.Count);
    }

    [Fact]
    public void DesktopReopensASqliteBattleAndOnlyCheckpointsTheConfirmedDecision()
    {
        var directory = Directory.CreateTempSubdirectory("botd-desktop-");
        try
        {
            var store = new SaveStore(Path.Combine(directory.FullName, "run.sqlite"));
            int decisions;
            Guid attempt;
            using (var session = CampaignSession.Open(store))
            {
                var game = SecondFloor(session);
                attempt = game.Run!.AttemptId;
                decisions = game.Run.History.Count;
                game.Select(1);
                game.Log();
                game.Back();
                Assert.Equal(1, game.Selected);
                game.Back();
                Assert.True(game.Exiting);
                game.Confirm();
                Assert.Equal(decisions, game.Run.History.Count);
            }
            using (var reopened = CampaignSession.Open(store))
            {
                var game = new Journey(reopened, -152);
                Assert.Equal(Screen.Battle, game.Screen);
                Assert.Equal(attempt, game.Run!.AttemptId);
                Assert.Equal(decisions, game.Run.History.Count);
                Pick(game, 1);
                Assert.Null(game.Notice);
            }
            var replay = store.Read()!;
            Assert.Equal(attempt, replay.AttemptId);
            Assert.Equal(decisions + 1, replay.History.Count);
            Assert.Equal(49, replay.Battle!.Life);
            Assert.Equal([24, 30], replay.Battle.Enemies.Select(e => e.Health));
        }
        finally { directory.Delete(recursive: true); }
    }

    [Fact]
    public void ACorruptSlotIsNeverReplaced()
    {
        var directory = Directory.CreateTempSubdirectory("botd-desktop-");
        try
        {
            var path = Path.Combine(directory.FullName, "run.sqlite");
            File.WriteAllText(path, "not a database");
            using var session = CampaignSession.Open(new SaveStore(path));
            var game = new Journey(session, 37);
            Assert.Equal(Screen.Error, game.Screen);
            game.Confirm();
            Assert.True(game.Exiting);
            Assert.Equal("not a database", File.ReadAllText(path));
        }
        finally { directory.Delete(recursive: true); }
    }

    private static Journey Lose(CampaignSession session)
    {
        var game = new Journey(session, 37);
        Pick(game, (int)CharacterClassEnum.Mage);
        while (game.Screen == Screen.Camp)
        {
            Pick(game, 2);
            while (game.Screen == Screen.Battle) Pick(game, 0);
            if (game.Screen == Screen.Loot) game.Confirm();
        }
        Assert.Equal(Screen.Defeat, game.Screen);
        return game;
    }

    [Fact]
    public void DefeatKeepsTheLogUntilThePlayerChoosesANewHero()
    {
        using var session = CampaignSession.Open();
        var game = Lose(session);
        var attempt = game.Run!.AttemptId;
        game.Log();
        Assert.Equal(Screen.Log, game.Screen);
        game.Back();
        Assert.Equal(Screen.Defeat, game.Screen);
        Pick(game, 0);
        Assert.Equal(Screen.Classes, game.Screen);
        Assert.Equal(attempt, game.Run.AttemptId);
        Pick(game, (int)CharacterClassEnum.Warrior);
        Assert.NotEqual(attempt, game.Run!.AttemptId);
        Assert.Empty(game.Run.History);
    }

    [Fact]
    public void ANewAttemptAfterDefeatInARealSlotNeedsExplicitConfirmation()
    {
        var store = new MemoryCampaignStore();
        using var session = CampaignSession.Open(store);
        var game = Lose(session);
        var previous = store.Journal;
        var id = game.Run!.AttemptId;
        Pick(game, 1);
        Assert.Equal(Screen.Classes, game.Screen);
        Assert.Null(game.LastTurn);
        Assert.Null(game.Preview);
        Assert.Null(game.Combat);
        Pick(game, (int)CharacterClassEnum.Ranger);
        Assert.Equal(Screen.Replace, game.Screen);
        game.Confirm(); // Default is cancel
        Assert.Equal(Screen.Defeat, game.Screen);
        Assert.Same(previous, store.Journal);
        Pick(game, 1);
        Pick(game, (int)CharacterClassEnum.Ranger);
        game.Back();
        Assert.Equal(Screen.Defeat, game.Screen);
        Assert.Same(previous, store.Journal);
        Pick(game, 1);
        Pick(game, (int)CharacterClassEnum.Ranger);
        Pick(game, 1);
        Assert.Equal(Screen.Camp, game.Screen);
        Assert.NotEqual(id, game.Run!.AttemptId);
        Assert.Equal(CharacterClassEnum.Ranger, store.Read()!.Hero.Class);
        Assert.Empty(game.Run.Encounters);
        Assert.Empty(game.Run.History);
        Pick(game, 0);
        Assert.Equal(Screen.Battle, game.Screen);
        Assert.Equal(0, game.Target);
        Assert.Null(game.LastTurn);
        Assert.Equal(Command.Attack(SkillId.Basic), game.Action);
        game.Log();
        Assert.Single(game.Choices);
    }

    [Fact]
    public void GlovesDoNotOfferAChangeOfHand()
    {
        using var session = CampaignSession.Open();
        var game = new Journey(session, 37);
        Pick(game, (int)CharacterClassEnum.Mage);
        Pick(game, 3);
        Assert.Equal(Screen.Gear, game.Screen);
        var gloves = Assert.Single(game.Choices);
        Assert.Equal(Slot.Gloves, Assert.IsType<Decision.Equip>(gloves.Order).Slot);
        Assert.Empty(gloves.Hint);
        game.Adjust(1);
        Assert.Equal(gloves, Assert.Single(game.Choices));
        Assert.Empty(game.Run!.History);
    }

    [Fact]
    public void TryingOnGearInTheOtherSlotOnlyCommitsTheChosenSlot()
    {
        var run = Enumerable.Range(0, 100).Select(seed => Campaign.Start("Лис", CharacterClassEnum.Rogue, seed))
            .First(c => Inventory.Slots(c.Hero.Inventory.Bag[0]).Length == 2);
        using var session = CampaignSession.InMemory(run);
        var game = new Journey(session, 0);
        Pick(game, 3);
        var first = Assert.IsType<Decision.Equip>(game.Choices[0].Order);
        Assert.NotEmpty(game.Choices[0].Hint);
        game.Adjust(1);
        var second = Assert.IsType<Decision.Equip>(game.Choices[0].Order);
        Assert.NotEqual(first.Slot, second.Slot);
        Assert.Empty(run.History);
        game.Confirm();
        Assert.Equal(second, Assert.Single(run.History));
        Assert.Equal(Screen.Camp, game.Screen);
    }
}
