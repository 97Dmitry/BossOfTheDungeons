namespace BossOfTheDungeons.Tests.Simulation;

// Two independent continuations of the same legal equipment and training history.
// Compare identical actions, including targets and flask timing, with and without prayer.
public sealed class PrayerExampleTests
{
    [Fact]
    public void CleansingInMiasmaRemovesFourWoundsOnTheSecondTurn()
    {
        Command[] actions =
        [
            Command.Attack(SkillId.Basic, 0), Command.Attack(SkillId.Basic, 0),
            Command.Attack(SkillId.Sunder, 0), Command.Attack(SkillId.Sunder, 1)
        ];
        var plain = Play(18, Route.Altar, Prayer.None, actions);
        var saved = Play(18, Route.Altar, Prayer.Cleansing, actions);
        Assert.Equal(49, saved.Hero.Health - plain.Hero.Health);
        Assert.Equal(plain.Hero.Flasks, saved.Hero.Flasks);
        var turn = CheckReview(saved, Prayer.Cleansing, 4, 1);
        Assert.Contains(Hazard.Miasma, turn.Before.Room.Hazards);
        Assert.Equal(actions[1], turn.Command);
    }

    [Fact]
    public void RespiteRestoresOneChargeOnTopOfTheVictoryReward()
    {
        Command[] actions =
        [
            Command.Flask, Command.Attack(SkillId.SteelStrike, 1), Command.Flask,
            Command.Attack(SkillId.SteelStrike, 2), Command.Attack(SkillId.SteelStrike, 0),
            Command.Flask, Command.Attack(SkillId.Sunder, 2)
        ];
        var plain = Play(17, Route.Shelter, Prayer.None, actions);
        var saved = Play(17, Route.Shelter, Prayer.Respite, actions);
        Assert.Equal(1, plain.Hero.Flasks);
        Assert.Equal(2, saved.Hero.Flasks);
        Assert.Equal(plain.Hero.Health, saved.Hero.Health);
        var turn = CheckReview(saved, Prayer.Respite, 1, 6);
        Assert.Equal(0, turn.Before.Flasks);
        Assert.True(turn.Result.Next.Won);
    }

    private static Campaign Play(int depth, Route route, Prayer prayer, Command[] actions)
    {
        var run = EchoCheckpoint.BeforeTactical(depth);
        if (prayer != Prayer.None) Assert.True(run.Play(new Decision.BuyPrayer(prayer)));
        Assert.True(run.Play(new Decision.Enter(route) { Prayer = prayer }));
        foreach (var action in actions) Assert.True(run.Play(new Decision.Act(action)));
        Assert.True(run.LastTurn!.Next.Won);
        Assert.Equal(prayer == Prayer.None ? 0 : 1, run.PrayersTriggered);
        return run;
    }

    private static PlayedTurn CheckReview(Campaign run, Prayer prayer, int amount, int index)
    {
        var review = new BattleReview(run, run.Encounters[^1]);
        var turn = Assert.Single(review.Turns, t => t.Result.Events.Any(e => e.Kind == EventKind.Prayer));
        var entry = Assert.Single(turn.Result.Events, e => e.Kind == EventKind.Prayer);
        Assert.Equal(prayer, entry.Prayer);
        Assert.Equal(amount, entry.Amount);
        Assert.Same(review.Turns[index], turn);
        return turn;
    }
}
