using BossOfTheDungeons.Application.Workshop;
using BossOfTheDungeons.Infrastructure.Workshop;
using BossOfTheDungeons.Tests.Workshop;

namespace BossOfTheDungeons.Tests.Network;

public sealed class WorkshopRoomTests
{
    private static readonly string[] Names = ["Ива", "Лис", "Иней", "Руна"];
    private readonly Dictionary<string, RoomView> _views = [];
    private readonly HallPack _pack = ModFile.Read(ModFileTests.Example);
    private PartyRoom _room = null!;
    private ModStamp Stamp => ModStamp.From(_pack);
    private JoinRequest Guest(int i) => new(Names[i], CharacterClassEnum.Warrior, Mod: Stamp);
    private static string Connection(int i) => i == 0 ? PartyRoom.Local : Names[i];
    private RoomView View(int i) => i == 0 ? _room.HostView() : _views[Connection(i)];

    private void Open(int size = 2, HallPack? pack = null)
    {
        _room = new(new(Names[0], CharacterClassEnum.Warrior), size, 37, pack ?? _pack, new PartyBoard());
        _room.Updated += (client, state) => _views[client] = state;
    }

    private void Admit(int i, ModStamp? stamp = null)
    {
        Assert.True(_room.Join(Connection(i), Guest(i) with { Mod = stamp ?? Stamp }).Accepted);
        Take(0, "allow-");
    }

    private GameRequest Request(int seat, string action)
    {
        var v = View(seat);
        return new(v.Attempt, v.Generation, v.Revision, Guid.NewGuid(), action, Sequence: v.Sequence);
    }

    private GameRequest Pick(int seat, string prefix) =>
        Request(seat, Assert.Single(View(seat).Choices, c => c.Id.StartsWith(prefix, StringComparison.Ordinal)).Id);

    private GameRequest Take(int seat, string prefix)
    {
        var request = Pick(seat, prefix);
        var reply = _room.Send(Connection(seat), request);
        Assert.True(reply.Accepted, reply.Message);
        return request;
    }

    private void Win()
    {
        for (int i = 0; i < 40 && View(0).Battle is { } battle; i++)
            Take(battle.ActiveSeat!.Value, "hit:basic:0");
        Assert.Null(View(0).Battle);
        Assert.NotEmpty(View(0).Choices);
    }

    [Fact]
    public void NoAdmissionAcrossModesOrMismatchedPacksAndNoUntrustedTextInReplies()
    {
        Open();
        var request = Guest(1);
        void Refuse(JoinRequest guest, string reason)
        {
            var rejection = _room.Join(Connection(1), guest);
            Assert.False(rejection.Accepted);
            Assert.Null(rejection.State);
            Assert.Contains(reason, rejection.Message);
            Assert.DoesNotContain('\u001b', rejection.Message);
            Assert.Empty(View(0).Choices);
        }
        Refuse(request with { Mod = null }, Stamp.Checksum);
        Refuse(request with { Protocol = RoomProtocol.Version - 1 }, "Обновите клиент");
        Refuse(request with { Mod = Stamp with { Id = "another" } }, Stamp.Id);
        Refuse(request with { Mod = Stamp with { Schema = 2 } }, "схемы");
        Refuse(request with { Mod = Stamp with { Id = "unsafe\u001b" } }, "Некорректные");
        Refuse(request with { Mod = Stamp with { Checksum = new string('a', 64) } }, Stamp.Checksum);
        Refuse(request with { Mod = Stamp with { Checksum = "" } }, "Некорректные");
        Assert.True(_room.Join(Connection(1), request).Accepted);
        Assert.DoesNotContain(View(0).Choices, c => c.Id.StartsWith("ready-", StringComparison.Ordinal));

        _room = new(new(Names[0], CharacterClassEnum.Warrior), 2, 37,
            new InMemoryJournalStore(() => null, _ => Assert.Fail("Unexpected journal write.")),
            NetworkJournalJson.Instance, new PartyBoard());
        Refuse(request, "без --mod");
        Assert.True(_room.Join(Connection(1), request with { Mod = null }).Accepted);
    }

    [Theory]
    [InlineData(2, "mint", "+25 золота")]
    [InlineData(3, "quarry", "+3 оск.")]
    [InlineData(4, "mint", "+25 золота")]
    public void EverySeatMustMatchAndVoteBeforeAnExitCanPay(int size, string exit, string prize)
    {
        Open(size);
        for (int i = 1; i < size; i++)
        {
            Assert.False(_room.Join(Connection(i), Guest(i) with { Mod = null }).Accepted);
            Assert.DoesNotContain(View(0).Choices, c => c.Id.StartsWith("ready-", StringComparison.Ordinal));
            Admit(i);
        }
        for (int i = 0; i < size; i++)
        {
            Assert.Equal(Stamp, View(i).Mod);
            Assert.Contains(View(i).Lines, line => line.Contains(Stamp.Checksum));
            Assert.Null(View(i).Battle);
            Take(i, "ready-");
        }
        Assert.Equal("Развилка", View(0).HallTitle);
        Assert.Equal(EnemyKind.Guard, Assert.Single(View(0).Battle!.Enemies).Kind);
        Assert.DoesNotContain(View(0).Choices, c => c.Id.StartsWith("handoff:", StringComparison.Ordinal));
        Assert.False(_room.Send(PartyRoom.Local, Request(0, "handoff:1")).Accepted);
        Assert.False(_room.Send(PartyRoom.Local, Request(0, "exit:" + exit)).Accepted);
        Win();
        int revision = View(0).Revision;
        Assert.Empty(View(1).Choices);
        Assert.Equal(["exit:mint", "exit:quarry"], View(0).Choices.Select(c => c.Id));
        Assert.False(_room.Send(Connection(1), Request(1, "exit:" + exit)).Accepted);
        var preview = _room.Send(PartyRoom.Local, Pick(0, "exit:" + exit) with { Preview = true });
        Assert.True(preview.Accepted);
        Assert.Contains(preview.Preview!, l => l.Contains(prize));
        Take(0, "exit:" + exit);
        var stale = Pick(1, "yes-");
        Take(1, "no-");
        Take(0, "exit:" + exit);
        Assert.False(_room.Send(Connection(1), stale).Accepted);
        for (int i = 0; i < size - 1; i++)
        {
            Assert.Contains(View(i).Lines, l => l.Contains(prize));
            Take(i, "yes-");
            Assert.Equal(revision, View(0).Revision);
        }
        var final = Take(size - 1, "yes-");
        Assert.Equal(revision + 1, View(0).Revision);
        Assert.Equal(revision + 1, _room.Send(Connection(size - 1), final).AppliedAt);
        for (int i = 0; i < size; i++)
        {
            Assert.Contains(View(i).Lines, l => l.Contains("Маршрут пройден"));
            Assert.Contains(View(i).Lines, l => l.Contains("Последняя награда") && l.Contains(prize));
            Assert.Empty(View(i).Choices);
        }
        Assert.False(_room.Send(PartyRoom.Local, Request(0, "exit:" + exit)).Accepted);
        Assert.Equal(revision + 1, View(0).Revision);
    }

    [Fact]
    public void AReconnectMustPresentThePinnedPackBeforeItCanEvictAnExistingSeat()
    {
        Open();
        Admit(1);
        Take(0, "ready-");
        Take(1, "ready-");
        var identity = Guest(1) with { Ticket = View(1).Ticket };
        var switched = identity with { Mod = Stamp with { Id = "other" } };
        Assert.False(_room.Join("malformed", switched).Accepted);
        Take(1, "signal:ready");
        _room.Leave(Connection(1));
        Assert.False(_room.Join("malformed", switched).Accepted);
        Assert.DoesNotContain(View(0).Choices, c => c.Id.StartsWith("resume-", StringComparison.Ordinal));
        var back = _room.Join(Connection(1), identity);
        Assert.True(back.Accepted);
        Assert.Equal(Stamp, back.State!.Mod);
        Take(0, "resume-");
        Take(1, "resume-");
        Win();
    }

    [Fact]
    public void PassingToTheSecondHallReplaysTheFirstWithoutSavingOrOpeningCamp()
    {
        var pack = ModFile.Read(Path.Combine(Path.GetDirectoryName(ModFileTests.Example)!, "bear.json"));
        Open(pack: pack);
        var route = new WorkshopPartyJournal(pack);
        var trial = PartyCampaign.Start([new(Names[0], CharacterClassEnum.Warrior),
            new(Names[1], CharacterClassEnum.Warrior)], 37, entry: route.Entry);
        Assert.Throws<InvalidDataException>(() => NetworkJournal.Start(NetworkJournalJson.Instance, trial));
        Assert.False(_room.Join(Connection(1), Guest(1)).Accepted);
        Admit(1, ModStamp.From(pack));
        Take(1, "ready-");
        Take(0, "ready-");
        Win();
        Take(0, "exit:quarry");
        Take(0, "yes-");
        var approved = Take(1, "yes-");
        var battle = View(1).Battle!;
        Assert.Equal(EnemyKind.Bear, Assert.Single(battle.Enemies).Kind);
        Assert.Equal(9, battle.Depth);
        Assert.Equal("Логово пепельного зверя", View(0).HallTitle);
        Assert.True(_room.Send(Connection(1), approved).Accepted);
        Win();
        Assert.Equal("exit:mint", Assert.Single(View(0).Choices).Id);
        Take(0, "exit:mint");
        Take(0, "yes-");
        Take(1, "yes-");
        Assert.Contains(View(1).Lines, l => l.Contains("Маршрут пройден · залов 2"));
    }
}
