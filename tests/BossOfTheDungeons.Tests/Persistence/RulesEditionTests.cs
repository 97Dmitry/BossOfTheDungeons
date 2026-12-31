using System.Text;

namespace BossOfTheDungeons.Tests.Persistence;

public sealed class RulesEditionTests
{
    [Fact]
    public void TheHandoffChecksTheRulesBeforeReadingDecisions()
    {
        string json = $$"""
            {"NetworkVersion":{{NetworkJournalJson.CurrentVersion}},"Version":{{RulesEdition.Version}},
             "Revision":999,"Commits":[{"Decisions":[{"party":"unknown"}]}]}
            """;
        var error = Assert.Throws<InvalidDataException>(() => NetworkJournalJson.Instance.Decode(Encoding.UTF8.GetBytes(json)));
        Assert.Contains("Редакция журнала", error.Message);
        Assert.Contains($"редакция {RulesEdition.Party}", error.Message);
    }

    [Fact]
    public void TheChronicleRequiresTheCurrentPartyEdition()
    {
        var party = PartyCampaign.Start([new("Лис", CharacterClassEnum.Mage), new("Кот", CharacterClassEnum.Warrior)], 5);
        var journal = PartyHistory.Journal(party);
        var current = Assert.Single(RunBook.Empty.Record(party, journal).Attempts);
        Assert.Equal(RulesEdition.Party, current.Start.Revision);
        var invalid = current with { Id = Guid.NewGuid(), Start = current.Start with { Revision = 999 } };
        var book = RunBook.Empty with { Attempts = [invalid] };
        using var file = new SaveFile();
        Assert.True(current.Valid);
        Assert.False(invalid.Valid);
        Assert.False((current with { HostGeneration = 0 }).Valid);
        Assert.Throws<InvalidDataException>(() => file.Store.WriteChronicle(book.Record(party, journal)));
    }
}
