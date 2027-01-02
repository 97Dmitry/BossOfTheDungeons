using BossOfTheDungeons.Desktop.Network;
using BossOfTheDungeons.Tests.Persistence;
using BossOfTheDungeons.Tests.Progression;

namespace BossOfTheDungeons.Tests.Network;

public sealed partial class PartyProcessTests
{
    [Fact]
    public async Task TheHostAndGuestCanCancelDifferentForksBeforeChoosingAndKeepTheirChoicesOnDisk()
    {
        // Both warriors can afford a reset after the crown. Leave the last choice to each player.
        var run = PartyCampaign.Start([new("Ива", CharacterClassEnum.Warrior), new("Лис", CharacterClassEnum.Warrior)], 348);
        PartyCampaignTests.Through(run, Dungeon.CampaignDepth);
        PartyCampaignTests.Agree(run, new Decision.EnterEcho());
        var branches = PathTalents.Branches(Ascendancy.Berserker);
        for (int seat = 0; seat < 2; seat++)
        {
            Assert.True(run.Play(seat, new PartyDecision.Personal(seat, new Decision.RefundPath())));
            foreach (var id in branches[seat].Nodes.Take(3))
                Assert.True(run.Play(seat, new PartyDecision.Personal(seat, new Decision.Train(id))));
        }

        using var file = new SaveFile();
        var store = file.Store;
        var journal = PartyHistory.Journal(run);
        using (store.OpenSession())
        {
            store.CreateNetwork(journal);
            store.WriteChronicle(RunBook.Empty.Record(run, journal));
        }
        using var host = Host(store);
        var (url, pin) = await Invitation(host);
        var client = new NetworkSession(guest: url);
        using var guest = new Window(client);
        await guest.Submit("Отпечаток SHA-256", pin);
        await guest.Submit("Имя героя", "Лис");
        await guest.Pick("Воин");
        await host.Pick("Допустить");
        await host.Pick("Продолжить поход");
        await guest.Until(s => s.Lines.Any(line => line.Contains("готов продолжить")));
        await guest.Act("resume-");

        var first = branches[0].Nodes[3];
        var second = branches[1].Nodes[4];
        string label = PathTalents.Describe(first).Name;
        await guest.Act($"train:{second}");
        await guest.Until(s => s.Title == "Подтвердить выбор?");
        Assert.Equal(0, client.Selected);
        Assert.Contains(PathTalents.Describe(branches[1].Nodes[3]).Name, client.Choices[1].Detail);
        client.Back();
        await guest.Until(s => !s.Busy && s.Room?.Revision == journal.Revision);

        await host.Write("/" + label);
        await host.Pick("Талант подкласса · " + label);
        await host.Until(PathTalents.Describe(branches[0].Nodes[4]).Name);
        await host.Until("Чтобы подтвердить выбор");
        await host.Write("");
        await host.Pick("Талант подкласса · " + label);
        await host.Until("Чтобы подтвердить выбор");
        await host.Write("да");
        await guest.Until(s => s.Room?.Revision == journal.Revision + 1);

        await guest.Act($"train:{second}");
        await guest.Until(s => s.Title == "Подтвердить выбор?");
        client.Select(1);
        client.Confirm();
        await guest.Until(s => s.Room?.Revision == journal.Revision + 2);
        await guest.Act("reset:path");
        await guest.Until(s => s.Title == "Подтвердить выбор?");
        Assert.Contains("40 золота", client.Choices[1].Detail);
        Assert.Contains(PathTalents.Describe(second).Name, client.Choices[1].Detail);
        client.Back();
        await guest.Until(s => s.Room?.Revision == journal.Revision + 2);
        await host.Exit();

        var restored = ReadHost(store).Journal.Restore();
        Assert.Equal(run.History.Count + 2, restored.History.Count);
        Assert.True(restored.Heroes[0].Has(first));
        Assert.True(restored.Heroes[1].Has(second));
        Assert.Equal(run.Heroes[1].Gold, restored.Heroes[1].Gold);
    }
}
