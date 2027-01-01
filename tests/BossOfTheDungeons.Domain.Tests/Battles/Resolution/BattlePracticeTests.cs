namespace BossOfTheDungeons.Tests.Battles;

public sealed class BattlePracticeTests
{
    private static Campaign FirstRoom()
    {
        var run = Campaign.Start("Кир", CharacterClassEnum.Mage, 11);
        Assert.True(run.Play(new Decision.Enter(Route.Treasury)));
        return run;
    }

    [Fact]
    public void StartingBeforeOrAfterGuardChangesWhichCommandsAreAvailable()
    {
        var run = FirstRoom();
        Assert.True(run.Play(new Decision.Act(Command.Guard)));
        var review = new BattleReview(run, 1);
        Assert.Null(review.Practice(-1));
        Assert.Null(review.Practice(2));
        var before = Assert.IsType<BattlePractice>(review.Practice(0));
        var after = Assert.IsType<BattlePractice>(review.Practice(1));
        Assert.NotSame(run.Hero, after.Hero);
        Assert.NotSame(review.Hero, after.Hero);
        Assert.NotSame(review.Final, after.Battle);
        Assert.False(before.Battle.Guarded);
        Assert.True(after.Battle.Guarded);
        Assert.Null(after.LastAction);
        Assert.False(after.Play(Command.Guard));
        Assert.False(after.Undo());
        Assert.Empty(after.Turns);
        Assert.True(before.Play(Command.Guard));
        Assert.Equal(review.Turns[0].Result.Events, before.LastAction!.Result.Events);
        Assert.Equal(after.Battle.Life, before.Battle.Life);
        Assert.Empty(after.Turns);
        Assert.Equal(2, run.History.Count);
    }

    [Fact]
    public void UndoRestoresTheFlaskAndTheSameEnemyAnswerWithoutRewindingTheRecordedGuard()
    {
        var run = FirstRoom();
        Assert.True(run.Play(new Decision.Act(Command.Guard)));
        var review = new BattleReview(run, 1);
        var trial = Assert.IsType<BattlePractice>(review.Practice(1));
        var start = trial.Battle;
        Assert.True(trial.Play(Command.Flask));
        Assert.Equal(start.Flasks - 1, trial.Battle.Flasks);
        Assert.Equal(start.HeroActions, trial.Battle.HeroActions);
        Assert.False(trial.Play(Command.Flask));
        var attack = Command.Attack(SkillId.Basic);
        Assert.True(trial.Play(attack));
        var hit = trial.LastAction!;
        Assert.Equal(2, trial.Count);
        Assert.True(trial.Undo());
        Assert.Equal(Command.Flask, trial.LastAction!.Command);
        Assert.True(trial.Play(attack));
        Assert.Equal(hit.Result.Events, trial.LastAction!.Result.Events);
        Assert.Equal(hit.Result.Next.Life, trial.Battle.Life);
        Assert.True(trial.Undo());
        Assert.True(trial.Undo());
        Assert.False(trial.Undo());
        Assert.Equal(start.Flasks, trial.Battle.Flasks);
        Assert.True(trial.Battle.Guarded);
        Assert.Equal(1, trial.Start);
        Assert.Single(review.Turns);
    }

    [Fact]
    public void UndoingTheKillingBlowReopensTheFightWithoutChangingTheRecordedVictory()
    {
        var run = Campaign.Start("Тарра", CharacterClassEnum.Mage, 6557);
        Assert.True(run.Play(new Decision.Equip(0, Slot.Weapon1)));
        Assert.True(run.Play(new Decision.Equip(0, Slot.Weapon2)));
        Assert.True(run.Play(new Decision.Enter(Route.Treasury)));
        var fireball = Command.Attack(SkillId.FireBall);
        Assert.True(run.Play(new Decision.Act(fireball)));
        Assert.True(run.Play(new Decision.Act(fireball)));
        var review = new BattleReview(run, 1);
        Assert.True(review.Final.Won);
        Assert.Null(review.Practice(2));
        var trial = Assert.IsType<BattlePractice>(review.Practice(1));
        Assert.Equal(23, trial.Battle.Enemies[0].Health);
        Assert.True(trial.Play(fireball));
        Assert.True(trial.Finished);
        Assert.False(trial.Play(Command.Guard));
        Assert.True(trial.Undo());
        Assert.False(trial.Finished);
        Assert.Equal(23, trial.Battle.Enemies[0].Health);
        Assert.True(trial.Play(Command.Guard));
        trial.Retry();
        Assert.Empty(trial.Turns);
        Assert.Null(trial.LastAction);
        Assert.True(trial.Play(fireball));
        Assert.Equal(review.Final.Life, trial.Battle.Life);
        Assert.Equal(review.Turns[^1].Result.Events, trial.LastAction!.Result.Events);
        Assert.Equal(1, run.Cleared);
        Assert.Equal(5, run.History.Count);
    }
}
