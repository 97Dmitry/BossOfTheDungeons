using System.Text;

namespace BossOfTheDungeons.Tests.Persistence;

public sealed class RulesEditionTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RejectsOldPartyRewardsBeforeReadingObsoleteActions(bool network)
    {
        const string json = """
            {"NetworkVersion":2,"Version":15,"Revision":1,"Actions":[{"party":"obsolete"}]}
            """;
        using var input = new MemoryStream(Encoding.UTF8.GetBytes(json));
        var error = Assert.Throws<InvalidDataException>(() =>
        {
            if (network) NetworkJournalJson.Read(input);
            else PartyReplay.Read(input);
        });
        Assert.Contains("Редакция журнала", error.Message);
        Assert.Contains("редакция 2", error.Message);
    }

    [Fact]
    public void EarlierPartyResultsStayReadableWithoutCompetingAgainstUpdatedRules()
    {
        var party = PartyCampaign.Start([new("Лис", CharacterClassEnum.Mage), new("Кот", CharacterClassEnum.Warrior)], 5);
        var current = Assert.Single(RunBook.Empty.Record(party).Attempts);
        Assert.Equal(2, current.Start.Revision);
        var old = current with { Id = Guid.NewGuid(), Start = current.Start with { Revision = 1 } };
        var book = RunBook.Empty with { Attempts = [old] };
        using var data = new MemoryStream();
        book.Record(party).Write(data);
        data.Position = 0;
        var attempts = RunBookJson.Read(data).Attempts;
        Assert.Equal([current, old], attempts);
        Assert.NotEqual(current.Start, old.Start);
    }
}
