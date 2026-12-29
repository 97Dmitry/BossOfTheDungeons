using System.Threading.Channels;

namespace BossOfTheDungeons.Tests.Network;

public sealed partial class PartyProcessTests
{
    private static NetworkJournal StartingJournal() => NetworkJournal.Start(NetworkJournalJson.Instance, PartyCampaign.Start(
        [new("Лис", CharacterClassEnum.Warrior), new("Ива", CharacterClassEnum.Mage)], 37));

    private static Player Host(SaveStore store) => new("--host", "127.0.0.1:0", "--save", store.FilePath);

    private static async Task<(string Url, string Pin)> Invitation(Player owner) =>
        ((await owner.Until("--adr ")).Split(' ')[^1], (await owner.Until("SHA-256 ")).Split(' ')[^1]);

    private static async Task Transfer(Player old, Player guest, SaveStore next, bool recovery)
    {
        await old.Pick("Допустить");
        if (!recovery) { await old.Pick("Передать хост"); await old.Write("да"); }
        await guest.Pick(recovery ? "Повторить доставку" : "Принять хост");
        await guest.Write("да");
        if (!recovery) await guest.Write(next.FilePath);
        await guest.Write("1");
        await guest.Write("127.0.0.1:0");
        await guest.Until("Хост принят · поколение 2");
        await old.Until("Новый хост подтвердил");
    }

    [Fact]
    public async Task BothApplicationsSwitchRolesAndResumeWithFreshCredentials()
    {
        var folder = Directory.CreateTempSubdirectory("botd-switch-");
        try
        {
            var before = new SaveStore(Path.Combine(folder.FullName, "old.json"));
            var after = new SaveStore(Path.Combine(folder.FullName, "next.json"));
            var journal = StartingJournal();
            before.CreateNetwork(journal);
            before.WriteChronicle(RunBook.Empty.Record(journal.Restore()));
            using var old = Host(before);
            var (url, pin) = await Invitation(old);
            using var guest = new Player("--adr", url);
            await guest.Write(pin);
            await guest.Write("Ива");
            await guest.Write(((int)CharacterClassEnum.Mage + 1).ToString());
            await Transfer(old, guest, after, false);
            var (newUrl, newPin) = await Invitation(guest);
            Assert.NotEqual(pin, newPin);
            Assert.Equal(HostStatus.Transferred, before.ReadNetwork()!.Status);
            var active = after.ReadNetwork()!;
            Assert.Equal(journal.AttemptId, active.AttemptId);
            Assert.Equal(journal.Revision, active.Revision);
            Assert.Equal(1, active.HostSeat);
            Assert.Equal(HostStatus.Active, active.Status);
            var released = Assert.Single(before.ReadChronicle().Attempts);
            Assert.Equal((journal.AttemptId, 0, "Лис", 1, true),
                (released.Id, released.Decisions, released.Name, released.HostGeneration, released.Transferred));
            var received = Assert.Single(after.ReadChronicle().Attempts);
            Assert.Equal((2, false), (received.HostGeneration, received.Transferred));
            Assert.Equal((journal.AttemptId, 0, "Ива"), (received.Id, received.Decisions, received.Name));
            await guest.Until("Пауза.");
            using var former = new Player("--adr", newUrl);
            await former.Write(newPin);
            await former.Write("Лис");
            await former.Write(((int)CharacterClassEnum.Warrior + 1).ToString());
            await guest.Pick("Допустить");
            await former.Until("место 1");
            await guest.Pick("Продолжить поход");
            await former.Until("готов продолжить");
            await former.Pick("Продолжить поход");
            await former.Pick("Тихий ход");
            await guest.Until("Подтвердить предложение");
            await former.Pick("Подтвердить предложение");
            await guest.Pick("Подтвердить предложение");
            await guest.Until("Ход · герой");
            Assert.Equal(1, after.ReadNetwork()!.Revision);
            Assert.Equal(0, before.ReadNetwork()!.Revision);
            Assert.Equal(released, Assert.Single(before.ReadChronicle().Attempts));
            var continued = Assert.Single(after.ReadChronicle().Attempts);
            Assert.Equal((received.Id, "Ива", false), (continued.Id, continued.Name, continued.Transferred));
            Assert.True(continued.Decisions > received.Decisions);
            await former.Exit();
            await guest.Exit();
        }
        finally { folder.Delete(true); }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ReopenAfterReleaseEvenIfActivationOrAcknowledgementWasLost(bool activated)
    {
        var folder = Directory.CreateTempSubdirectory("botd-redeliver-");
        try
        {
            var before = new SaveStore(Path.Combine(folder.FullName, "owner.json"));
            var after = new SaveStore(Path.Combine(folder.FullName, "recipient.json"));
            before.CreateNetwork(StartingJournal());
            using (var host = Host(before))
            {
                var (url, pin) = await Invitation(host);
                using var stop = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
                stop.CancelAfter(TimeSpan.FromSeconds(15));
                var views = Channel.CreateUnbounded<RoomView>();
                await using var guest = await PartyClient.ConnectAsync(new Uri(url), pin,
                    view => views.Writer.TryWrite(view), () => views.Writer.TryComplete(), stop.Token);
                Assert.True((await guest.JoinAsync(new("Ива", CharacterClassEnum.Mage))).Accepted);
                await host.Pick("Допустить");
                await host.Pick("Передать хост");
                await host.Write("да");
                var view = await views.Reader.ReadAsync(stop.Token);
                while (view.Offer == null) view = await views.Reader.ReadAsync(stop.Token);
                var stamp = view.Offer;
                var copy = NetworkJournalJson.Instance.Decode(await guest.DownloadAsync(stamp, stop.Token));
                after.CreateNetwork(copy);
                Assert.Equal(stamp, await guest.ReadyAsync(stamp));
                if (activated) after.WriteNetwork(copy.Activate(stamp));
                await host.Crash();
            }
            Assert.Equal(HostStatus.Transferred, before.ReadNetwork()!.Status);
            if (!activated)
            {
                using var waiting = Host(after);
                await waiting.Exit(2);
            }
            using var delivery = Host(before);
            var (address, fingerprint) = await Invitation(delivery);
            using var recipient = new Player("--adr", address, "--recover", after.FilePath);
            await recipient.Write(fingerprint);
            await Transfer(delivery, recipient, after, true);
            await Invitation(recipient);
            Assert.Equal(2, after.ReadNetwork()!.Generation);
            Assert.Equal(HostStatus.Active, after.ReadNetwork()!.Status);
            Assert.Equal(before.ReadNetwork()!.Transfer, after.ReadNetwork()!.Transfer);
            Assert.True(Assert.Single(before.ReadChronicle().Attempts).Transferred);
            var received = Assert.Single(after.ReadChronicle().Attempts);
            Assert.Equal((after.ReadNetwork()!.AttemptId, 2, false), (received.Id, received.HostGeneration, received.Transferred));
            await recipient.Exit();
        }
        finally { folder.Delete(true); }
    }
}
