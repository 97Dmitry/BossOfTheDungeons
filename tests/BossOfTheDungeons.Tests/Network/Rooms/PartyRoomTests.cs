namespace BossOfTheDungeons.Tests.Network;

public sealed class PartyRoomTests
{
    private const string Owner = PartyRoom.Local;
    private const string Guest = "guest";
    private static readonly JoinRequest Mage = new("Ива", CharacterClassEnum.Mage);
    private NetworkJournal? _disk;
    private PartyRoom _room;
    private RoomView _guest = null!;
    private bool _cannotRead;
    private Action<NetworkJournal>? _write;

    public PartyRoomTests()
    {
        _room = Create();
        Admit();
        Take(Owner, "ready-");
        Take(Guest, "ready-");
        Assert.NotNull(_disk);
        Assert.Equal(0, _disk.Revision);
    }

    private PartyRoom Create(bool resume = false)
    {
        var room = new PartyRoom(resume ? null : new PartyMember("Лис", CharacterClassEnum.Warrior),
            resume ? null : 2, resume ? null : 37,
            new InMemoryJournalStore(() => _cannotRead ? throw new IOException() : _disk,
            next => { if (_write == null) _disk = next; else _write(next); }),
            NetworkJournalJson.Instance, new PartyBoard());
        room.Updated += (client, view) => { if (client == Guest) _guest = view; };
        return room;
    }

    private void Admit()
    {
        Assert.True(_room.Join(Guest, Mage).Accepted);
        Take(Owner, "allow-");
    }

    private GameRequest Request(string who, string action, bool preview = false)
    {
        var view = who == Owner ? _room.HostView() : _guest;
        return new(view.Attempt, view.Generation, view.Revision, Guid.NewGuid(), action, preview);
    }

    private GameRequest Pick(string who, string prefix)
    {
        var view = who == Owner ? _room.HostView() : _guest;
        return Request(who, Assert.Single(view.Choices, c => c.Id.StartsWith(prefix, StringComparison.Ordinal)).Id);
    }

    private GameRequest Take(string who, string prefix)
    {
        var request = Pick(who, prefix);
        var reply = _room.Send(who, request);
        Assert.True(reply.Accepted, reply.Message);
        return request;
    }

    [Fact]
    public void ARequestReceiptBelongsToOneSeatAndDoesNotRepeatThePurchase()
    {
        var bought = Take(Guest, "skill:Cover");
        var query = Assert.IsType<GameRequest>(PartyTerminal.Parse(_guest, $"!{bought.Id:N}"));
        Assert.Equal(1, _room.Send(Guest, query).AppliedAt);
        Assert.False(_room.Send(Owner, query).Accepted);
        Assert.Single(_disk!.Commits);
    }

    [Fact]
    public void NoPublicFieldOrRecipientSecretsBeforeFreshApproval()
    {
        _room.Leave(Guest);
        var unknown = _room.Send("nobody", Request(Owner, "buy:0"));
        Assert.Null(unknown.State);
        Assert.False(unknown.Accepted);
        Assert.False(_room.Join("nobody", Mage with { Name = "Ива\x1b[2J" }).Accepted);
        Assert.False(_room.Join("nobody", Mage with { Edition = 99 }).Accepted);
        var reply = _room.Join("nobody", Mage);
        Assert.True(reply.Accepted);
        Assert.Null(reply.State);
        Assert.DoesNotContain(_guest.Ticket!, reply.Message);
        var allow = Pick(Owner, "allow-");
        Take(Owner, "deny-");
        Assert.False(_room.Send(Owner, allow).Accepted);
        Assert.False(_room.Send("nobody", Request(Guest, "skill:Cover")).Accepted);
    }

    [Fact]
    public async Task OnlyOneConcurrentPurchaseAtTheSameRevisionCanSucceed()
    {
        var command = Request(Guest, "skill:Cover");
        var other = Request(Owner, "skill:Cover");
        var replies = await Task.WhenAll(Task.Run(() => _room.Send(Guest, command)),
            Task.Run(() => _room.Send(Owner, other)));
        var success = Assert.Single(replies, reply => reply.Accepted);
        Assert.Equal(1, success.AppliedAt);
        var run = _disk!.Restore();
        Assert.Equal(34, run.Heroes.Sum(h => h.Gold));
        Assert.Single(run.History);
        Assert.Single(_disk.Commits);
        Assert.Equal(1, _guest.Revision);
    }

    [Fact]
    public void DuplicateAfterLaterActionsAndRestartKeepsItsOwnAppliedRevision()
    {
        var purchase = Take(Guest, "skill:Cover");
        Take(Owner, "skill:Bandage");
        _room = Create(resume: true);
        Admit();
        var copy = _room.Send(Guest, purchase);
        Assert.True(copy.Accepted);
        Assert.Equal(1, copy.AppliedAt);
        Assert.Equal(2, copy.State!.Revision);
        Assert.Equal(purchase.Id, copy.State.LastRequest);
        Assert.False(_room.Send(Guest, purchase with { Action = "skill:Bandage" }).Accepted);
        Assert.False(_room.Send(Guest, purchase with { Generation = 2 }).Accepted);
        Assert.False(_room.Send(Guest, purchase with { Attempt = Guid.NewGuid() }).Accepted);
        Assert.False(_room.Send(Guest, purchase with { Id = Guid.NewGuid() }).Accepted);
        Assert.Equal(2, _disk!.Restore().Heroes[1].Gold);
        Assert.Equal(2, _disk.Revision);
    }

    [Fact]
    public void WithdrawnVotesAndSupersededConnectionsCannotAuthorizeAnotherEntrance()
    {
        Take(Owner, "enter:shelter");
        var old = Pick(Guest, "yes-");
        Take(Owner, "no-");
        Take(Owner, "enter:treasury");
        Assert.False(_room.Send(Guest, old).Accepted);
        Take(Owner, "yes-");
        string ticket = _guest.Ticket!;
        var last = Pick(Guest, "yes-");
        var replacement = _room.Join("new", Mage with { Ticket = ticket });
        Assert.True(replacement.Accepted);
        Assert.NotEqual(ticket, replacement.State!.Ticket);
        Assert.False(_room.Send(Guest, last).Accepted);
        Assert.False(_room.Send("new", last).Accepted);
        Assert.False(_room.Join("stale", Mage with { Ticket = ticket }).Accepted);
        Assert.Empty(_disk!.Commits);
        Assert.Contains(replacement.State.Lines, s => s.Contains("Пауза"));
        _room.Leave(Guest);
        Take(Owner, "resume-");
        var resume = Assert.Single(replacement.State.Choices);
        Assert.True(_room.Send("new", Request(Owner, resume.Id)).Accepted);
        Assert.Contains(_room.HostView().Choices, c => c.Id == "enter:treasury");
    }

    [Fact]
    public async Task LastConfirmationAndCancellationHaveOnlyOneWinner()
    {
        Take(Owner, "enter:shelter");
        Take(Owner, "yes-");
        Assert.Empty(_disk!.Commits);
        var yes = Pick(Guest, "yes-");
        var no = Pick(Owner, "no-");
        var answers = await Task.WhenAll(Task.Run(() => _room.Send(Guest, yes)),
            Task.Run(() => _room.Send(Owner, no)));
        Assert.Single(answers, reply => reply.Accepted);
        Assert.Equal(answers[0].Accepted ? 1 : 0, _disk.Revision);
        if (answers[0].Accepted)
        {
            Assert.True(_room.Send(Guest, yes).Accepted);
            Assert.Equal(3, Assert.Single(_disk.Commits).Decisions.Length);
        }
        Assert.Null(_disk.Restore().Pending);
    }

    [Fact]
    public void FailedWriteLeavesTheLastPublishedStateAndRequiresAGroupResume()
    {
        _write = _ => throw new IOException();
        var command = Request(Guest, "skill:Cover");
        Assert.False(_room.Send(Guest, command).Accepted);
        Assert.Contains("Золото 32", string.Join(' ', _guest.Lines));
        Assert.Empty(_disk!.Commits);
        Assert.False(_room.Send(Guest, command).Accepted);
        _write = null;
        Take(Owner, "resume-");
        Assert.False(_room.Send(Guest, command).Accepted);
        Take(Guest, "resume-");
        Assert.True(_room.Send(Guest, command).Accepted);
        Assert.Equal(2, _disk.Restore().Heroes[1].Gold);
    }

    [Fact]
    public void AmbiguousRenameIsConfirmedOnDiskBeforePublication()
    {
        _write = next =>
        {
            Assert.Equal(0, _room.HostView().Revision);
            _disk = next;
            throw new IOException();
        };
        var command = Take(Guest, "skill:Cover");
        Assert.Equal(1, _room.HostView().Revision);
        Assert.Equal(1, _room.Send(Guest, command).AppliedAt);
        Assert.Single(_disk!.Commits);
    }

    [Fact]
    public void UnreadableStateAfterWriteStopsAdmissionAndFurtherCommands()
    {
        _write = _ => throw new IOException();
        _cannotRead = true;
        Assert.False(_room.Send(Guest, Request(Guest, "skill:Cover")).Accepted);
        _cannotRead = false;
        _write = null;
        Assert.Empty(_room.HostView().Choices);
        Assert.False(_room.Send(Owner, Request(Owner, "enter:shelter")).Accepted);
        Assert.False(_room.Join("new", Mage with { Ticket = _guest.Ticket }).Accepted);
    }

    [Fact]
    public void PrivatePreviewIsNotAnActionAndDoesNotAdvanceTheBattle()
    {
        Take(Owner, "enter:shelter");
        Take(Owner, "yes-");
        var enter = Take(Guest, "yes-");
        Assert.Equal(1, _room.Send(Guest, enter).AppliedAt);
        var battle = _disk!.Restore().Battle!;
        string actor = battle.ActiveSeat == 0 ? Owner : Guest;
        var request = Request(actor, "hit:basic:0", true);
        long seq = _guest.Sequence;
        Assert.False(_room.Send(actor == Owner ? Guest : Owner, request).Accepted);
        var preview = _room.Send(actor, request);
        Assert.True(preview.Accepted);
        Assert.NotEmpty(preview.Preview!);
        Assert.Equal(seq, _guest.Sequence);
        Assert.Equal(battle.Time, _disk.Restore().Battle!.Time);
        Assert.Single(_disk.Commits);
        var hit = request with { Id = Guid.NewGuid(), Preview = false };
        Assert.True(_room.Send(actor, hit).Accepted);
        Assert.True(_room.Send(actor, hit).Accepted);
        Assert.Equal(2, _disk.Revision);
    }
}
