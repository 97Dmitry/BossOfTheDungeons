using System.Text.Json;
using BossOfTheDungeons.Contracts.Replays;
using BossOfTheDungeons.Tests.Persistence;

namespace BossOfTheDungeons.Tests.Interface;

internal static class ExampleSave
{
    public static MemoryCampaignStore Open(string file)
    {
        string? root = AppContext.BaseDirectory;
        while (root != null && !File.Exists(Path.Combine(root, "BossOfTheDungeons.sln")))
            root = Path.GetDirectoryName(root);
        Assert.NotNull(root);
        var path = Path.Combine(root, "tests", "BossOfTheDungeons.Tests", "Fixtures", file);
        var decisions = File.ReadAllBytes(path);
        var store = new MemoryCampaignStore();
        if (file is "respite.json" or "cleansing.json")
        {
            var run = Campaign.Start("Дозор", CharacterClassEnum.Warrior, 105);
            foreach (var decision in DecisionCodec.Decode(decisions)) Assert.True(run.Play(decision));
            store.Write(run);
            return store;
        }

        var party = file switch
        {
            "party.json" => PartyCampaign.Start([new("Лис", CharacterClassEnum.Shadow), new("Ива", CharacterClassEnum.Warrior)], 37),
            "revival.json" => PartyCampaign.Start([new("Ива", CharacterClassEnum.Warrior), new("Иней", CharacterClassEnum.Warrior),
                new("Огонь", CharacterClassEnum.Mage)], 7),
            _ => throw new ArgumentOutOfRangeException(nameof(file))
        };
        foreach (var order in JsonSerializer.Deserialize<PartyDecision[]>(decisions, DecisionCodec.Options)!)
            Assert.True(party.Play(order.Seat, order));
        store.CreateNetwork(PartyHistory.Journal(party));
        return store;
    }
}
