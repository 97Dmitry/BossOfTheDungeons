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

    private static async Task Admit(Player host, Player guest, string pin, string name, string heroClass)
    {
        await guest.Write(pin);
        await guest.Write(name);
        await guest.Write(heroClass);
        var code = Regex.Match(await guest.Until("Сверьте с хостом код"), @"\b\d{6}\b");
        Assert.True(code.Success);
        string offer = await host.Until("Заявка ");
        Assert.True(offer.Contains(code.Value, StringComparison.Ordinal));
        await host.Pick("Допустить");
    }

    private static async Task<NetworkJournal> Attack(Player first, Player second, SaveStore save)
    {
        var previous = save.ReadNetwork()!;
        int actor = previous.Restore().Battle!.ActiveSeat!.Value;
        await (actor == 0 ? first : second).Pick("Удар → враг");
        string next = $"ревизия {previous.Revision + 1} · экран";
        await first.Until(next);
        await second.Until(next);
        var journal = save.ReadNetwork()!;
        Assert.Equal(previous.Revision + 1, journal.Revision);
        var action = Assert.IsType<PartyDecision.Act>(Assert.Single(journal.Commits[^1].Decisions));
        Assert.Equal(actor, action.Seat);
        return journal;
    }

    private static async Task<NetworkJournal> StartFight(Player first, Player second, string pin, SaveStore save)
    {
        await Admit(first, second, pin, "Лис", "3");
        await second.Until("Подтвердить состав");
        await first.Pick("Подтвердить состав");
        await second.Pick("Подтвердить состав");
        await first.Pick("Тихий ход");
        await second.Until("Подтвердить предложение");
        await first.Pick("Подтвердить предложение");
        await second.Pick("Подтвердить предложение");
        await first.Until("Ход · герой");
        await second.Until("Ход · герой");
        var checkpoint = await Attack(first, second, save);
        Assert.Equal(2, checkpoint.Revision);
        Assert.NotNull(checkpoint.Restore().Battle);
        return checkpoint;
    }

    private static async Task ResumeFight(Player host, Player guest, string pin, NetworkJournal checkpoint, SaveStore save)
    {
        var active = save.ReadNetwork()!;
        Assert.Equal(HostStatus.Active, active.Status);
        Assert.Equal(checkpoint.AttemptId, active.AttemptId);
        Assert.Equal(checkpoint.Revision, active.Revision);
        Assert.Equal(checkpoint.Restore().History, active.Restore().History);
        await host.Until("Пауза.");
        bool switched = active.HostSeat == 1;
        await Admit(host, guest, pin, switched ? "Ива" : "Лис", switched ? "1" : "3");
        await guest.Until($"место {(switched ? 1 : 2)}");
        await host.Pick("Продолжить поход");
        await guest.Until("готов продолжить");
        await guest.Pick("Продолжить поход");
        while (active.Restore().Battle != null)
            active = switched ? await Attack(guest, host, save) : await Attack(host, guest, save);
        await host.Until("Победа отряда");
        await guest.Until("Победа отряда");
        Assert.Equal(1, active.Restore().Cleared);
        await guest.Exit();
        await host.Until("Пауза.");
        await host.Exit();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RelayHandoffDuringBattleCreatesANewRoomAndResumesTheSameTurn(bool standalone)
    {
        var folder = Directory.CreateTempSubdirectory("botd-relay-transfer-");
        try
        {
            var before = new SaveStore(Path.Combine(folder.FullName, "before.json"));
            var after = new SaveStore(Path.Combine(folder.FullName, "after.json"));
            string config = Path.Combine(folder.FullName, "relay");
            using var relay = Relay(config, standalone);
            string address = await RelayAddress(relay, config);
            using var owner = new Player("--host", "internet", "--save", before.FilePath, "--seed", "37");
            await owner.Write("Ива");
            await owner.Write("1");
            await ChooseRelay(owner, address, config);
            var first = await RoomInvitation(owner, address);
            using var recipient = new Player("--adr", first.Url);
            var checkpoint = await StartFight(owner, recipient, first.Pin, before);

            await owner.Pick("Передать хост");
            await owner.Write("да");
            await recipient.Pick("Принять хост");
            await recipient.Write("да");
            await recipient.Write(after.FilePath);
            await recipient.Write("2");
            await ChooseRelay(recipient, address, config);
            await recipient.Until("Хост принят · поколение 2");
            await owner.Until("Новый хост подтвердил");
            var second = await RoomInvitation(recipient, address);
            Assert.NotEqual(first.Url, second.Url);
            Assert.NotEqual(first.Pin, second.Pin);
            Assert.Equal(HostStatus.Transferred, before.ReadNetwork()!.Status);
            Assert.Equal(2, after.ReadNetwork()!.Generation);
            Assert.Equal(1, after.ReadNetwork()!.HostSeat);

            using var former = new Player("--adr", second.Url);
            await ResumeFight(recipient, former, second.Pin, checkpoint, after);
            Assert.Equal(checkpoint.Revision, before.ReadNetwork()!.Revision);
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
            var store = new SaveStore(Path.Combine(folder.FullName, "party.json"));
            string config = Path.Combine(folder.FullName, "relay");
            using var relay = Relay(config);
            string address = await RelayAddress(relay, config);
            using var host = new Player("--host", "internet", "--save", store.FilePath, "--seed", "37");
            await host.Write("Ива");
            await host.Write("1");
            await ChooseRelay(host, address, config);
            var first = await RoomInvitation(host, address);
            NetworkJournal checkpoint;
            using (var guest = new Player("--adr", first.Url))
            {
                checkpoint = await StartFight(host, guest, first.Pin, store);
                await relay.Crash();
                await host.Until("Связь с ретранслятором потеряна.");
                await host.Until("Повторить через интернет");
            }
            Assert.Equal(checkpoint.Digest, store.ReadNetwork()!.Digest);

            // The dedicated service must be able to take over an existing game-mode identity.
            using var replacement = Relay(config, standalone: true);
            string nextAddress = await RelayAddress(replacement, config);
            Assert.Equal(address.Split('/')[^1], nextAddress.Split('/')[^1]);
            await host.Write("1");
            await ChooseRelay(host, nextAddress, config);
            var second = await RoomInvitation(host, nextAddress);
            Assert.NotEqual(first.Url.Split('/')[^1], second.Url.Split('/')[^1]);
            Assert.NotEqual(first.Pin, second.Pin);
            Assert.Equal(1, store.ReadNetwork()!.Generation);
            using var reconnected = new Player("--adr", second.Url);
            await ResumeFight(host, reconnected, second.Pin, checkpoint, store);
            await replacement.Exit();
        }
        finally { folder.Delete(true); }
    }
}
