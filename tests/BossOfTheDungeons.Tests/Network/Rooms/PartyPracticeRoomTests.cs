using BossOfTheDungeons.Tests.Persistence;

namespace BossOfTheDungeons.Tests.Network;

public sealed class PartyPracticeRoomTests
{
    private readonly Dictionary<string, RoomView> _views = [];
    private PartyRoom _room = null!;
    private static string Connection(int seat) => seat == 0 ? PartyRoom.Local : $"guest-{seat}";
    private RoomView View(int seat) => seat == 0 ? _room.HostView() : _views[Connection(seat)];

    private void Open(string example, int turn = 1)
    {
        _room = new(BattleRecordingFile.Read(BattleExamples.PathTo(example)), turn, new PartyBoard());
        _room.Updated += (client, state) => _views[client] = state;
    }

    private void Admit(int seat, CharacterClassEnum hero)
    {
        Assert.True(_room.Join(Connection(seat), new($"Герой {seat + 1}", hero)).Accepted);
        Choose(0, Assert.Single(View(0).Choices, c => c.Id.StartsWith("allow-", StringComparison.Ordinal)).Id);
    }

    private GameRequest Choose(int seat, string action)
    {
        var request = View(seat).Request(Assert.Single(View(seat).Choices, c => c.Id == action).Id);
        var reply = _room.Send(Connection(seat), request);
        Assert.True(reply.Accepted, reply.Message);
        return request;
    }

    [Fact]
    public void FourPlayersCanStartAtTheEntranceAndUndoCoverOnlyWithAllFourVotes()
    {
        var source = PartyReplayTests.Fight(4);
        var recording = BattleRecording.ReplayParty(source.Seed, source.Roster.Select(m => m.Class), 1, source.History);
        _room = new(recording, 1, new PartyBoard());
        _room.Updated += (client, state) => _views[client] = state;
        for (int i = 1; i < 4; i++) Admit(i, CharacterClassEnum.Shadow);
        var before = View(3).Battle!;
        Choose(0, "hit:cover:3");
        var after = View(3).Battle!;
        Assert.True(after.Heroes[3].Barrier > before.Heroes[3].Barrier);
        Assert.True(after.Heroes[0].Mana < before.Heroes[0].Mana);
        Assert.Equal(before.Heroes[3].Mana, after.Heroes[3].Mana);
        Choose(3, "practice:undo");
        Choose(0, "practice:agree");
        Choose(2, "practice:agree");
        Assert.Equal(1, View(1).Generation);
        Choose(1, "practice:agree");
        Assert.Equal(2, View(1).Generation);
        Assert.Equal(before.Heroes[0].Mana, View(2).Battle!.Heroes[0].Mana);
        Assert.Equal(before.Heroes[3].Barrier, View(0).Battle!.Heroes[3].Barrier);
    }

    [Fact]
    public void ThePartnerOwnsTheShieldVoteAndBothMustAgreeToRewindIt()
    {
        Open("brace");
        Assert.True(View(0).IsPractice);
        Assert.False(_room.Send(PartyRoom.Local, View(0).Request("guard")).Accepted);
        Assert.False(_room.Join("wrong", new("Герой 2", CharacterClassEnum.Mage)).Accepted);
        Admit(1, CharacterClassEnum.Shadow);
        Assert.False(_room.Send(PartyRoom.Local, View(0).Request("handoff:1")).Accepted);
        var preview = _room.Send(PartyRoom.Local, View(0).Request("brace:1", preview: true));
        Assert.NotEmpty(preview.Preview!);
        Assert.Equal(0, View(1).Revision);
        Choose(0, "brace:1");
        Assert.False(_room.Send(PartyRoom.Local, View(0).Request("yes")).Accepted);
        var stale = View(1).Request("yes");
        Choose(1, "no");
        Assert.All(View(0).Battle!.Heroes, hero => Assert.Equal(7, hero.Mana));
        Choose(0, "brace:1");
        Assert.False(_room.Send(Connection(1), stale).Accepted);
        var consent = Choose(1, "yes");
        Assert.True(_room.Send(Connection(1), consent).Accepted);
        Assert.Equal(1, View(0).Revision);
        Assert.All(View(1).Battle!.Heroes, hero => Assert.Equal((6, 11), (hero.Mana, hero.Barrier)));
        Assert.Equal(1, View(0).Battle!.ActiveSeat);
        Choose(1, "practice:undo");
        Assert.False(_room.Send(Connection(1), View(1).Request("guard")).Accepted);
        Choose(0, "practice:cancel");
        Assert.Equal(1, View(0).Battle!.ActiveSeat);
        Choose(0, "practice:undo");
        Choose(1, "practice:agree");
        Assert.Equal(0, View(1).Battle!.ActiveSeat);
        Assert.All(View(0).Battle!.Heroes, hero => Assert.Equal((7, 0), (hero.Mana, hero.Barrier)));
        Assert.False(_room.Send(Connection(1), consent).Accepted);
        Assert.DoesNotContain(View(1).Choices, c => c.Id == "practice:undo");
    }

    [Fact]
    public void TheFallenMageCanRejoinAndConsentButTheOtherWarriorCannotAnswerForHim()
    {
        Open("spark", 7);
        Admit(1, CharacterClassEnum.Warrior);
        Admit(2, CharacterClassEnum.Mage);
        Choose(0, "revive:2");
        Choose(0, "yes");
        Assert.False(_room.Send(Connection(1), View(1).Request("yes")).Accepted);
        Assert.Equal(0, View(2).Battle!.Heroes[2].Life);
        string ticket = Assert.IsType<string>(View(2).Ticket);
        var old = View(2).Request("yes");
        _room.Leave(Connection(2));
        Assert.Empty(View(0).Choices);
        Assert.True(_room.Join(Connection(2), new("Герой 3", CharacterClassEnum.Mage, Ticket: ticket)).Accepted);
        Assert.False(_room.Send(Connection(2), old).Accepted);
        Assert.Equal(0, View(0).Revision);
        Choose(0, "revive:2");
        Choose(2, "yes");
        Assert.Equal(0, View(0).Revision);
        Choose(0, "yes");
        Assert.Equal(1, View(2).Revision);
        Assert.Equal(2, View(2).Battle!.ActiveSeat);
        Assert.Equal(14, View(0).Battle!.Heroes[2].Life);
        var report = _room.Send(Connection(1), View(1).Request("practice:compare", preview: true));
        Assert.Contains(report.Preview!, line => line.Contains("Потрачено искр 1", StringComparison.Ordinal));
        Choose(2, "practice:retry");
        Choose(0, "practice:agree");
        Assert.Equal(14, View(1).Battle!.Heroes[2].Life);
        Choose(1, "practice:agree");
        Assert.Equal(0, View(2).Battle!.Heroes[2].Life);
        Assert.Contains(View(0).Choices, c => c.Id == "revive:2");
    }

    [Fact]
    public void StartingAfterTheLastOrderOnlyAllowsUndoInsideThePractice()
    {
        Open("brace", 2);
        Admit(1, CharacterClassEnum.Shadow);
        Assert.Equal(1, View(1).Battle!.ActiveSeat);
        Assert.False(_room.Send(PartyRoom.Local, View(0).Request("practice:undo")).Accepted);
        for (int i = 0; i < 80 && View(0).Battle is { } battle; i++)
        {
            int seat = battle.ActiveSeat!.Value;
            Choose(seat, View(seat).Choices.First(c => c.Id.StartsWith("hit:basic:", StringComparison.Ordinal)).Id);
        }
        Assert.NotNull(View(0).FinalBattle);
        Assert.All(View(1).Choices, c => Assert.True(c.Id is "practice:undo" or "practice:retry"));
        Assert.False(_room.Send(PartyRoom.Local, View(0).Request("section-shop")).Accepted);
        Assert.Contains(View(1).Lines, line => line.StartsWith("Проба ·", StringComparison.Ordinal));
        Choose(0, "practice:undo");
        Choose(1, "practice:agree");
        Assert.NotNull(View(1).Battle);
        Assert.Null(View(1).FinalBattle);
    }

    [Theory]
    [InlineData("fireball", 1)]
    [InlineData("brace", 0)]
    [InlineData("brace", 3)]
    public void AnInvalidStartingPointNeverOpensARoom(string name, int turn)
    {
        Assert.Throws<InvalidDataException>(() => Open(name, turn));
    }
}
