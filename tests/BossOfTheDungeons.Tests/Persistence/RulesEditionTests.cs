using System.Text;

namespace BossOfTheDungeons.Tests.Persistence;

public sealed class RulesEditionTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RejectsUnknownPartyRulesBeforeReadingActions(bool network)
    {
        string json = $$"""
            {"NetworkVersion":{{NetworkJournalJson.CurrentVersion}},"Version":{{PartyReplay.CurrentVersion}},
             "Revision":999,"Actions":[{"party":"unknown"}]}
            """;
        using var input = new MemoryStream(Encoding.UTF8.GetBytes(json));
        var error = Assert.Throws<InvalidDataException>(() =>
        {
            if (network) NetworkJournalJson.Read(input);
            else PartyReplay.Read(input);
        });
        Assert.Contains("Редакция журнала", error.Message);
        Assert.Contains($"редакция {PartyReplay.CurrentRevision}", error.Message);
    }

    [Fact]
    public void TheChronicleRequiresTheCurrentPartyEdition()
    {
        var party = PartyCampaign.Start([new("Лис", CharacterClassEnum.Mage), new("Кот", CharacterClassEnum.Warrior)], 5);
        var current = Assert.Single(RunBook.Empty.Record(party).Attempts);
        Assert.Equal(PartyReplay.CurrentRevision, current.Start.Revision);
        var invalid = current with { Id = Guid.NewGuid(), Start = current.Start with { Revision = 999 } };
        var book = RunBook.Empty with { Attempts = [invalid] };
        using var encodedChronicle = new MemoryStream();
        book.Record(party).Write(encodedChronicle);
        encodedChronicle.Position = 0;
        Assert.True(current.Valid);
        Assert.False(invalid.Valid);
        Assert.Throws<InvalidDataException>(() => RunBookJson.Read(encodedChronicle));
    }
}
