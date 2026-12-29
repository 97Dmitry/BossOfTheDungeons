namespace BossOfTheDungeons.Tests.Application;

public sealed class CampaignSessionTests
{
    private sealed class Store(Campaign? existing = null) : ICampaignStore, IDisposable
    {
        public string FilePath => "campaign";
        public string ChroniclePath => "chronicle";
        public bool Locked { get; private set; }
        public bool Unreadable { get; init; }
        public bool FailCheckpoint { get; set; }
        public bool FailChronicle { get; init; }
        public List<int> Writes { get; } = [];
        public RunBook Book { get; private set; } = RunBook.Empty;

        public IDisposable OpenSession()
        {
            Assert.False(Locked);
            Locked = true;
            return this;
        }

        public void Dispose() => Locked = false;

        public Campaign? Read()
        {
            Assert.True(Locked);
            return Unreadable ? throw new InvalidDataException("unreadable") : existing;
        }

        public void Write(Campaign run)
        {
            Assert.True(Locked);
            Writes.Add(run.History.Count);
            if (FailCheckpoint) throw new IOException("checkpoint");
        }

        public RunBook ReadChronicle()
        {
            Assert.True(Locked);
            return Book;
        }

        public void WriteChronicle(RunBook book)
        {
            Assert.True(Locked);
            if (FailChronicle) throw new IOException("chronicle");
            Book = book;
        }

        public SavedRun? ReadForReview() => throw new NotSupportedException();
    }

    [Fact]
    public void AnUnreadableJournalStillRequiresExplicitReplacementUnderTheSameLease()
    {
        var store = new Store { Unreadable = true };
        using (var session = CampaignSession.Open(store))
        {
            Assert.Equal("unreadable", session.LoadError);
            Assert.False(session.Start("Ива", CharacterClassEnum.Mage, 37));
            Assert.Empty(store.Writes);
            Assert.True(session.Start("Ива", CharacterClassEnum.Mage, 37, replace: true));
            Assert.Null(session.LoadError);
            Assert.False(session.Start("Лис", CharacterClassEnum.Warrior, 5));
            Assert.Equal(0, Assert.Single(store.Writes));
            Assert.Equal("Ива", Assert.Single(store.Book.Attempts).Name);
        }
        Assert.False(store.Locked);
    }

    [Fact]
    public void RetryingACheckpointNeverRepeatsTheDecisionOrArchivesAFailedWrite()
    {
        var run = Campaign.Start("Лис", CharacterClassEnum.Warrior, 37);
        var store = new Store(run) { FailCheckpoint = true };
        using var session = CampaignSession.Open(store);
        Assert.Same(run, session.Current);
        Assert.Equal(DecisionStatus.Unavailable, session.Play(new Decision.Extract()).Status);
        Assert.Empty(store.Writes);
        Assert.Equal(DecisionStatus.Accepted, session.Play(new Decision.Enter(Route.Shelter)).Status);
        Assert.Equal("checkpoint", session.SaveError);
        Assert.Empty(store.Book.Attempts);
        store.FailCheckpoint = false;
        Assert.True(session.Flush());
        Assert.Null(session.SaveError);
        Assert.True(session.Flush());
        Assert.Equal([1, 1], store.Writes);
        Assert.Single(run.History);
        Assert.Equal(1, Assert.Single(store.Book.Attempts).Decisions);
    }

    [Fact]
    public void AChronicleFailureDoesNotRetryThePrimaryCheckpoint()
    {
        var store = new Store { FailChronicle = true };
        using var session = CampaignSession.Open(store);
        Assert.True(session.Start("Лис", CharacterClassEnum.Warrior, 37));
        Assert.Equal("chronicle", session.Archive!.Error);
        Assert.True(session.Flush());
        Assert.Single(store.Writes);
    }
}
