using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace BossOfTheDungeons.Tests.Persistence;

public sealed class BattleRecordingTests : IDisposable
{
    private readonly SaveFile _file = new();
    private string Save => _file.Store.Location;
    private string Recording => Path.ChangeExtension(Save, ".botd");
    public void Dispose() => _file.Dispose();

    private static Campaign FirstVictory(string name)
    {
        var run = Campaign.Start(name, CharacterClassEnum.Mage, 6557);
        Assert.True(run.Play(new Decision.Equip(0, Slot.Weapon1)));
        Assert.True(run.Play(new Decision.Equip(0, Slot.Weapon2)));
        Assert.True(run.Play(new Decision.Enter(Route.Treasury)));
        for (int i = 0; i < 2; i++)
            Assert.True(run.Play(new Decision.Act(Command.Attack(SkillId.FireBall))));
        Assert.Equal(1, run.Cleared);
        return run;
    }

    [Fact]
    public void FirstVictoryOmitsTheNextEncounterAndTheIdentityOfThePlayer()
    {
        var run = FirstVictory("Тарра");
        Assert.True(run.Play(new Decision.Enter(Route.Altar)));
        _file.Store.Write(run);
        var original = File.ReadAllBytes(Save);
        BattleRecordingFile.Export(Save, Recording, 1);
        Assert.Equal(original, File.ReadAllBytes(Save));

        var first = BattleRecordingFile.Read(Recording);
        Assert.True(first.Complete);
        Assert.Equal(1, first.Number);
        Assert.Null(first.Party);
        Assert.NotEqual(run.Hero.Name, first.Solo!.Hero.Name);
        Assert.Equal(2, first.Solo.Turns.Count);
        Assert.Equal(23, first.Solo.Turns[1].Before.Enemies[0].Health);
        Assert.Equal(new BattleReview(run, 1).Turns[1].Result.Events, first.Solo.Turns[1].Result.Events);

        using var other = new SaveFile();
        other.Store.Write(FirstVictory("Марья"));
        var copy = Path.ChangeExtension(other.Store.Location, ".botd");
        BattleRecordingFile.Export(other.Store.Location, copy);
        Assert.Equal(File.ReadAllBytes(copy), File.ReadAllBytes(Recording));
    }

    [Fact]
    public void DefaultSelectionOpensTheLatestFightBeforeTheFirstCommand()
    {
        var run = FirstVictory("Марья");
        Assert.True(run.Play(new Decision.Enter(Route.Altar)));
        _file.Store.Write(run);
        BattleRecordingFile.Export(Save, Recording);
        File.Delete(Save);
        var last = BattleRecordingFile.Read(Recording);
        Assert.Equal(2, last.Number);
        Assert.False(last.Complete);
        Assert.Empty(last.Solo!.Turns);
        Assert.Equal(run.Battle!.OpeningEvents, last.Solo.Opening.OpeningEvents);
        Assert.Equal(run.Battle.Life, last.Solo.Opening.Life);
        Assert.False(File.Exists(Save));
    }

    [Fact]
    public void ReturnPrayerAndAnotherAttemptAtTheSameAmbushHaveSeparateRecordings()
    {
        var (run, order) = PrayerReplayTests.BeforeDeadlyOpening();
        Assert.True(run.Play(order with { Prayer = Prayer.Return }));
        int first = run.Encounters.Count;
        Assert.True(run.Play(order));
        _file.Store.Write(run);
        BattleRecordingFile.Export(Save, Recording, first);
        var retryPath = Path.ChangeExtension(Save, "retry.botd");
        BattleRecordingFile.Export(Save, retryPath);
        var returned = BattleRecordingFile.Read(Recording);
        var retry = BattleRecordingFile.Read(retryPath);
        Assert.True(returned.Complete);
        Assert.True(retry.Complete);
        Assert.Equal(first + 1, retry.Number);
        Assert.True(returned.Solo!.Returned);
        Assert.False(retry.Solo!.Returned);
        Assert.Empty(returned.Solo.Turns);
        Assert.Empty(retry.Solo.Turns);
        Assert.Equal(Prayer.Return, returned.Solo.Opening.OpeningEvents[^1].Prayer);
        Assert.Equal(retry.Solo.Opening.OpeningEvents, returned.Solo.Opening.OpeningEvents.SkipLast(1));
    }

    [Theory]
    [InlineData(RunMode.OneLife, ChallengeId.None)]
    [InlineData(RunMode.Challenge, ChallengeId.NoFlask)]
    [InlineData(RunMode.Challenge, ChallengeId.SelfReliant)]
    public void RecordedHeroKeepsTheRestrictionsOfTheOriginalRun(RunMode mode, ChallengeId challenge)
    {
        var rules = new RunRules(mode, challenge);
        var run = Campaign.Start("Юра", CharacterClassEnum.Ranger, 39, rules);
        Assert.True(run.Play(new Decision.Enter(Route.Treasury)));
        _file.Store.Write(run);
        BattleRecordingFile.Export(Save, Recording);
        Assert.Equal(rules, BattleRecordingFile.Read(Recording).Solo!.Hero.Rules);
    }

    [Fact]
    public void JointDefenceAdvancesTheRecordingOnlyWhenThePartnerConfirms()
    {
        var party = PartyReplayTests.Fight(3);
        int entrance = party.History.Count - 1;
        int seat = party.Battle!.ActiveSeat!.Value;
        int partner = (seat + 1) % party.Heroes.Count;
        Assert.True(party.Play(seat, new PartyDecision.Brace(seat, partner)));
        Assert.True(party.Play(partner, new PartyDecision.Confirm(partner, party.Pending!.Number)));
        var journal = PartyHistory.Journal(party);
        _file.Store.CreateNetwork(journal);
        BattleRecordingFile.Export(Save, Recording);
        var replay = BattleRecordingFile.Read(Recording);
        Assert.Null(replay.Solo);
        Assert.Equal([entrance, entrance + 2], replay.PartyPositions);
        Assert.Equal(party.Battle.Events, replay.Party!.Battle!.Events);
        Assert.Equal(party.History, replay.Party.History);
        Assert.All(replay.Party.Heroes, hero => Assert.NotEqual("Лис", hero.Name));
        Assert.NotEqual(party.AttemptId, replay.Party.AttemptId);
        string text = File.ReadAllText(Recording);
        Assert.DoesNotContain(journal.AttemptId.ToString(), text);
        Assert.DoesNotContain(journal.Commits[0].RequestId.ToString(), text);
        Assert.DoesNotContain("HostSeat", text);
        Assert.DoesNotContain("Roster", text);
    }

    [Fact]
    public void GoingBackToTheOfferRestoresThePartnersManaAndLeavesTheResultIntact()
    {
        var source = PartyReplayTests.Fight(3);
        int seat = source.Battle!.ActiveSeat!.Value;
        int partner = (seat + 1) % 3;
        int mana = source.Battle.Members[partner].Mana;
        var brace = new PartyDecision.Brace(seat, partner);
        Assert.True(source.Play(seat, brace));
        int consent = source.History.Count;
        Assert.True(source.Play(partner, new PartyDecision.Confirm(partner, source.Pending!.Number)));
        int remaining = source.Battle.Members[partner].Mana;
        Assert.True(remaining < mana);

        var cursor = new PartyReviewCursor(source);
        Assert.Equal(brace, cursor.OrderAt(consent));
        Assert.Equal(remaining, cursor.Through(consent + 1).Battle!.Members[partner].Mana);
        Assert.Equal(mana, cursor.Through(consent).Battle!.Members[partner].Mana);
        Assert.Equal(remaining, source.Battle.Members[partner].Mana);
        Assert.Equal(remaining, cursor.Through(consent + 1).Battle!.Members[partner].Mana);
    }

    [Fact]
    public void ExportRequiresAnEncounterAndAnUnusedFileName()
    {
        Assert.Throws<InvalidDataException>(() => BattleRecordingFile.Export(Save, Recording));
        Assert.False(File.Exists(Save));
        _file.Store.Write(FirstVictory("Марья"));
        foreach (int number in new[] { -1, 0, 2 })
            Assert.Throws<InvalidDataException>(() => BattleRecordingFile.Export(Save, Recording, number));
        Assert.False(File.Exists(Recording));
        Assert.Throws<InvalidDataException>(() => BattleRecordingFile.Export(Save, Save));
        File.WriteAllText(Recording, "Другая запись");
        Assert.Throws<IOException>(() => BattleRecordingFile.Export(Save, Recording));
        Assert.Equal("Другая запись", File.ReadAllText(Recording));
    }

    [Fact]
    public void AnotherRulesEditionIsRejectedBeforeReadingAnyCommands()
    {
        _file.Store.Write(FirstVictory("Марья"));
        BattleRecordingFile.Export(Save, Recording);
        var document = JsonNode.Parse(File.ReadAllBytes(Recording))!;
        document["Version"] = RulesEdition.Version + 1;
        document["Decisions"] = "неизвестное действие";
        File.WriteAllText(Recording, document.ToJsonString());
        var error = Assert.Throws<InvalidDataException>(() => BattleRecordingFile.Read(Recording));
        Assert.Contains("текущей версии", error.Message);
    }

    [Fact]
    public void ChangingTheSeedBreaksTheChecksum()
    {
        _file.Store.Write(FirstVictory("Марья"));
        BattleRecordingFile.Export(Save, Recording);
        var document = JsonNode.Parse(File.ReadAllBytes(Recording))!;
        document["Seed"] = 1;
        File.WriteAllText(Recording, document.ToJsonString());
        var error = Assert.Throws<InvalidDataException>(() => BattleRecordingFile.Read(Recording));
        Assert.Contains("Контрольная сумма", error.Message);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("""{"action":"enter","Prayer":"None","Route":"Treasury"}""")]
    [InlineData("""{"action":"buy","Index":1}""")]
    public void ValidDigestCannotExtendAVictoryWithTheNextCampDecision(string extra)
    {
        _file.Store.Write(FirstVictory("Марья"));
        BattleRecordingFile.Export(Save, Recording);
        var document = JsonNode.Parse(File.ReadAllBytes(Recording))!;
        document["Decisions"]!.AsArray().Add(JsonNode.Parse(extra));
        document["Digest"] = "";
        document["Digest"] = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(document)));
        File.WriteAllText(Recording, document.ToJsonString());
        var error = Assert.Throws<InvalidDataException>(() => BattleRecordingFile.Read(Recording));
        Assert.Contains("лишние решения", error.Message);
    }

    [Fact]
    public void AnUnfinishedVoteCannotBePassedOffAsTheLastStepOfAFight()
    {
        var run = PartyReplayTests.Fight(3);
        int seat = run.Battle!.ActiveSeat!.Value;
        Assert.True(run.Play(seat, new PartyDecision.Brace(seat, (seat + 1) % 3)));
        Assert.Throws<InvalidDataException>(() =>
            BattleRecording.ReplayParty(run.Seed, run.Roster.Select(m => m.Class), 1, run.History));
    }

    [Fact]
    public void AnOversizedOrTruncatedRecordingNeverStartsPlayback()
    {
        _file.Store.Write(FirstVictory("Марья"));
        BattleRecordingFile.Export(Save, Recording);
        using (var stream = File.OpenWrite(Recording)) stream.SetLength(stream.Length - 1);
        Assert.Throws<InvalidDataException>(() => BattleRecordingFile.Read(Recording));
        using (var stream = File.OpenWrite(Recording)) stream.SetLength(4 * 1024 * 1024 + 1);
        Assert.Throws<InvalidDataException>(() => BattleRecordingFile.Read(Recording));
    }
}
