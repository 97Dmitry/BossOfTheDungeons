using System.Text.RegularExpressions;

namespace BossOfTheDungeons.Tests.Network;

public sealed partial class PartyProcessTests
{
    // All endpoints (including the advertised public address) stay on loopback.
    // The test passes a path to the host application and never loads the host key.
    private static Player Relay(string config, bool standalone = false) =>
        new(standalone, "--relay", "127.0.0.1:0", "--public", "https://127.0.0.1", "--config", config);

    private static async Task<string> RelayAddress(Player process, string config)
    {
        string address = (await process.Until("Адрес ретранслятора ")).Split(' ')[^1];
        Assert.Matches(@"^https://127\.0\.0\.1:[1-9]\d*/relay/[0-9a-fA-F]{64}$", address);
        Assert.True(File.Exists(Path.Combine(config, "relay.pfx")));
        Assert.True(File.Exists(Path.Combine(config, "host.key")));
        return address;
    }

    private static async Task ChooseRelay(Player host, string address, string config)
    {
        await host.Write("да");
        await host.Write(address);
        await host.Write(Path.Combine(config, "host.key"));
    }

    private static async Task<(string Url, string Pin)> RoomInvitation(Player host, string address)
    {
        var invite = await Invitation(host);
        Assert.Matches($"^{Regex.Escape(address)}/room/[0-9a-f]{{32}}$", invite.Url);
        Assert.Matches("^[0-9a-fA-F]{64}$", invite.Pin);
        Assert.NotEqual(address.Split('/')[^1], invite.Pin, StringComparer.OrdinalIgnoreCase);
        return invite;
    }

    private static async Task<NetworkJournal> ResumeFight(Player host, Player guest, string pin, PartyCampaign local,
        NetworkJournal checkpoint, SaveStore save)
    {
        await host.Until($"ревизия {checkpoint.Revision} · экран");
        await host.Until("Пауза.");
        bool switched = checkpoint.Status == HostStatus.Transferred;
        await Admit(host, guest, pin, switched ? "Ива" : "Лис", switched ? "1" : "3");
        await guest.Until($"место {(switched ? 1 : 2)}");
        await host.Pick("Продолжить поход");
        await guest.Until("готов продолжить");
        await guest.Pick("Продолжить поход");
        await FinishFight(switched ? guest : host, switched ? host : guest, local);
        await guest.Exit();
        await host.Until("Пауза.");
        await host.Exit();

        var active = VerifyFight(save, local);
        Assert.Equal(HostStatus.Active, active.Status);
        Assert.Equal(checkpoint.AttemptId, active.AttemptId);
        Assert.Equal(checkpoint.Commits.Select(c => c.RequestId),
            active.Commits.Take(checkpoint.Revision).Select(c => c.RequestId));
        return active;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RelayHandoffDuringBattleCreatesANewRoomAndResumesTheSameTurn(bool standalone)
    {
        var folder = Directory.CreateTempSubdirectory("botd-relay-transfer-");
        try
        {
            var before = new SaveStore(Path.Combine(folder.FullName, "before.pglite"));
            var after = new SaveStore(Path.Combine(folder.FullName, "after.pglite"));
            string config = Path.Combine(folder.FullName, "relay");
            using var relay = Relay(config, standalone);
            string address = await RelayAddress(relay, config);
            using var owner = new Player("--host", "internet", "--save", before.Location, "--seed", "37");
            await owner.Write("Ива");
            await owner.Write("1");
            await ChooseRelay(owner, address, config);
            var first = await RoomInvitation(owner, address);
            using var recipient = new Player("--adr", first.Url);
            var local = await StartFight(owner, recipient, first.Pin);

            await owner.OfferHandoff();
            await recipient.Pick("Принять хост");
            await recipient.Write("да");
            await recipient.Write(after.Location);
            await recipient.Write("2");
            await ChooseRelay(recipient, address, config);
            await recipient.Until("Хост принят · поколение 2");
            await owner.Until("Новый хост подтвердил");
            var second = await RoomInvitation(recipient, address);
            Assert.NotEqual(first.Url, second.Url);
            Assert.NotEqual(first.Pin, second.Pin);
            await owner.WaitForExit();
            var checkpoint = VerifyFight(before, local);
            Assert.Equal(HostStatus.Transferred, checkpoint.Status);
            Assert.Equal(2, checkpoint.Revision);

            using var former = new Player("--adr", second.Url);
            var active = await ResumeFight(recipient, former, second.Pin, local, checkpoint, after);
            Assert.Equal(2, active.Generation);
            Assert.Equal(1, active.HostSeat);
            Assert.Equal(checkpoint.Transfer, active.Transfer);
            Assert.Equal(checkpoint.Digest, before.ReadNetwork()!.Digest);
            await relay.Exit();
        }
        finally { folder.Delete(true); }
    }

    [Fact]
    public async Task RelayRestartPreservesTheConfigAndResumesTheHostsBattleFromDisk()
    {
        var folder = Directory.CreateTempSubdirectory("botd-relay-restart-");
        try
        {
            var store = new SaveStore(Path.Combine(folder.FullName, "party.pglite"));
            string config = Path.Combine(folder.FullName, "relay");
            using var relay = Relay(config);
            string address = await RelayAddress(relay, config);
            using var host = new Player("--host", "internet", "--save", store.Location, "--seed", "37");
            await host.Write("Ива");
            await host.Write("1");
            await ChooseRelay(host, address, config);
            var first = await RoomInvitation(host, address);
            PartyCampaign local;
            using (var guest = new Player("--adr", first.Url))
            {
                local = await StartFight(host, guest, first.Pin);
                await relay.Crash();
                await host.Until("Связь с ретранслятором потеряна.");
                await host.Until("Повторить через интернет");
            }

            // The dedicated service must be able to take over an existing game-mode identity.
            using var replacement = Relay(config, standalone: true);
            string nextAddress = await RelayAddress(replacement, config);
            Assert.Equal(address.Split('/')[^1], nextAddress.Split('/')[^1]);
            await host.Write("1");
            await ChooseRelay(host, nextAddress, config);
            var second = await RoomInvitation(host, nextAddress);
            Assert.NotEqual(first.Url.Split('/')[^1], second.Url.Split('/')[^1]);
            Assert.NotEqual(first.Pin, second.Pin);
            await host.Until($"ревизия {Revision(local)} · экран");
            await host.Until("Пауза.");
            await host.Exit();
            var checkpoint = VerifyFight(store, local);
            Assert.Equal(1, checkpoint.Generation);
            Assert.Equal(2, checkpoint.Revision);

            // Reopen the database in a fresh process, with no in-memory state from the lost relay.
            using var restarted = new Player("--host", "internet", "--save", store.Location);
            await ChooseRelay(restarted, nextAddress, config);
            var third = await RoomInvitation(restarted, nextAddress);
            using var reconnected = new Player("--adr", third.Url);
            var active = await ResumeFight(restarted, reconnected, third.Pin, local, checkpoint, store);
            Assert.True(active.CanReplace(checkpoint));
            await replacement.Exit();
        }
        finally { folder.Delete(true); }
    }
}
