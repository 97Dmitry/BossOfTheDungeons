using System.Text;
using BossOfTheDungeons.Tests.Persistence;
using BossOfTheDungeons.Tests.Progression;

namespace BossOfTheDungeons.Tests.Network;

public sealed class PartyRoomHandoffTests
{
    private const string Owner = PartyRoom.Local;
    private const string Guest = "guest";
    private const string Third = "third";
    private static readonly JoinRequest Mage = new("Ива", CharacterClassEnum.Mage);
    private static readonly JoinRequest Warrior = new("Лис", CharacterClassEnum.Warrior);
    private readonly Dictionary<string, RoomView> _views = [];
    private PartyRoom _room = null!;
    private NetworkJournal? _disk;
    private NetworkJournal Disk => Assert.IsType<NetworkJournal>(_disk);
    private Action<NetworkJournal>? _write;
    private bool _cannotRead;

    private void Open(int size = 2)
    {
        bool start = _disk == null;
        _room = new PartyRoom(start ? new PartyMember(Warrior.Name, Warrior.Class) : null,
            start ? size : null, start ? 37 : null, new InMemoryJournalStore(() => _cannotRead ? throw new IOException() : _disk,
            next => { if (_write == null) _disk = next; else _write(next); }),
            NetworkJournalJson.Instance, new PartyBoard());
        _views.Clear();
        _room.Updated += (client, state) => _views[client] = state;
        if (!start) return;
        Admit(Guest, Mage);
        if (size == 3) Admit(Third, new("Иней", CharacterClassEnum.Shadow));
        Take(Owner, "ready-");
        Take(Guest, "ready-");
        if (size == 3) Take(Third, "ready-");
    }

    private void Admit(string client, JoinRequest request)
    {
        Assert.True(_room.Join(client, request).Accepted);
        Take(Owner, "allow-");
    }

    private RoomView View(string client) => client == Owner ? _room.HostView() : _views[client];

    private GameRequest Request(string client, string action) => View(client).Request(action);

    private GameRequest Pick(string client, string prefix) =>
        Request(client, Assert.Single(View(client).Choices, c => c.Id.StartsWith(prefix, StringComparison.Ordinal)).Id);

    private GameRequest Take(string client, string prefix)
    {
        var request = Pick(client, prefix);
        var reply = _room.Send(client, request);
        Assert.True(reply.Accepted, reply.Message);
        return request;
    }

    private TransferStamp Offer()
    {
        Take(Owner, "handoff:1");
        return Assert.IsType<TransferStamp>(View(Guest).Offer);
    }

    private NetworkJournal Download(TransferStamp stamp)
    {
        using var buffer = new MemoryStream();
        JournalBlock block;
        do
        {
            block = Assert.IsType<JournalBlock>(_room.Download(Guest, stamp, (int)buffer.Length));
            Assert.InRange(block.Bytes.Length, 1, JournalBlock.Size);
            buffer.Write(block.Bytes);
        }
        while (buffer.Length < block.Length);
        Assert.Equal(block.Length, buffer.Length);
        Assert.Null(_room.Download(Guest, stamp, block.Length));
        Assert.DoesNotContain(View(Guest).Ticket!, Encoding.UTF8.GetString(buffer.ToArray()));
        var waiting = NetworkJournalJson.Instance.Decode(buffer.ToArray());
        Assert.Equal(HostStatus.Waiting, waiting.Status);
        Assert.Equal(stamp, waiting.Transfer);
        Assert.Throws<InvalidDataException>(() => new PartyRoom(null, null, null,
            new InMemoryJournalStore(() => waiting, _ => { }), NetworkJournalJson.Instance, new PartyBoard()));
        return waiting;
    }

    [Theory]
    [InlineData(Owner)]
    [InlineData(Guest)]
    public void PauseDiscardsVotesAndOnlyParticipantsMayCancel(string canceller)
    {
        Open(3);
        Assert.False(_room.Send(Guest, Request(Guest, "handoff:2")).Accepted);
        Assert.False(_room.Send(Owner, Request(Owner, "handoff:0")).Accepted);
        Assert.False(_room.Send(Owner, Request(Owner, "handoff:3")).Accepted);
        Take(Owner, "enter:shelter");
        var vote = Pick(Guest, "yes-");
        var stamp = Offer();
        Assert.Null(View(Owner).Offer);
        Assert.Null(View(Third).Offer);
        Assert.Empty(View(Third).Choices);
        Assert.Null(_room.Download(Owner, stamp, 0));
        Assert.Null(_room.Download(Third, stamp, 0));
        Assert.Null(_room.Download(Guest, stamp, -1));
        Assert.Null(_room.Download(Guest, stamp with { Id = Guid.NewGuid() }, 0));
        Assert.Null(_room.Ready(Third, stamp));
        Assert.Null(_room.Ready(Guest, stamp with { Generation = 3 }));
        Assert.False(_room.Acknowledge(Guest, stamp));
        Assert.False(_room.Send(Third, Request(Third, $"cancel-{stamp.Id:N}")).Accepted);
        Assert.False(_room.Send(Owner, Request(Owner, "handoff:2")).Accepted);
        Assert.False(_room.Send(Guest, vote).Accepted);
        var purchase = Request(Guest, "skill:Cover");
        Assert.False(_room.Send(Guest, purchase).Accepted);
        Assert.False(_room.Send(Guest, purchase with { Preview = true }).Accepted);
        var waiting = Download(stamp);
        Take(canceller, "cancel-");
        Assert.Null(_room.Download(Guest, stamp, 0));
        Assert.Null(_room.Ready(Guest, stamp));
        Assert.False(_room.Send(Guest, vote).Accepted);
        Assert.Equal(0, Disk.Revision);
        var other = Offer();
        Assert.NotEqual(stamp.Id, other.Id);
        Assert.Null(_room.Ready(Guest, stamp));
        Assert.Throws<InvalidDataException>(() => waiting.Activate(other));
        Take(Owner, "cancel-");
        Assert.False(_room.Send(Guest, purchase).Accepted);
        Assert.Empty(Disk.Commits);
        Take(Guest, "skill:Cover");
        Assert.Equal(1, Disk.Revision);
    }

    [Fact]
    public async Task ConcurrentCancellationAndReleaseChooseOneOwner()
    {
        Open();
        var stamp = Offer();
        var cancel = Pick(Owner, "cancel-");
        var release = Task.Run(() => _room.Ready(Guest, stamp), TestContext.Current.CancellationToken);
        var cancellation = Task.Run(() => _room.Send(Owner, cancel), TestContext.Current.CancellationToken);
        var granted = await release;
        var cancelled = await cancellation;
        Assert.Equal(granted == null, cancelled.Accepted);
        Assert.Equal(granted == null ? HostStatus.Active : HostStatus.Transferred, Disk.Status);
        Assert.Equal(granted, _room.Ready(Guest, stamp));
        Assert.Equal(granted != null, _room.Acknowledge(Guest, stamp));
        Assert.Equal(0, Disk.Revision);
    }

    [Fact]
    public void LeavingBeforeReleaseCancelsTheOfferEvenForAValidTicket()
    {
        Open();
        var ticket = View(Guest).Ticket;
        var stamp = Offer();
        _room.Leave(Guest);
        Assert.Equal(HostStatus.Active, Disk.Status);
        Assert.False(_room.Send(Owner, Request(Owner, "handoff:1")).Accepted);
        Assert.True(_room.Join("back", Mage with { Ticket = ticket }).Accepted);
        Assert.Null(_room.Ready(Guest, stamp));
        Assert.Null(_room.Ready("back", stamp));
        Assert.Null(View("back").Offer);
        Take("back", "resume-");
        Take(Owner, "resume-");
        Take("back", "skill:Cover");
        Assert.Equal(1, Disk.Revision);
    }

    [Fact]
    public void FailedReleaseNeverGrantsPermissionAndThePartyMustResumeTogether()
    {
        Open();
        var stamp = Offer();
        _write = _ => throw new IOException();
        Assert.Null(_room.Ready(Guest, stamp));
        Assert.Equal(HostStatus.Active, Disk.Status);
        Assert.Null(View(Guest).Offer);
        Assert.Null(_room.Ready(Guest, stamp));
        Assert.False(_room.Acknowledge(Guest, stamp));
        _write = null;
        Take(Guest, "resume-");
        Assert.False(_room.Send(Guest, Request(Guest, "skill:Cover")).Accepted);
        Take(Owner, "resume-");
        Take(Guest, "skill:Cover");
        Assert.Equal(1, Disk.Revision);
    }

    [Fact]
    public void AmbiguousReleaseWithUnreadableDiskStopsTheRoom()
    {
        Open();
        var stamp = Offer();
        _write = next =>
        {
            _disk = next;
            _cannotRead = true;
            throw new IOException();
        };
        Assert.Null(_room.Ready(Guest, stamp));
        _cannotRead = false;
        Assert.Empty(View(Owner).Choices);
        Assert.Empty(View(Guest).Choices);
        Assert.Null(_room.Ready(Guest, stamp));
        Assert.False(_room.Send(Guest, Request(Guest, "skill:Cover")).Accepted);
        Assert.Equal(HostStatus.Transferred, Disk.Status);
    }

    [Fact]
    public void ReleaseVerifiedOnDiskCanBeRedeliveredOnlyToTheSameApprovedRecipient()
    {
        Open();
        var stamp = Offer();
        var oldTicket = View(Guest).Ticket;
        int writes = 0;
        _write = next =>
        {
            writes++;
            _disk = next;
            throw new IOException();
        };
        Assert.Equal(stamp, _room.Ready(Guest, stamp));
        Assert.Equal(HostStatus.Transferred, Disk.Status);
        Assert.True(View(Owner).Transferred);
        Assert.True(View(Guest).Transferred);
        Assert.Null(View(Guest).Ticket);
        Assert.Null(_room.Download(Guest, stamp, 0));
        Assert.Equal(stamp, _room.Ready(Guest, stamp));
        Assert.False(_room.Send(Owner, Request(Owner, "handoff:1")).Accepted);
        Assert.False(_room.Send(Guest, Request(Guest, "skill:Cover")).Accepted);
        Assert.Equal(1, writes);

        Open();
        var recovery = Mage with { Recovery = stamp };
        Assert.False(_room.Join(Guest, Mage).Accepted);
        Assert.False(_room.Join(Guest, recovery with { Ticket = oldTicket }).Accepted);
        Assert.False(_room.Join(Guest, Warrior with { Recovery = stamp }).Accepted);
        Assert.False(_room.Join(Guest, recovery with { Recovery = stamp with { Revision = 2 } }).Accepted);
        Assert.True(_room.Join(Guest, recovery).Accepted);
        Assert.Null(_room.Ready(Guest, stamp));
        Assert.False(_room.Acknowledge(Guest, stamp));
        Take(Owner, "allow-");
        Assert.Null(_room.Ready(Owner, stamp));
        Assert.Equal(stamp, _room.Ready(Guest, stamp));
        Assert.False(_room.Acknowledge(Owner, stamp));
        Assert.False(_room.Acknowledge(Guest, stamp with { To = 0 }));
        Assert.True(_room.Acknowledge(Guest, stamp));
        var closed = _views[Owner];
        Assert.Equal(-1, closed.Seat);
        Assert.True(_room.Acknowledge(Guest, stamp));
        Assert.Same(closed, _views[Owner]);
        Assert.Equal(1, writes);
    }

    [Fact]
    public void AWarriorCanReadAnnasWordsWhileDeadAndInheritTheChronicleAfterRevival()
    {
        var run = PartyCampaignTests.LostWarriorInTheEcho(StoryChoice.Keep);
        var endings = run.Story;
        Assert.Equal(StoryChoice.Keep, endings[0].Choice);
        _disk = PartyHistory.Journal(run);
        Open();
        Admit(Guest, new(run.Roster[1].Name, run.Roster[1].Class));
        var bookPage = _room.Send(Guest, Pick(Guest, "section-names"));
        Assert.True(bookPage.Accepted);
        Assert.Equal(endings[^1].Ending, bookPage.State!.Story!.Ending);
        var anna = _room.Send(Guest, bookPage.State.Request("section-story.Gates.Ending"));
        Assert.True(anna.Accepted);
        Assert.Equal(endings[0].Dialogue, anna.State!.Story!.Dialogue);
        Take(Owner, "revive:1");
        Take(Owner, "yes-");
        Take(Guest, "yes-");
        Assert.True(Disk.Restore().Alive(1));
        var stamp = Offer();
        var waiting = Download(stamp);
        var grant = Assert.IsType<TransferStamp>(_room.Ready(Guest, stamp));
        _disk = waiting.Activate(grant);
        Assert.True(_room.Acknowledge(Guest, stamp));
        Assert.Equal(1, Disk.HostSeat);
        var restored = Disk.Restore();
        Assert.Equal(endings, restored.Story);
        var book = SaveFile.Reload(RunBook.Empty.Record(restored, Disk));
        var attempt = Assert.Single(book.Attempts);
        Assert.Equal(run.Names, attempt.Names);
        Assert.Equal(endings, attempt.Story);
        Assert.All(attempt.Story.SelectMany(p => p.Conversation()), p => Assert.Empty(p.Options));
    }

    [Fact]
    public void TheNewHostInheritsTheSharedAnswerAndCannotReopenIt()
    {
        Open();
        Take(Owner, "section-names");
        Take(Owner, "name:Gates:Keep");
        Take(Guest, "yes-");
        Take(Owner, "yes-");
        var page = Assert.Single(Disk.Restore().Story);
        Assert.Equal(StoryChoice.Keep, page.Choice);
        Take(Owner, "lead:1");
        Take(Guest, "yes-");
        var stamp = Offer();
        var waiting = Download(stamp);
        var grant = Assert.IsType<TransferStamp>(_room.Ready(Guest, stamp));
        _disk = waiting.Activate(grant);
        Assert.True(_room.Acknowledge(Guest, stamp));
        Open();
        Admit(Guest, Warrior);
        Take(Owner, "resume-");
        Take(Guest, "resume-");
        Assert.Equal(1, Disk.Restore().Leader);
        Assert.Equal(1, Disk.HostSeat);
        Take(Owner, "section-names");
        Assert.Equal(page.Summary, View(Owner).Story!.Summary);
        Assert.False(_room.Send(Owner, Request(Owner, "name:Gates:Give")).Accepted);
        Take(Owner, "section-back");
        Take(Owner, "enter:shelter");
        Take(Owner, "yes-");
        Take(Guest, "yes-");
        Assert.NotNull(View(Owner).Battle);
        Assert.Null(View(Owner).Story);
        Assert.Equal(StoryChoice.Keep, Disk.Restore().Names.Gates);
    }

    [Fact]
    public void FormerHostReturnsAsOrdinaryGuestAndPriorRequestsCannotRunTwice()
    {
        Open();
        var purchase = Take(Guest, "skill:Cover");
        var stamp = Offer();
        var waiting = Download(stamp);
        var granted = Assert.IsType<TransferStamp>(_room.Ready(Guest, stamp));
        _disk = waiting.Activate(granted);
        Assert.True(_room.Acknowledge(Guest, stamp));
        Open();
        Assert.Equal(1, View(Owner).Seat);
        Assert.Equal(2, View(Owner).Generation);
        Assert.Equal(1, View(Owner).Revision);
        Assert.False(_room.Send(Owner, Request(Owner, "skill:Bandage")).Accepted);
        Assert.False(_room.Join(Guest, Mage with { Recovery = stamp }).Accepted);
        Admit(Guest, Warrior);
        Assert.Equal(0, View(Guest).Seat);
        Take(Owner, "resume-");
        Take(Guest, "resume-");
        Assert.False(_room.Send(Guest, Request(Guest, "handoff:1")).Accepted);
        Assert.False(_room.Send(Owner, purchase).Accepted);
        var retry = _room.Send(Owner, purchase with { Generation = 2 });
        Assert.True(retry.Accepted);
        Assert.Equal(1, retry.AppliedAt);
        Assert.Single(Disk.Commits);
        Assert.Equal(0, Disk.Restore().Leader);
        Take(Guest, "skill:Bandage");
        Assert.Equal(2, Disk.Revision);
        Take(Owner, "handoff:0");
        var next = Assert.IsType<TransferStamp>(View(Guest).Offer);
        Assert.Equal(3, next.Generation);
        Assert.Equal(2, next.Revision);
        Assert.Null(_room.Ready(Guest, stamp));
    }
}
