using BossOfTheDungeons.Application.Workshop;
using BossOfTheDungeons.Infrastructure.Workshop;

namespace BossOfTheDungeons.Tests.Workshop;

public sealed class WorkshopRunTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Seed37PaysOnlyTheSelectedExitAndReplaysOnASeparateCopy(int exitIndex)
    {
        var pack = ModFile.Read(ModFileTests.Example);
        var run = new WorkshopRun(pack, 37);
        var door = run.Current.Exits[exitIndex];
        var startingBattle = run.Battle;
        int gold = run.Hero.Gold;
        int shards = run.Hero.Shards;
        Assert.False(run.Take(door.Id));
        Assert.False(run.Play(Command.Attack(SkillId.Basic, 1)));
        Assert.Same(startingBattle, run.Battle);
        Assert.Empty(run.Journal.Steps);

        while (!run.Battle.Over) Assert.True(run.Play(Command.Attack(SkillId.Basic)));
        Assert.True(run.Battle.Won);
        Assert.False(run.Play(Command.Guard));
        Assert.False(run.Take("missing"));
        Assert.Null(run.LastReward);
        Assert.Null(run.LastRewardInfo);
        Assert.Equal(gold, run.Hero.Gold);
        var beforeExit = run.Journal;
        Assert.True(run.Take(door.Id));
        Assert.True(run.Finished);
        Assert.False(run.Take(door.Id));
        Assert.False(run.Take(pack.Start.Exits[1 - exitIndex].Id));
        Assert.Equal(gold + door.Reward.Gold, run.Hero.Gold);
        Assert.Equal(shards + door.Reward.Shards, run.Hero.Shards);
        Assert.Equal(door.Reward, run.LastReward);
        Assert.Equal(door.RewardInfo, run.LastRewardInfo);

        var copy = run.Journal.Restore(ModFile.Read(ModFileTests.Example));
        Assert.NotSame(run.Hero, copy.Hero);
        Assert.NotSame(run.Battle.Enemies[0], copy.Battle.Enemies[0]);
        Assert.Equal(37, copy.Seed);
        Assert.Equal(run.LastRewardInfo, copy.LastRewardInfo);
        Assert.True(copy.Finished);
        Assert.Equal(run.Hero.Gold, copy.Hero.Gold);
        Assert.Equal(run.Hero.Health, copy.Hero.Health);
        Assert.Equal(run.Hero.Experience, copy.Hero.Experience);
        Assert.Equal(run.Battle.Time, copy.Battle.Time);
        Assert.Equal(run.LastAction!.Result.Events, copy.LastAction!.Result.Events);
        Assert.Equal<WorkshopStep>(run.Journal.Steps, copy.Journal.Steps);
        var fork = beforeExit.Restore(pack);
        Assert.True(fork.Battle.Won);
        Assert.False(fork.Finished);
        Assert.True(fork.Take(pack.Start.Exits[1 - exitIndex].Id));
        Assert.NotEqual(run.Hero.Gold, fork.Hero.Gold);
    }

    [Fact]
    public void ReplayingAPrefixRestoresTheNextHallEnemySlotsAndPreviousPrize()
    {
        var run = new WorkshopRun(RoutePack(), -37);
        Assert.True(run.Play(Command.Attack(SkillId.Basic)));
        Assert.True(run.Take("down"));
        Assert.Null(run.LastAction);
        Assert.Equal("cellar", run.Current.Id);
        Assert.Equal(2, run.Hero.Level);
        Assert.False(run.Take("finish"));
        Assert.Equal("Плата за караул", run.LastRewardInfo!.Name);
        Assert.True(run.Play(Command.Attack(SkillId.Basic, 1)));
        Assert.False(run.Play(Command.Attack(SkillId.Basic, 1)));
        Assert.True(run.Play(Command.Attack(SkillId.Basic)));
        Assert.True(run.Take("finish"));
        Assert.Equal(5, run.Journal.Steps.Length);
        var journal = run.Journal;
        var opening = journal.Restore(run.Pack, 0);
        Assert.Equal("fork", opening.Current.Id);
        Assert.Equal(1, opening.Hero.Level);
        var after = journal.Restore(run.Pack, 3);
        Assert.Equal(-37, after.Seed);
        Assert.Equal("cellar", after.Current.Id);
        Assert.Equal(2, after.Hero.Level);
        Assert.True(after.Battle.Enemies[0].Alive);
        Assert.False(after.Battle.Enemies[1].Alive);
        Assert.Equal(11, after.LastReward!.Gold);
        Assert.Equal("Плата за караул", after.LastRewardInfo!.Name);
        Assert.Equal("Медяк", run.LastRewardInfo!.Name);
        Assert.Equal(run.Hero.Gold, after.Hero.Gold + 1);
        Assert.False(after.Finished);
        Assert.True(journal.Restore(run.Pack).Finished);
        Assert.Throws<ArgumentOutOfRangeException>(() => journal.Restore(run.Pack, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => journal.Restore(run.Pack, 6));
    }

    [Fact]
    public void JournalChecksThePackBeforeLookingAtMalformedDecisions()
    {
        var pack = RoutePack();
        var journal = new WorkshopRun(pack, 37).Journal with { Steps = default };
        void Reject(WorkshopJournal invalid, string reason) =>
            Assert.Contains(reason, Assert.Throws<InvalidDataException>(() => invalid.Restore(pack)).Message);
        Reject(journal with { PackId = "other" }, "«other»");
        Reject(journal with { Schema = 1 }, "схемы 1");
        Reject(journal with { Checksum = new string('b', 64) }, new string('b', 64));
        var unsafeId = journal with { PackId = "other\u001b[0m" };
        Assert.DoesNotContain('\u001b', Assert.Throws<InvalidDataException>(() => unsafeId.Restore(pack)).Message);
        Reject(journal, "журнал");
    }

    [Fact]
    public void StructuralAndStateDependentErrorsNeverChangeTheSource()
    {
        var run = new WorkshopRun(RoutePack(), 37);
        Assert.True(run.Play(Command.Attack(SkillId.Basic)));
        var journal = run.Journal;
        var opening = Assert.Single(journal.Steps);
        var door = new WorkshopStep("fork", null, "down");
        void Reject(params WorkshopStep[] steps) =>
            Assert.Throws<InvalidDataException>(() => (journal with { Steps = [.. steps] }).Restore(run.Pack));
        Reject(default(WorkshopStep));
        Reject(door);
        Reject(opening, opening);
        Reject(opening, door, door);
        Reject(opening, door with { ExitId = "finish" });
        Reject(opening with { HallId = "cellar" });
        Reject(opening with { ExitId = "down" });
        Reject(opening with { Command = null });
        Reject(opening with { Command = Command.Attack(SkillId.Basic, -1) });
        Reject(opening with { Command = Command.Attack((SkillId)1000) });
        Reject(opening with { Command = new Command((ActionKind)1000) });
        Reject(opening with { Command = Command.Attack(SkillId.FireBall) });
        Reject(Enumerable.Repeat(opening, 2 * (2 * Initiative.MaxActions + 1) + 1).ToArray());
        Assert.True(run.Battle.Won);
        Assert.Null(run.LastReward);
        Assert.Equal(opening, Assert.Single(run.Journal.Steps));
    }

    private static HallPack RoutePack()
    {
        Hall fork = new("fork", "Развилка", "Лестница вниз.", "F", 1, [], [new(EnemyKind.Guard, 1, 1)],
            [new("down", "Лестница", "В погреб.", "D", "cellar", new(11, 48, 0, 0, []),
                new("Плата за караул", "Монеты завёрнуты в лист с печатью.", "$"))],
            new("Караул", "Страж держит ключ.", "!"));
        Hall cellar = new("cellar", "Погреб", "Вдоль стен бочки.", "C", 2, [],
            [new(EnemyKind.Bear, 1, 1), new(EnemyKind.Bear, 1, 1)],
            [new("finish", "Выход", "Во двор.", "E", null, new(1, 0, 0, 0, []),
                new("Медяк", "Монета закатилась под бочку.", "$"))],
            new("Два медведя", "Звери учуяли мёд.", "M"));
        return new("route", "Путь", new string('a', 64), "fork", [fork, cellar]);
    }
}
