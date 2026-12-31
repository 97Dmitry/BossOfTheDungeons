using System.Threading.Channels;

namespace BossOfTheDungeons.Tests.Network;

public sealed partial class PartyProcessTests
{
    private static NetworkJournal StartingJournal() => NetworkJournal.Start(NetworkJournalJson.Instance, PartyCampaign.Start(
        [new("Лис", CharacterClassEnum.Warrior), new("Ива", CharacterClassEnum.Mage)], 37));

    private static Player Host(SaveStore store) => new("--host", "127.0.0.1:0", "--save", store.Location);

    private static (NetworkJournal Journal, Attempt Attempt) ReadHost(SaveStore store)
    {
        using var session = store.OpenSession();
        return (store.ReadNetwork()!, Assert.Single(store.ReadChronicle().Attempts));
    }

    private static async Task<(string Url, string Pin)> Invitation(Player owner) =>
        ((await owner.Until("--adr ")).Split(' ')[^1], (await owner.Until("SHA-256 ")).Split(' ')[^1]);

    private static async Task Transfer(Player old, Player guest, SaveStore next, bool recovery)
    {
        await old.Pick("Допустить");
        if (!recovery) await old.OfferHandoff();
        await guest.Pick(recovery ? "Повторить доставку" : "Принять хост");
        await guest.Write("да");
        if (!recovery) await guest.Write(next.Location);
        await guest.Write("1");
        await guest.Write("127.0.0.1:0");
        await guest.Until("Хост принят · поколение 2");
        await old.Until("Новый хост подтвердил");
        await old.WaitForExit();
    }

    [Fact]
    public async Task BothApplicationsSwitchRolesAndResumeWithFreshCredentials()
    {
        var folder = Directory.CreateTempSubdirectory("botd-switch-");
        try
        {
            var before = new SaveStore(Path.Combine(folder.FullName, "old.sqlite"));
            var after = new SaveStore(Path.Combine(folder.FullName, "next.sqlite"));
            var journal = StartingJournal();
            using (before.OpenSession())
            {
                before.CreateNetwork(journal);
                before.WriteChronicle(RunBook.Empty.Record(journal.Restore(), journal));
            }
            using var old = Host(before);
            var (url, pin) = await Invitation(old);
            using var guest = new Player("--adr", url);
            await guest.Write(pin);
            await guest.Write("Ива");
            await guest.Write(((int)CharacterClassEnum.Mage + 1).ToString());
            await Transfer(old, guest, after, false);
            var (_, newPin) = await Invitation(guest);
            Assert.NotEqual(pin, newPin);
            await guest.Until("Пауза.");
            await guest.Exit();
            var (previous, released) = ReadHost(before);
            var (active, received) = ReadHost(after);
            Assert.Equal(HostStatus.Transferred, previous.Status);
            Assert.Equal(journal.AttemptId, active.AttemptId);
            Assert.Equal(journal.Revision, active.Revision);
            Assert.Equal(1, active.HostSeat);
            Assert.Equal(HostStatus.Active, active.Status);
            Assert.Equal((journal.AttemptId, 0, "Лис", 1, true),
                (released.Id, released.Decisions, released.Name, released.HostGeneration, released.Transferred));
            Assert.Equal((2, false), (received.HostGeneration, received.Transferred));
            Assert.Equal((journal.AttemptId, 0, "Ива"), (received.Id, received.Decisions, received.Name));
            using var resumed = Host(after);
            var (resumedUrl, resumedPin) = await Invitation(resumed);
            Assert.NotEqual(newPin, resumedPin);
            using var former = new Player("--adr", resumedUrl);
            await former.Write(resumedPin);
            await former.Write("Лис");
            await former.Write(((int)CharacterClassEnum.Warrior + 1).ToString());
            await resumed.Pick("Допустить");
            await former.Until("место 1");
            await resumed.Pick("Продолжить поход");
            await former.Until("готов продолжить");
            await former.Pick("Продолжить поход");
            await former.Pick("Тихий ход");
            await resumed.Until("Подтвердить предложение");
            await former.Pick("Подтвердить предложение");
            await resumed.Pick("Подтвердить предложение");
            await resumed.Until("Ход · герой");
            await former.Exit();
            await resumed.Exit();
            var (played, continued) = ReadHost(after);
            var (unchanged, inactive) = ReadHost(before);
            Assert.Equal(1, played.Revision);
            Assert.True(played.CanReplace(active));
            Assert.Equal(0, unchanged.Revision);
            Assert.Equal(previous.Digest, unchanged.Digest);
            Assert.Equal(released, inactive);
            Assert.Equal((received.Id, "Ива", false), (continued.Id, continued.Name, continued.Transferred));
            Assert.True(continued.Decisions > received.Decisions);
        }
        finally { folder.Delete(true); }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RestartRecoversTheReleasedHostAfterLostActivationOrAcknowledgement(bool activated)
    {
        var folder = Directory.CreateTempSubdirectory("botd-redeliver-");
        try
        {
            var before = new SaveStore(Path.Combine(folder.FullName, "owner.sqlite"));
            var after = new SaveStore(Path.Combine(folder.FullName, "recipient.sqlite"));
            before.CreateNetwork(StartingJournal());
            using (var host = Host(before))
            {
                var (url, pin) = await Invitation(host);
                using var stop = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
                stop.CancelAfter(TimeSpan.FromSeconds(40));
                var views = Channel.CreateUnbounded<RoomView>();
                await using var guest = await PartyClient.ConnectAsync(new Uri(url), pin,
                    view => views.Writer.TryWrite(view), () => views.Writer.TryComplete(), stop.Token);
                Assert.True((await guest.JoinAsync(new("Ива", CharacterClassEnum.Mage))).Accepted);
                await host.Pick("Допустить");
                await host.OfferHandoff();
                var view = await views.Reader.ReadAsync(stop.Token);
                while (view.Offer == null) view = await views.Reader.ReadAsync(stop.Token);
                var stamp = view.Offer;
                var copy = NetworkJournalJson.Instance.Decode(await guest.DownloadAsync(stamp, stop.Token));
                using var session = after.OpenSession();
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
            using var recipient = new Player("--adr", address, "--recover", after.Location);
            await recipient.Write(fingerprint);
            await Transfer(delivery, recipient, after, true);
            await Invitation(recipient);
            await recipient.Until("Пауза.");
            await recipient.Exit();
            var (active, received) = ReadHost(after);
            var (previous, released) = ReadHost(before);
            Assert.Equal(2, active.Generation);
            Assert.Equal(HostStatus.Active, active.Status);
            Assert.Equal(previous.Transfer, active.Transfer);
            Assert.True(released.Transferred);
            Assert.Equal((active.AttemptId, 2, false), (received.Id, received.HostGeneration, received.Transferred));
        }
        finally { folder.Delete(true); }
    }
}
