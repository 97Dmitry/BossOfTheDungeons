using BossOfTheDungeons.Tests.Simulation;

namespace BossOfTheDungeons.Tests.Persistence;

public sealed class ModeReplayTests
{
    [Theory]
    [InlineData("Normal", "NoFlask")]
    [InlineData("Challenge", "None")]
    [InlineData("OneLife", "SelfReliant")]
    [InlineData("Challenge", "unknown")]
    [InlineData("Normal, Normal", "None")]
    [InlineData("0", "None")]
    [InlineData("Unknown", "None")]
    [InlineData(null, "None")]
    [InlineData("OneLife", null)]
    public void InvalidRunRulesAreRejectedBeforeDecodingDecisions(string? mode, string? challenge)
    {
        using var file = new SaveFile();
        var run = Campaign.Start("Ива", CharacterClassEnum.Mage, 7);
        Assert.True(run.Play(new Decision.Enter(Route.Shelter)));
        file.Store.Write(run);
        file.Store.Sql("UPDATE decision SET payload='{}'");
        file.Store.Sql("PRAGMA ignore_check_constraints=ON; UPDATE campaign SET mode=nullif($1,''), challenge=nullif($2,'')",
            mode ?? "", challenge ?? "");
        var error = Assert.Throws<InvalidDataException>(file.Store.Read);
        Assert.DoesNotContain("формат записи", error.Message);
    }

    [Theory]
    [InlineData("9")]
    [InlineData("")]
    [InlineData("00000000-0000-0000-0000-000000000000")]
    public void AJournalCannotInventAnIdentityDuringLoad(string id)
    {
        using var file = new SaveFile();
        file.Store.Write(Campaign.Start("Ива", CharacterClassEnum.Mage, 7));
        file.Store.Sql("PRAGMA foreign_keys=OFF; UPDATE campaign SET attempt=$1", id);
        Assert.Throws<InvalidDataException>(file.Store.Read);
    }

    [Fact]
    public void ForbiddenActionInAnOtherwiseValidJournalIsRejectedAtItsOriginalPosition()
    {
        var run = AtlasCheckpoint.Completed();
        int flask = run.History.ToList().FindIndex(a => a is Decision.Act { Command.Kind: ActionKind.Flask });
        Assert.InRange(flask, 1, run.History.Count - 2);
        using var file = new SaveFile();
        file.Store.Write(run);
        file.Store.Sql("UPDATE campaign SET mode='Challenge', challenge='NoFlask'");
        Assert.Contains($"№{flask + 1}.", Assert.Throws<InvalidDataException>(file.Store.Read).Message);

        run = AtlasCheckpoint.Open();
        Assert.True(run.Play(new Decision.Venture(District.Foundry, false)));
        file.Store.Write(run);
        file.Store.Sql("UPDATE campaign SET mode='OneLife'");
        Assert.Contains($"№{run.History.Count}.", Assert.Throws<InvalidDataException>(file.Store.Read).Message);
    }

    internal static Campaign Won(ChallengeId challenge = ChallengeId.NoFlask)
    {
        int seed = challenge == ChallengeId.NoFlask ? 78000 : 78002;
        var plan = BuildPairs.For(CharacterClassEnum.Warrior, Ascendancy.Berserker).A.Plan;
        var game = new Expedition(CharacterClassEnum.Warrior, seed, Strategy.Tactical, plan,
            rules: new RunRules(RunMode.Challenge, challenge))
        { IgnoreUniques = true, Forge = new ForgeStrategy() };
        var run = game.Play(training: Training.Path);
        Assert.Equal(CampaignState.Victory, run.State);
        return run;
    }

    [Theory]
    [InlineData(ChallengeId.NoFlask)]
    [InlineData(ChallengeId.SelfReliant)]
    public void VictoryCanBeReadAgainWithoutAwardingItTwice(ChallengeId challenge)
    {
        var run = Won(challenge);
        var copy = SaveFile.Reload(run);
        Assert.Equal(run.AttemptId, copy.AttemptId);
        Assert.Equal(run.Rules, copy.Rules);
        Assert.Equal(CampaignState.Victory, copy.State);
        Assert.False(copy.Play(new Decision.OpenAtlas()));
        Assert.False(copy.Play(new Decision.EnterEcho()));
        Assert.Equal(run.ElapsedTicks, copy.ElapsedTicks);
        Assert.Equal(Enumerable.Range(1, run.Cleared).Sum(depth =>
            new BattleReview(run, depth).Turns[^1].Result.Next.Round), copy.ElapsedTicks);
        var book = RunBook.Empty.Record(run);
        Assert.Same(book, book.Record(copy));
        Assert.Equal(copy.ElapsedTicks, Assert.Single(book.Records).Ticks);
        Assert.Single(book.Achievements);
    }
}
