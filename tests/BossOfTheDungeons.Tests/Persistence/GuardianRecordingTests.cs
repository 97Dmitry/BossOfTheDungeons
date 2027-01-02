using BossOfTheDungeons.Tests.Simulation;

namespace BossOfTheDungeons.Tests.Persistence;

public sealed class GuardianRecordingTests
{
    [Fact]
    public void ReplayingTheWidowsFirstStrikeSpendsTheInterceptionAndUndoRestoresIt()
    {
        var review = BattleRecordingFile.Read(BattleExamples.PathTo("guardian")).Solo!;
        var turn = review.Turns[0];
        Assert.Equal(Command.Guard, turn.Command);
        Assert.Equal(5, Assert.Single(turn.Result.Events, e => e.Source == Discipline.StandFirm).Amount);
        Assert.Equal(5, Assert.Single(turn.Result.Events, e => e.Kind == EventKind.EnemyStrike).Amount);
        var attempt = Assert.IsType<BattlePractice>(review.Practice(0));
        Assert.True(attempt.Play(Command.Guard));
        Assert.Equal(turn.Result.Events, attempt.LastAction!.Result.Events);
        Assert.True(attempt.Undo());
        Assert.True(attempt.Hero.Has(Discipline.StandFirm));
        Assert.True(attempt.Play(Command.Guard));
        Assert.Equal(turn.Result.Events, attempt.LastAction!.Result.Events);
    }
}
