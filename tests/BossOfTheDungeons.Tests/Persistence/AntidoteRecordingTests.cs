using BossOfTheDungeons.Tests.Simulation;

namespace BossOfTheDungeons.Tests.Persistence;

public sealed class AntidoteRecordingTests
{
    [Fact]
    public void UndoRemovesTheBarrierAndRepeatingGuardSavesTheTrapperFromTheWidow()
    {
        var path = BattleExamples.PathTo("antidote");
        var original = File.ReadAllBytes(path);
        var review = BattleRecordingFile.Read(path).Solo!;
        var guard = review.Turns[2];
        Assert.Equal(Command.Guard, guard.Command);
        Assert.Equal(42, guard.Before.Life);
        Assert.Equal(0, guard.Before.Barrier);
        var cost = Assert.Single(guard.Result.Events, e => e.Kind == EventKind.Antidote);
        Assert.Equal(1, cost.Amount);
        Assert.Equal(37, Assert.Single(guard.Result.Events, e => e.Kind == EventKind.Barrier).Amount);
        Assert.Equal(17, Assert.Single(guard.Result.Events, e => e.Kind == EventKind.EnemyStrike).Amount);

        var practice = Assert.IsType<BattlePractice>(review.Practice(2));
        Assert.True(practice.Play(Command.Guard));
        Assert.Equal(guard.Result.Events, practice.LastAction!.Result.Events);
        Assert.Equal(20, practice.Battle.Barrier);
        Assert.True(practice.Undo());
        Assert.Equal(0, practice.Battle.Barrier);
        Assert.Equal(guard.Before.Enemies[cost.Subject].Effects.Active, practice.Battle.Enemies[cost.Subject].Effects.Active);

        Assert.True(practice.Play(Command.Guard));
        Assert.Equal(guard.Result.Events, practice.LastAction!.Result.Events);
        Assert.True(practice.Play(Command.Attack(SkillId.Basic, cost.Subject)));
        var events = practice.LastAction!.Result.Events;
        Assert.Equal(review.Turns[3].Result.Events, events);
        Assert.Equal(56, Assert.Single(events, e => e.Kind == EventKind.EnemyStrike).Amount);
        Assert.Equal(6, practice.Battle.Life);
        Assert.Equal(0, practice.Battle.Barrier);
        Assert.Equal(original, File.ReadAllBytes(path));
    }
}
