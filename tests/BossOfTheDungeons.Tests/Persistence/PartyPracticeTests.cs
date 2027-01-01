using BossOfTheDungeons.Tests.Progression;

namespace BossOfTheDungeons.Tests.Persistence;

public sealed class PartyPracticeTests
{
    [Fact]
    public void TheOfferAndThePartnersVoteBothStartBeforeEitherHeroPaysForTheShield()
    {
        var saved = BattleRecordingFile.Read(BattleExamples.PathTo("brace"));
        var source = saved.Party!;
        Assert.Null(PartyPracticePoint.At(source, 0));
        int vote = saved.PartyPositions[^1];
        var pair = new PartyDecision.Brace(0, 1);
        Assert.Equal(1, source.Battle!.ActiveSeat);
        Assert.All(source.Battle.Members, member => Assert.Equal((6, 11), (member.Mana, member.Barrier)));
        foreach (int i in new[] { vote - 1, vote })
        {
            var point = Assert.IsType<PartyPracticePoint>(PartyPracticePoint.At(source, i));
            Assert.Equal(pair, point.Suggested);
            Assert.True(point.CanContinue);
            var practice = point.Start();
            Assert.Equal(0, practice.Run.Battle!.ActiveSeat);
            Assert.False(practice.Play(1, pair));
            Assert.True(practice.Play(0, pair));
            var yes = new PartyDecision.Confirm(1, practice.Run.Pending!.Number);
            Assert.False(practice.Play(0, yes));
            Assert.Equal(0, practice.Count);
            Assert.All(practice.Run.Battle.Members, member => Assert.Equal((7, 0), (member.Mana, member.Barrier)));

            Assert.True(practice.Play(1, yes));
            Assert.False(practice.Play(1, yes));
            Assert.Equal(1, practice.Count);
            Assert.Equal(source.Battle.Events, practice.Run.Battle.Events);
            Assert.Equal(1, practice.Run.Battle.ActiveSeat);
            Assert.All(practice.Run.Battle.Members, member => Assert.Equal((6, 11), (member.Mana, member.Barrier)));

            Assert.True(practice.Undo());
            Assert.False(practice.Undo());
            Assert.Null(practice.Run.Pending);
            Assert.Equal(0, practice.Run.Battle!.ActiveSeat);
            Assert.All(practice.Run.Battle.Members, member => Assert.Equal((7, 0), (member.Mana, member.Barrier)));
            Assert.True(practice.Play(0, new PartyDecision.Act(0, Command.Attack(SkillId.Cover, 1))));
            Assert.True(practice.Run.Battle.Members[1].Barrier > 0);
            Assert.Equal(7, practice.Run.Battle.Members[1].Mana);
            Assert.Equal(6, source.Battle.Members[1].Mana);
        }
    }

    [Fact]
    public void DeclineAndUndoRestoreTheSparkAndTheFallenMageWithoutChangingTheRecordingOrTheSave()
    {
        var path = BattleExamples.PathTo("spark");
        var original = File.ReadAllBytes(path);
        var recording = BattleRecordingFile.Read(path);
        using var file = new SaveFile();
        file.Store.CreateNetwork(PartyHistory.Journal(recording.Party!));
        var database = File.ReadAllBytes(file.Store.Location);
        var source = file.Store.ReadForReview()!.Party!;
        int last = recording.PartyPositions[^1];
        var request = new PartyDecision.Revive(0, 2, Rescue.Spark);
        foreach (int i in new[] { last - 2, last - 1, last })
        {
            var point = Assert.IsType<PartyPracticePoint>(PartyPracticePoint.At(source, i));
            Assert.Equal(request, point.Suggested);
            var practice = point.Start();
            Assert.Null(practice.Run.Pending);
            Assert.Equal(last - 2, practice.Run.History.Count);
            Assert.False(practice.Play(0, request with { Item = Rescue.Seal }));
            Assert.False(practice.Play(0, request with { To = 1 }));
            Assert.True(practice.Play(0, request));
            int number = practice.Run.Pending!.Number;
            var owner = new PartyDecision.Confirm(0, number);
            var mage = new PartyDecision.Confirm(2, number);
            Assert.True(practice.Play(0, owner));
            Assert.False(practice.Play(0, owner));
            Assert.True(practice.Play(2, new PartyDecision.Decline(2, number)));
            Assert.Equal(last - 2, practice.Run.History.Count);
            Assert.Equal(0, practice.Count);
            Assert.Null(practice.Run.Pending);
            Assert.False(practice.Play(2, mage));
            Assert.True(practice.Play(0, request));
            Assert.True(practice.Play(2, mage));
            Assert.Equal(1, practice.Run.Heroes[0].Count(Rescue.Spark));
            Assert.False(practice.Run.Alive(2));
            var comparison = practice.Comparison();
            Assert.Contains("Запись · Бой не завершён · Ход · Герой 3", comparison[0]);
            Assert.Contains("Потрачено искр 1", comparison[1]);
            Assert.Contains("Герой 3 · Жизнь 14", comparison[3]);
            Assert.Contains("Проба · Бой не завершён · Ход · Герой 1", comparison[4]);
            Assert.Contains("Потрачено искр 0", comparison[5]);
            Assert.Contains("Герой 3 · Пал", comparison[7]);
            Assert.True(practice.Undo());
            Assert.False(practice.Undo());
            Assert.True(practice.Play(0, request));
            Assert.True(practice.Play(2, mage));
            Assert.True(practice.Play(0, owner));
            Assert.Equal(1, practice.Count);
            Assert.Equal(0, practice.Run.Heroes[0].Count(Rescue.Spark));
            var after = practice.Run.Battle!;
            Assert.True(after.Members[2].Raised);
            Assert.Equal(22, Assert.Single(after.Events, e => e.Event.Kind == EventKind.Revived).Event.Amount);
            Assert.Equal(14, after.Members[2].Life);
            Assert.Equal(2, after.ActiveSeat);
            Assert.Equal(source.Battle!.Events, after.Events);
            Assert.True(practice.Undo());
            Assert.Null(practice.Run.Pending);
            Assert.Equal(1, practice.Run.Heroes[0].Count(Rescue.Spark));
            Assert.False(practice.Run.Battle!.Members[2].Raised);
            Assert.False(practice.Run.Alive(2));
            Assert.Equal(0, practice.Run.Battle.ActiveSeat);
            Assert.Equal(14, source.Battle.Members[2].Life);
        }
        Assert.Equal(database, File.ReadAllBytes(file.Store.Location));
        Assert.Equal(original, File.ReadAllBytes(path));
    }

    [Fact]
    public void ContinuingAfterTheRescueNeverRewindsPastTheMagesTurn()
    {
        var saved = BattleRecordingFile.Read(BattleExamples.PathTo("spark"));
        var source = saved.Party!;
        Assert.False(PartyPracticePoint.At(source, saved.PartyPositions[^2])!.CanContinue);
        var practice = PartyPracticePoint.At(source, saved.PartyPositions[^1])!.Start(continueBattle: true);
        Assert.Equal(2, practice.Run.Battle!.ActiveSeat);
        Assert.False(practice.Undo());
        Assert.True(practice.Play(2, new PartyDecision.Act(2, Command.Guard)));
        Assert.True(practice.Undo());
        Assert.False(practice.Undo());
        Assert.Equal(source.History, practice.Run.History);
        Assert.Equal(0, practice.Run.Heroes[0].Count(Rescue.Spark));
        Assert.Equal(2, practice.Run.Battle!.ActiveSeat);
        Assert.Equal(14, practice.Run.Battle.Members[2].Life);
    }

    [Fact]
    public void ReplayingTheFirstVictoryStopsBeforeTheNextRoomAndCanRewindTheLastBlow()
    {
        var source = PartyCampaign.Start([new("Ива", CharacterClassEnum.Warrior), new("Влас", CharacterClassEnum.Warrior)], 335);
        PartyCampaignTests.Agree(source, new Decision.Enter(Route.Treasury));
        int entrance = source.History.Count - 1;
        PartyCampaignTests.Win(source);
        int last = source.History.Count - 1;
        var victory = source.LastBattle!;
        PartyCampaignTests.Agree(source, new Decision.Enter(Route.Treasury));

        Assert.Null(PartyPracticePoint.At(source, -1));
        Assert.Null(PartyPracticePoint.At(source, source.History.Count));
        var first = PartyPracticePoint.At(source, entrance)!.Start();
        Assert.Null(first.Run.Pending);
        Assert.Equal(entrance + 1, first.Run.History.Count);
        Assert.Equal(1, first.Run.Battle!.Room.Depth);
        var point = Assert.IsType<PartyPracticePoint>(PartyPracticePoint.At(source, last));
        Assert.False(point.CanContinue);
        var practice = point.Start();
        var hit = Assert.IsType<PartyDecision.Act>(point.Suggested);
        Assert.True(practice.Play(hit.Seat, hit));
        Assert.True(practice.Finished);
        Assert.True(practice.Run.LastBattle!.Won);
        Assert.Equal(last + 1, practice.Original.History.Count);
        Assert.Equal(victory.Events, practice.Original.LastBattle!.Events);
        var comparison = practice.Comparison();
        Assert.Contains($"Ива · Жизнь {victory.Members[0].Life} · Барьер", comparison[1]);
        Assert.Equal(comparison[1], comparison[4]);
        Assert.False(practice.Play(0, new PartyDecision.Personal(0, new Decision.Rest())));
        Assert.True(practice.Undo());
        Assert.Equal(0, practice.Run.Cleared);
        Assert.True(practice.Play(hit.Seat, hit));
        Assert.Equal(victory.Events, practice.Run.LastBattle!.Events);
        practice.Retry();
        Assert.False(practice.Finished);
        Assert.Equal(0, practice.Count);
        Assert.Equal(2, source.Battle!.Room.Depth);
    }

    [Fact]
    public void TheLastWarriorDiesInTheAmbushBeforeAnyoneCanTryAMove()
    {
        // On seed 91 the first two altars leave one warrior alive. Without
        // a rest the third ambush kills him on the entrance vote itself.
        var party = PartyCampaign.Start([new("Ива", CharacterClassEnum.Warrior), new("Влас", CharacterClassEnum.Warrior)], 91);
        for (int floor = 1; floor <= 2; floor++)
        {
            PartyCampaignTests.Agree(party, new Decision.Enter(Route.Altar));
            while (party.Battle is { ActiveSeat: int seat } battle)
            {
                int target = battle.Members[seat].Provoker ??
                    Enumerable.Range(0, battle.Enemies.Count).First(i => battle.Enemies[i].Alive);
                var attack = Command.Attack(SkillId.SteelStrike, target);
                if (battle.Blocked(new(seat, attack)) != null) attack = Command.Attack(SkillId.Basic, target);
                Assert.True(party.Play(seat, new PartyDecision.Act(seat, attack)));
            }
        }
        int offer = party.History.Count;
        PartyCampaignTests.Agree(party, new Decision.Enter(Route.Altar));

        Assert.Equal(CampaignState.Fallen, party.State);
        Assert.True(party.ResolvedCombat);
        Assert.Null(PartyPracticePoint.At(party, offer));
        Assert.Null(PartyPracticePoint.At(party, party.History.Count - 1));
    }

    [Fact]
    public void ReturningToTheSameRoomDoesNotGrantASecondPrayer()
    {
        var party = PartyCampaignTests.AtlasStart();
        Assert.True(party.Play(1, new PartyDecision.Personal(1, new Decision.BuyPrayer(Prayer.Return))));
        PartyCampaignTests.Agree(party, new Decision.Venture(District.Gardens, false));
        PartyCampaignTests.Win(party);
        var next = new Decision.Venture(District.Gardens, true);
        Assert.True(party.Play(0, new PartyDecision.Propose(0, next with { Prayer = Prayer.Return }, 1)));
        int number = party.Pending!.Number;
        foreach (int seat in party.Pending.Waiting)
            Assert.True(party.Play(seat, new PartyDecision.Confirm(seat, number)));
        while (party.Battle is { ActiveSeat: int seat } battle)
        {
            int target = battle.Members[seat].Provoker ??
                Enumerable.Range(0, battle.Enemies.Count).MaxBy(i => battle.Enemies[i].Health);
            Assert.True(party.Play(seat, new PartyDecision.Act(seat, Command.Attack(SkillId.Basic, target))));
        }
        Assert.True(party.LastReturned);
        int hit = party.History.Count - 1;
        PartyCampaignTests.Agree(party, next);
        var first = PartyPracticePoint.At(party, hit)!.Start();
        var second = PartyPracticePoint.At(party, party.History.Count - 1)!.Start();

        var order = party.History[hit];
        Assert.True(first.Play(order.Seat, order));
        Assert.True(first.Finished);
        Assert.Contains("Проба · Молитва о возврате", first.Comparison()[3]);
        Assert.Equal(first.Run.LastBattle!.Room.Depth, second.Run.Battle!.Room.Depth);
        Assert.False(second.Run.LastReturned);
        Assert.Equal(Prayer.None, second.Run.Battle.Prayer);
        Assert.Contains("Проба · Бой не завершён", second.Comparison()[3]);
    }
}
