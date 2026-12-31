using BossOfTheDungeons.Desktop.Network;

namespace BossOfTheDungeons.Tests.Network;

public sealed partial class PartyProcessTests
{
    // Start just before the mage's turn. The warrior acts next, including
    // when the mage spends this turn on joint defence.
    private static PartyCampaign BeforeBrace(SaveStore store)
    {
        var local = PartyCampaign.Start([new("Ива", CharacterClassEnum.Mage), new("Лис", CharacterClassEnum.Warrior)], 37);
        var journal = NetworkJournal.Start(NetworkJournalJson.Instance, local).Append(new NetworkCommit(1, Guid.NewGuid(),
            $"yes-{Guid.NewGuid():N}", [new PartyDecision.Propose(0, new Decision.Enter(Route.Shelter)),
                new PartyDecision.Confirm(0, 1), new PartyDecision.Confirm(1, 1)]));
        using var session = store.OpenSession();
        store.CreateNetwork(journal);
        local = journal.Restore();
        store.WriteChronicle(RunBook.Empty.Record(local, journal));
        Assert.Equal(0, local.Battle!.ActiveSeat);
        return local;
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task MixedClientsBraceOnceDespiteLostReplyAndFinishAfterHandoff(bool desktopHost, bool throughRelay)
    {
        var folder = Directory.CreateTempSubdirectory("botd-brace-");
        // This collection runs exclusively. Desktop runs in the test process,
        // so isolate its operator settings just like the terminal child.
        string? preset = Environment.GetEnvironmentVariable("BOTD_RELAY_ADDRESS");
        string? key = Environment.GetEnvironmentVariable("BOTD_RELAY_KEY_FILE");
        try
        {
            if (throughRelay)
            {
                Environment.SetEnvironmentVariable("BOTD_RELAY_ADDRESS", null);
                Environment.SetEnvironmentVariable("BOTD_RELAY_KEY_FILE", null);
            }
            var before = new SaveStore(Path.Combine(folder.FullName, "before.sqlite"));
            var after = new SaveStore(Path.Combine(folder.FullName, "after.sqlite"));
            var local = BeforeBrace(before);
            string config = Path.Combine(folder.FullName, "relay");
            using var relay = throughRelay ? Relay(config) : null;
            string? address = relay == null ? null : await RelayAddress(relay, config);
            string bind = address == null ? "127.0.0.1:0" : "internet";

            if (desktopHost)
            {
                using var owner = new Window(new NetworkSession(host: bind, path: before.Location));
                if (address != null) await OpenDesktopRelay(owner, address, config);
                var (url, pin) = await owner.Invitation();
                await using var link = new LostReply(url);
                using var terminal = new Player("--adr", link.Invitation);
                await AdmitTerminal(owner, terminal, pin, 1);
                await Coordinate(owner, terminal, link, local);

                await owner.Act("handoff:1");
                await owner.Pick("Передать хост · Лис");
                await terminal.Pick("Принять хост");
                await terminal.Write("да");
                await terminal.Write(after.Location);
                await terminal.Write(address == null ? "1" : "2");
                if (address == null) await terminal.Write("127.0.0.1:0");
                else await ChooseRelay(terminal, address, config);
                await terminal.Until("Хост принят · поколение 2");
                await owner.Until(s => s.Title == "Комната закрыта");
                var (next, newPin) = await Invitation(terminal);
                Assert.NotEqual(pin, newPin);
                using (var former = new Window(new NetworkSession(guest: next)))
                {
                    await AdmitDesktop(terminal, former, newPin, 0);
                    await FinishAfterBrace(former, terminal, local);
                }
                await terminal.Exit();
            }
            else
            {
                using var owner = new Player("--host", bind, "--save", before.Location);
                if (address != null) await ChooseRelay(owner, address, config);
                var (url, pin) = await Invitation(owner);
                await using var link = new LostReply(url);
                using var desktop = new Window(new NetworkSession(guest: link.Invitation));
                await AdmitDesktop(owner, desktop, pin, 1);
                await Coordinate(desktop, owner, link, local);

                await Align(owner, desktop.Room);
                await owner.OfferHandoff();
                await desktop.Act("receive-");
                await desktop.Pick("Принять");
                await desktop.Submit("Новый файл отряда", after.Location);
                if (address == null) await desktop.Pick("127.0.0.1");
                else
                {
                    await desktop.Pick("Через интернет");
                    await OpenDesktopRelay(desktop, address, config);
                }
                await owner.Until("Новый хост подтвердил");
                await owner.WaitForExit();
                var (next, newPin) = await desktop.Invitation();
                Assert.NotEqual(pin, newPin);
                using var former = new Player("--adr", next);
                await AdmitTerminal(desktop, former, newPin, 0);
                await FinishAfterBrace(desktop, former, local);
                await former.Exit();
            }

            var (previous, released) = ReadHost(before);
            var (current, received) = ReadHost(after);
            Assert.True(released.Transferred);
            Assert.False(received.Transferred);
            Assert.Equal(HostStatus.Transferred, previous.Status);
            Assert.Equal(HostStatus.Active, current.Status);
            Assert.Equal(2, previous.Revision);
            Assert.Equal(previous.Commits.Select(c => c.RequestId), current.Commits.Take(2).Select(c => c.RequestId));
            Assert.Equal(local.History, current.Restore().History);
            Assert.Single(current.Commits, c => c.Decisions[0] is PartyDecision.Brace);
            Assert.Equal(1, current.Restore().Cleared);
            if (relay != null) await relay.Exit();
        }
        finally
        {
            if (throughRelay)
            {
                Environment.SetEnvironmentVariable("BOTD_RELAY_ADDRESS", preset);
                Environment.SetEnvironmentVariable("BOTD_RELAY_KEY_FILE", key);
            }
            folder.Delete(true);
        }
    }

    private static async Task OpenDesktopRelay(Window desktop, string address, string config)
    {
        await desktop.Submit("Адрес ретранслятора", address);
        await desktop.Submit("Путь к host.key", Path.Combine(config, "host.key"));
        await desktop.Pick("Создать");
    }

    private static async Task AdmitTerminal(Window host, Player guest, string pin, int seat)
    {
        await guest.Write(pin);
        await guest.Write(seat == 1 ? "Лис" : "Ива");
        await guest.Write(seat == 1 ? "1" : "3");
        await guest.Until("Сверьте с хостом код");
        await host.Act("allow-");
        await guest.Until($"место {seat + 1} · ревизия");
        await host.Act("resume-");
        await guest.Until("готов продолжить");
        await guest.Pick("Продолжить поход");
        await host.Until(s => s.Room?.Choices.Any(c => c.Id == "signal:0") == true);
    }

    private static async Task AdmitDesktop(Player host, Window guest, string pin, int seat)
    {
        await guest.Submit("Отпечаток SHA-256", pin);
        await guest.Submit("Имя героя", seat == 1 ? "Лис" : "Ива");
        await guest.Pick(seat == 1 ? "Воин" : "Маг");
        await guest.Until(s => s.Title == "Допуск в отряд");
        await host.Pick("Допустить");
        await host.Pick("Продолжить поход");
        await guest.Until(s => s.Lines.Any(line => line.Contains("готов продолжить")));
        await guest.Act("resume-");
        await guest.Until(s => s.Room?.Choices.Any(c => c.Id == "signal:0") == true);
    }

    // Signals and declines publish a fresh menu without a new durable revision.
    private static Task Align(Player terminal, RoomView room) =>
        terminal.Until($"ревизия {room.Revision} · экран {room.Sequence}");

    private static async Task Coordinate(Window desktop, Player terminal, LostReply link, PartyCampaign local)
    {
        bool desktopHost = desktop.Room.Seat == 0;
        async Task Choose(int seat, string id, string label)
        {
            if (desktop.Room.Seat == seat) await desktop.Act(id);
            else
            {
                await Align(terminal, desktop.Room);
                await terminal.Pick(label);
            }
        }

        await Choose(1, "signal:0", "Предложить цель · враг 1");
        await desktop.Until(s => s.Room?.Battle?.Signals.Any(p => p.Seat == 1 && p.Enemy == 0) == true);
        await Choose(1, "signal:ready", "Готов");
        await desktop.Until(s => s.Room?.Battle?.Signals.Any(p => p.Seat == 1 && p.Enemy == 0 && p.Ready) == true);

        Assert.Contains("Лис · цель — враг 1 · готов", desktop.Room.Lines);
        var plan = Assert.IsType<BracePlan>(local.Battle!.Brace(0, 1));
        async Task Propose()
        {
            await Choose(0, "brace:1", "Щит к щиту");
            await desktop.Until(s => s.Room?.Battle?.Brace != null);
            var scene = MatchBattle(desktop.Room, local, 1);
            Assert.Equal(new RoomBrace(0, 1, 1, plan.ActorBarrier, plan.PartnerBarrier), scene.Brace);
        }

        await Propose();
        await Choose(1, "no-", "Отменить предложение");
        await desktop.Until(s => s.Room?.Battle is { Brace: null });
        MatchBattle(desktop.Room, local, 1);
        Assert.Contains("Лис отменяет «Щит к щиту». Мана и ход сохранены.", desktop.Room.Lines);

        await Propose();
        // The guest must already have the proposal before replies are held.
        if (desktopHost) await Align(terminal, desktop.Room);
        link.Hold();
        if (desktopHost) await terminal.Pick("Подтвердить предложение");
        else await desktop.Act("yes-");
        if (desktopHost) await desktop.Until(s => s.Room?.Revision == 2);
        else await terminal.Until("ревизия 2 · экран");
        await link.Disconnect();
        if (desktopHost)
        {
            await terminal.Until("Ответа нет.");
            await terminal.Until("Последнее действие принято · ревизия 2.");
        }
        await desktop.Until(s => s.Room?.Revision == 2 && s.Room.Choices.Any(c => c.Id.StartsWith("resume-")));
        if (!desktopHost)
        {
            Assert.NotNull(desktop.Room.LastRequest);
            Assert.Equal(2, desktop.Room.LastAppliedAt);
        }
        Assert.True(local.Play(0, new PartyDecision.Brace(0, 1)));
        Assert.True(local.Play(1, new PartyDecision.Confirm(1, local.Pending!.Number)));
        var accepted = MatchBattle(desktop.Room, local, 2);
        Assert.Empty(accepted.Signals);
        Assert.Null(accepted.Brace);
        Assert.Equal(1, accepted.ActiveSeat);
        var result = Assert.Single(accepted.Events, e => e.Kind == EventKind.Braced);
        Assert.Equal((0, 1, 1), (result.Seat, result.Subject, result.Amount));
        Assert.Contains(desktop.Room.Lines, line => line.Contains("Щит к щиту · Ива и Лис · потрачено по 1 м."));
    }

    private static RoomBattle MatchBattle(RoomView room, PartyCampaign local, int revision)
    {
        Assert.Equal(revision, room.Revision);
        var scene = Assert.IsType<RoomBattle>(room.Battle);
        Assert.True(scene.ValidFor(room.Seat));
        var battle = local.Battle!;
        Assert.Equal(battle.Time, scene.Time);
        Assert.Equal(battle.ActiveSeat, scene.ActiveSeat);
        Assert.Equal(battle.Members.Select(m => (m.Life, m.Mana, m.Barrier, m.HeroReadiness)),
            scene.Heroes.Select(h => (h.Life, h.Mana, h.Barrier, h.Readiness)));
        Assert.Equal(battle.Enemies.Select(e => e.Health), scene.Enemies.Select(e => e.Health));
        return scene;
    }

    private static async Task FinishAfterBrace(Window desktop, Player terminal, PartyCampaign local)
    {
        Assert.Equal(2, desktop.Room.Generation);
        Assert.Contains(desktop.Room.Lines, line => line.Contains("Щит к щиту · Ива и Лис · потрачено по 1 м."));
        int revision = 2;
        while (local.Battle is { ActiveSeat: int actor })
        {
            await desktop.Until(s => s.Room?.Revision == revision);
            MatchBattle(desktop.Room, local, revision);
            if (actor == desktop.Room.Seat) await desktop.Act("hit:basic:");
            else
            {
                await Align(terminal, desktop.Room);
                await terminal.Pick("Удар → враг");
            }
            Assert.True(local.Play(actor, new PartyDecision.Act(actor, Command.Attack(SkillId.Basic))));
            revision++;
        }
        await desktop.Until(s => s.Room?.Revision == revision);
        await terminal.Until("Победа отряда");
        Assert.Null(desktop.Room.Battle);
        Assert.Equal(1, local.Cleared);
    }
}
