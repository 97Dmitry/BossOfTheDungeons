namespace BossOfTheDungeons.Tests.Persistence;

public sealed class FireballRecordingTests
{
    [Fact]
    public void TheSecondSetDetonatesOnlyTheDogsBurnAfterReopeningTheSaveAndTheRecording()
    {
        // On floor five the hound survives both hits. The chimera keeps burning beside it.
        var recording = BattleRecordingFile.Read(BattleExamples.PathTo("detonation"));
        var run = Campaign.Start("Искра", CharacterClassEnum.Mage, 37);
        foreach (var decision in recording.SoloHistory.SkipLast(1)) Assert.True(run.Play(decision));
        var loaded = SaveFile.Reload(run);
        Assert.Equal(Facet.Detonation, loaded.Hero.ActiveSet.FacetOf(SkillId.FireBall));
        Assert.Equal(Facet.Tenacity, loaded.Hero.ReserveSet!.FacetOf(SkillId.FireBall));
        var review = recording.Solo!;
        var turn = Assert.Single(review.Turns);
        var forecast = new Combat(loaded.Hero, loaded.Battle!, loaded.Seed).Preview(turn.Command)!;
        Assert.Equal(8, loaded.Battle!.Mana);
        Assert.Equal(2, forecast.Next.Mana);
        Assert.Equal([27, 22, 35, 46], forecast.Events.Where(e => e.Kind == EventKind.Strike).Select(e => e.Amount));
        var blast = Assert.Single(forecast.Events, e => e.Kind == EventKind.Discharge);
        Assert.Equal(1, blast.Subject);
        Assert.Equal(22, blast.Amount);
        Assert.Equal(forecast.Events, turn.Result.Events.Take(forecast.Events.Count));
        Assert.True(loaded.Play(new Decision.Act(turn.Command)));
        Assert.Equal(turn.Result.Events, loaded.LastTurn!.Events);
        Assert.Equal(2, Assert.Single(loaded.Battle!.Enemies[0].Effects.Active, w => w.Kind == Status.Burn).Turns);
        Assert.False(loaded.Battle.Enemies[1].Effects.Has(Status.Burn));
        var practice = Assert.IsType<BattlePractice>(review.Practice(0));
        Assert.True(practice.Play(turn.Command));
        Assert.Equal(turn.Result.Events, practice.LastAction!.Result.Events);
        Assert.True(practice.Undo());
        Assert.True(practice.Play(Command.Attack(SkillId.FireBall)));
        Assert.Equal(0, Assert.Single(practice.LastAction!.Result.Events, e => e.Kind == EventKind.Discharge).Subject);
        Assert.True(practice.Battle.Enemies[1].Effects.Has(Status.Burn));
    }
}
