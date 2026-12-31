namespace BossOfTheDungeons.Tests.Progression;

public sealed class PartyLobbyTests
{
    private static readonly PartyMember Twin = new("Лис", CharacterClassEnum.Shadow);

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void FinalVoteLocksTheRosterAndStartsOneAttempt(int size)
    {
        var lobby = new PartyLobby(size, 37);
        for (int i = 0; i < size; i++)
        {
            Assert.False(lobby.Confirm(0, lobby.Revision));
            Assert.True(lobby.Choose(i, Twin));
        }
        int version = lobby.Revision;
        for (int i = size - 1; i >= 0; i--)
        {
            Assert.Null(lobby.Campaign);
            Assert.True(lobby.Confirm(i, version));
            Assert.False(lobby.Confirm(i, version));
        }
        var run = Assert.IsType<PartyCampaign>(lobby.Campaign);
        Assert.Equal(37, run.Seed);
        Assert.Equal(0, run.Leader);
        Assert.Equal(size, run.Heroes.Distinct().Count());
        Assert.All(run.Roster, hero => Assert.Equal(Twin, hero));
        Assert.False(lobby.Choose(0, Twin with { Name = "Ива" }));
        Assert.False(lobby.Confirm(1, version));
        Assert.Same(run, lobby.Campaign);
        Assert.Empty(run.History);
    }

    [Fact]
    public void InvalidChoicesKeepVotesButChangingTheRosterInvalidatesThem()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new PartyLobby(1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PartyLobby(5, 0));
        var lobby = new PartyLobby(2, 0);
        Assert.True(lobby.Choose(0, Twin));
        Assert.True(lobby.Choose(1, Twin));
        int first = lobby.Revision;
        Assert.True(lobby.Confirm(0, first));
        Assert.False(lobby.Choose(0, Twin));
        Assert.False(lobby.Choose(1, Twin with { Name = "" }));
        Assert.False(lobby.Choose(1, Twin with { Class = (CharacterClassEnum)99 }));
        Assert.False(lobby.Choose(-1, Twin));
        Assert.False(lobby.Confirm(2, first));
        Assert.Equal(first, lobby.Revision);
        Assert.True(lobby.Confirmed[0]);
        Assert.True(lobby.Choose(1, Twin with { Class = CharacterClassEnum.Mage }));
        Assert.All(lobby.Confirmed, value => Assert.False(value));
        Assert.False(lobby.Confirm(1, first));
        int second = lobby.Revision;
        Assert.True(lobby.Confirm(1, second));
        Assert.True(lobby.Choose(0, Twin with { Name = "Ива" }));
        Assert.False(lobby.Confirm(0, second));
        Assert.All(lobby.Confirmed, value => Assert.False(value));
        Assert.Null(lobby.Campaign);
    }
}
