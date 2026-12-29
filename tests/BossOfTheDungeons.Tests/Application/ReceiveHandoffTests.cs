namespace BossOfTheDungeons.Tests.Application;

public sealed class ReceiveHandoffTests
{
    private sealed class Source(NetworkJournal offered) : IHandoffSource
    {
        public int Downloads { get; private set; }
        public int Requests { get; private set; }
        public Func<TransferStamp, TransferStamp?> Grant { get; set; } = stamp => stamp;
        public List<TransferStamp> Receipts { get; } = [];
        public bool AcceptReceipt { get; set; } = true;

        public Task<byte[]> DownloadAsync(TransferStamp stamp, CancellationToken token)
        {
            Downloads++;
            return Task.FromResult(NetworkJournalJson.Instance.Encode(offered));
        }

        public Task<TransferStamp?> ReadyAsync(TransferStamp stamp)
        {
            Requests++;
            return Task.FromResult(Grant(stamp));
        }

        public Task<bool> AcknowledgeAsync(TransferStamp stamp)
        {
            Receipts.Add(stamp);
            return Task.FromResult(AcceptReceipt);
        }
    }

    private sealed class Store : IHandoffStore
    {
        public NetworkJournal? Disk { get; set; }
        public Action<NetworkJournal>? Replace { get; set; }
        public bool FailReview { get; set; }
        public bool FailChronicle { get; set; }
        public string Location => "chronicle";
        public RunBook Book { get; private set; } = RunBook.Empty;
        public void PrepareNetwork() { }
        public NetworkJournal? ReadNetwork() => Disk;
        public void CreateNetwork(NetworkJournal journal) => Disk = Disk == null ? journal : throw new IOException();
        public void WriteNetwork(NetworkJournal journal)
        {
            if (Replace != null) Replace(journal);
            else Disk = journal;
        }

        public SavedRun? ReadForReview() => FailReview || Disk == null ? null : new(Party: Disk.Restore(), Network: Disk);
        public RunBook ReadChronicle() => Book;
        public void WriteChronicle(RunBook book) => Book = FailChronicle ? throw new UnauthorizedAccessException() : book;
    }

    private readonly NetworkJournal _original = NetworkJournal.Start(NetworkJournalJson.Instance,
        PartyCampaign.Start([new("Лис", CharacterClassEnum.Warrior), new("Ива", CharacterClassEnum.Mage)], 37));
    private readonly Store _store = new();
    private readonly NetworkJournal _waiting;
    private readonly Source _source;
    private readonly ReceiveHandoff _handoff;
    private TransferStamp Stamp => _waiting.Transfer!;
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public ReceiveHandoffTests()
    {
        _waiting = _original.PrepareTransfer(1, Guid.NewGuid());
        _source = new Source(_waiting);
        _handoff = new ReceiveHandoff(_store, NetworkJournalJson.Instance, _source);
    }

    [Fact]
    public void RecoveryRequiresTheRecipientsCopyAndTheSameRoomBoundary()
    {
        var offer = new RoomView(Stamp.AttemptId, _original.Generation, Stamp.Revision, 0, Stamp.To, [], [], Offer: Stamp);
        Assert.Equal(Stamp, ReceiveHandoff.Match(offer, null));
        Assert.Null(ReceiveHandoff.Match(offer, _waiting));
        var recovery = offer with { Transferred = true, Offer = null };
        Assert.Equal(Stamp, ReceiveHandoff.Match(recovery, _waiting));
        Assert.Equal(Stamp, ReceiveHandoff.Match(recovery, _waiting.Activate(Stamp)));
        Assert.Null(ReceiveHandoff.Match(recovery, _original.Relinquish(Stamp)));
        Assert.Null(ReceiveHandoff.Match(recovery with { Attempt = Guid.NewGuid() }, _waiting));
        Assert.Null(ReceiveHandoff.Match(recovery with { Revision = 1 }, _waiting));
        Assert.Null(ReceiveHandoff.Match(recovery with { Generation = 2 }, _waiting));
        Assert.Null(ReceiveHandoff.Match(recovery with { Seat = Stamp.From }, _waiting));
    }

    [Fact]
    public async Task CancelledRecoveryDoesNotPrepareARequest()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(Token);
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            _handoff.PrepareAsync(Stamp, _waiting, cancellation.Token));
        Assert.Equal(0, _source.Requests);
    }

    [Fact]
    public async Task DifferentOfferIsRejectedBeforeCreatingAFile()
    {
        await Assert.ThrowsAsync<InvalidDataException>(() =>
            _handoff.PrepareAsync(Stamp with { Id = Guid.NewGuid() }, null, Token));
        Assert.Null(_store.Disk);
        Assert.False(_handoff.PermissionRequested);
    }

    [Fact]
    public async Task OccupiedPathCannotBeOverwritten()
    {
        _store.Disk = _original;
        await Assert.ThrowsAsync<IOException>(() => _handoff.PrepareAsync(Stamp, null, Token));
        Assert.Same(_original, _store.Disk);
        Assert.Equal(0, _source.Requests);
    }

    [Fact]
    public async Task CancellationAfterDownloadStillLeavesTheOriginalHostInCharge()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(Token);
        var copy = await _handoff.PrepareAsync(Stamp, null, cancellation.Token);
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _handoff.ActivateAsync(copy, cancellation.Token));
        Assert.False(_handoff.PermissionRequested);
        Assert.Equal(0, _source.Requests);
        Assert.Equal(HostStatus.Waiting, _store.Disk?.Status);
    }

    [Fact]
    public async Task ChangedCopyStopsBeforeRequestingPermission()
    {
        var copy = await _handoff.PrepareAsync(Stamp, null, Token);
        _store.Disk = _original.PrepareTransfer(1, Guid.NewGuid());
        await Assert.ThrowsAsync<InvalidDataException>(() => _handoff.ActivateAsync(copy, Token));
        Assert.False(_handoff.PermissionRequested);
        Assert.Equal(0, _source.Requests);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RefusalOrWrongPermissionCannotActivateTheCopy(bool refused)
    {
        var copy = await _handoff.PrepareAsync(Stamp, null, Token);
        _source.Grant = stamp => refused ? null : stamp with { Id = Guid.NewGuid() };
        Assert.False(await _handoff.ActivateAsync(copy, Token));
        Assert.True(_handoff.PermissionRequested);
        Assert.False(_handoff.Activated);
        Assert.Same(copy, _store.Disk);
        Assert.Empty(_store.Book.Attempts);
    }

    [Fact]
    public async Task LostPermissionReplyKeepsTheWaitingCopyForRedelivery()
    {
        var copy = await _handoff.PrepareAsync(Stamp, null, Token);
        _source.Grant = _ => throw new IOException();
        await Assert.ThrowsAsync<IOException>(() => _handoff.ActivateAsync(copy, Token));
        Assert.True(_handoff.PermissionRequested);
        Assert.False(_handoff.Activated);
        Assert.Same(copy, _store.Disk);
        _source.Grant = stamp => stamp;
        var retry = new ReceiveHandoff(_store, NetworkJournalJson.Instance, _source);
        var recovered = await retry.PrepareAsync(Stamp, _store.Disk, Token);
        Assert.True(await retry.ActivateAsync(recovered, Token));
        Assert.Equal(1, _source.Downloads);
        Assert.Equal(Stamp.Generation, _store.Disk?.Generation);
    }

    [Fact]
    public async Task FailedReplacementCannotBeAcknowledged()
    {
        var copy = await _handoff.PrepareAsync(Stamp, null, Token);
        _store.Replace = _ => throw new IOException();
        await Assert.ThrowsAsync<IOException>(() => _handoff.ActivateAsync(copy, Token));
        Assert.Same(copy, _store.Disk);
        Assert.False(_handoff.Activated);
        await Assert.ThrowsAsync<InvalidOperationException>(() => _handoff.AcknowledgeAsync());
        Assert.Empty(_source.Receipts);
        Assert.Empty(_store.Book.Attempts);
    }

    [Fact]
    public async Task CancellationDuringPermissionAndErrorAfterReplacementStillVerifyTheNewOwner()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(Token);
        var copy = await _handoff.PrepareAsync(Stamp, null, cancellation.Token);
        _source.Grant = stamp =>
        {
            cancellation.Cancel();
            return stamp;
        };
        _store.Replace = journal =>
        {
            _store.Disk = journal;
            throw new IOException();
        };
        Assert.True(await _handoff.ActivateAsync(copy, cancellation.Token));
        Assert.Equal(HostStatus.Active, _store.Disk?.Status);
        Assert.Equal(Stamp.Generation, Assert.Single(_store.Book.Attempts).HostGeneration);
        Assert.True(await _handoff.AcknowledgeAsync());
        Assert.Equal(Stamp, Assert.Single(_source.Receipts));
    }

    [Fact]
    public async Task FailedReadbackRequiresVerificationBeforeAcknowledgementAndNeverRewritesAnActiveCopy()
    {
        var copy = await _handoff.PrepareAsync(Stamp, null, Token);
        _store.FailReview = true;
        await Assert.ThrowsAsync<InvalidDataException>(() => _handoff.ActivateAsync(copy, Token));
        Assert.False(_handoff.Activated);
        Assert.Empty(_store.Book.Attempts);
        await Assert.ThrowsAsync<InvalidOperationException>(() => _handoff.AcknowledgeAsync());
        Assert.Empty(_source.Receipts);

        _store.FailReview = false;
        _store.Replace = _ => throw new InvalidOperationException();
        var retry = new ReceiveHandoff(_store, NetworkJournalJson.Instance, _source);
        var recovered = await retry.PrepareAsync(Stamp, _store.Disk, Token);
        Assert.Equal(HostStatus.Active, recovered.Status);
        Assert.True(await retry.ActivateAsync(recovered, Token));
        Assert.True(await retry.AcknowledgeAsync());
        Assert.Equal(Stamp, Assert.Single(_source.Receipts));
        Assert.Equal(1, _source.Downloads);
        Assert.Equal(Stamp.Generation, Assert.Single(_store.Book.Attempts).HostGeneration);
    }

    [Fact]
    public async Task ChronicleFailureAndRejectedReceiptCannotRevokeActivation()
    {
        var copy = await _handoff.PrepareAsync(Stamp, null, Token);
        _store.FailChronicle = true;
        _source.AcceptReceipt = false;
        Assert.True(await _handoff.ActivateAsync(copy, Token));
        Assert.True(_handoff.ArchiveFailed);
        Assert.False(await _handoff.AcknowledgeAsync());
        Assert.True(_handoff.Activated);
        Assert.Equal(HostStatus.Active, _store.Disk?.Status);
        Assert.Equal(Stamp.To, _store.Disk?.HostSeat);
    }
}
