using System.Text;
using System.Text.Json.Nodes;
using BossOfTheDungeons.Persistence;
using BossOfTheDungeons.Tests.Simulation;

namespace BossOfTheDungeons.Tests.Persistence;

public sealed class ModeReplayTests
{
    private static JsonObject Header(Campaign run)
    {
        using var buffer = new MemoryStream();
        Replay.Write(buffer, run);
        return JsonNode.Parse(buffer.ToArray())!.AsObject();
    }

    private static Campaign Load(JsonObject json)
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(json.ToJsonString()));
        return Replay.Read(stream);
    }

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
    public void InvalidModeIsRejectedBeforeOldActions(string? mode, string? challenge)
    {
        var header = Header(Campaign.Start("Ива", CharacterClassEnum.Mage, 7));
        if (mode == null) header.Remove("Mode");
        else header["Mode"] = mode;
        if (challenge == null) header.Remove("Challenge");
        else header["Challenge"] = challenge;
        header["Actions"] = JsonNode.Parse("""[{"action":"obsolete"}]""");
        Assert.Contains("режим", Assert.Throws<InvalidDataException>(() => Load(header)).Message);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("9")]
    [InlineData("00000000-0000-0000-0000-000000000000")]
    public void AJournalCannotInventAnIdentityDuringLoad(string? id)
    {
        var header = Header(Campaign.Start("Ива", CharacterClassEnum.Mage, 7));
        if (id == null) header.Remove("AttemptId");
        else header["AttemptId"] = id;
        Assert.Contains("идентификатор", Assert.Throws<InvalidDataException>(() => Load(header)).Message);
    }

    [Fact]
    public void ForbiddenActionInAnOtherwiseValidJournalIsRejectedAtItsOriginalPosition()
    {
        var run = AtlasCheckpoint.CompletedTactical();
        int flask = run.History.ToList().FindIndex(a => a is Decision.Act { Command.Kind: ActionKind.Flask });
        Assert.InRange(flask, 1, run.History.Count - 2);
        var json = Header(run);
        json["Mode"] = "Challenge";
        json["Challenge"] = "NoFlask";
        Assert.Contains($"№{flask + 1}.", Assert.Throws<InvalidDataException>(() => Load(json)).Message);

        run = AtlasCheckpoint.OpenTactical();
        Assert.True(run.Play(new Decision.Venture(District.Foundry, false)));
        json = Header(run);
        json["Mode"] = "OneLife";
        Assert.Contains($"№{run.History.Count}.", Assert.Throws<InvalidDataException>(() => Load(json)).Message);
    }

    internal static Campaign Won(ChallengeId challenge = ChallengeId.NoFlask)
    {
        int seed = challenge == ChallengeId.NoFlask ? 78000 : 78002;
        var plan = BuildPairs.Tactical(CharacterClassEnum.Warrior, Ascendancy.Berserker).A.Plan;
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
        var copy = Load(Header(run));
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
