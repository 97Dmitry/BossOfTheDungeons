using BossOfTheDungeons.Desktop.Network;

namespace BossOfTheDungeons.Tests.Network;

// Drive the same pages and commands as the MonoGame window. The other player
// is an independent terminal process, including its own SQLite lease and TLS.
public sealed partial class PartyProcessTests
{
    private sealed class Window(NetworkSession game) : IDisposable
    {
        public void Dispose() => game.Dispose();
        public RoomView Room => Assert.IsType<RoomView>(game.Room);

        public async Task Until(Func<NetworkSession, bool> condition)
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(40));
            while (true)
            {
                game.Poll();
                if (condition(game)) return;
                Assert.False(game.Exiting, "Desktop unexpectedly closed.");
                if (game.Choices is [{ Name: "Вернуться" }]) Assert.Fail(game.Choices[0].Detail);
                try { await Task.Delay(10, timeout.Token); }
                catch (OperationCanceledException)
                {
                    Assert.Fail($"Desktop · {game.Title} · {game.Prompt} · {game.Notice} · {game.Choices[game.Selected].Name}");
                }
            }
        }

        public async Task Submit(string label, string value)
        {
            await Until(s => !s.Busy && s.Prompt == label);
            game.Submit(value);
        }

        public async Task Pick(string label)
        {
            await Until(s => !s.Busy && s.Prompt == null && s.Choices.Any(c => c.Name == label));
            game.Select(game.Choices.ToList().FindIndex(c => c.Name == label));
            game.Confirm();
        }

        private async Task<int> Choose(string key)
        {
            await Until(s => !s.Busy && s.Room?.Choices.Any(c => c.Id.StartsWith(key, StringComparison.Ordinal)) == true);
            int i = Array.FindIndex(Room.Choices, c => c.Id.StartsWith(key, StringComparison.Ordinal));
            game.Select(i);
            Assert.Equal(Room.Choices[i].Id, game.ActionId);
            return i;
        }

        public async Task<(long, int)> ShowPreview(string key)
        {
            int index = await Choose(key);
            long previous = Room.Sequence;
            var scene = Room;
            game.Preview();
            await Until(s => !s.Busy && s.Title == "Прогноз");
            Assert.Same(scene, game.FeedbackRoom);
            Assert.Null(game.Room);
            Assert.NotEmpty(game.Lines);
            return (previous, index);
        }

        public async Task Act(string key, bool preview = false)
        {
            if (preview)
            {
                var (previous, i) = await ShowPreview(key);
                game.Back();
                await Until(s => !s.Busy && s.Room?.Sequence == previous);
                Assert.Equal(i, game.Selected);
            }
            else await Choose(key);
            game.Confirm();
            game.Confirm(); // A second frame of held input must not send a second command.
        }

        public async Task<(string Address, string Pin)> Invitation()
        {
            await Until(s => !s.Busy && s.Room != null && s.Choices.Any(c => c.Name == "Приглашение"));
            string Copy(string label)
            {
                game.Select(game.Choices.ToList().FindIndex(c => c.Name == label));
                return Assert.IsType<string>(game.ClipboardText);
            }
            return (Copy("Приглашение"), Copy("Отпечаток SHA-256"));
        }
    }

    [Fact]
    public async Task TerminalHostAndDesktopGuestWinThroughRelayAndContinueAtTheNextFloorAfterHandoff()
    {
        var folder = Directory.CreateTempSubdirectory("botd-desktop-relay-");
        try
        {
            var before = new SaveStore(Path.Combine(folder.FullName, "before.sqlite"));
            var after = new SaveStore(Path.Combine(folder.FullName, "after.sqlite"));
            string config = Path.Combine(folder.FullName, "relay");
            using var relay = Relay(config);
            string address = await RelayAddress(relay, config);
            using var owner = new Player("--host", "internet", "--save", before.Location, "--seed", "37");
            await owner.Write("Ива");
            await owner.Write("1");
            await ChooseRelay(owner, address, config);
            var (url, pin) = await RoomInvitation(owner, address);
            var local = PartyCampaign.Start([new("Ива", CharacterClassEnum.Warrior), new("Лис", CharacterClassEnum.Mage)], 37);
            using (var desktop = new Window(new NetworkSession()))
            {
                await desktop.Pick("Присоединиться");
                await desktop.Submit("Приглашение", url);
                await desktop.Submit("Отпечаток SHA-256", pin);
                await desktop.Submit("Имя героя", "Лис");
                await desktop.Pick("Маг");
                await desktop.Until(s => s.Title == "Допуск в отряд" && s.Choices[0].Detail.Contains("Сверьте с хостом код"));
                await owner.Pick("Допустить");
                await owner.Pick("Подтвердить состав");
                await desktop.Until(s => s.Lines.Any(line => line.Contains("Ива") && line.Contains("готов")));
                await desktop.Act("ready-");
                await desktop.Act("section-shop");
                await desktop.ShowPreview("skill:");
                // A vote must dismiss the stale preview before the guest presses a key.
                await owner.Pick("Тихий ход");
                await desktop.Until(s => s.Room?.Choices.Any(c => c.Id.StartsWith("yes-")) == true);
                long vote = desktop.Room.Sequence;
                await owner.Pick("Подтвердить предложение");
                await desktop.Until(s => s.Room?.Sequence > vote);
                await desktop.Act("yes-");
                Assert.True(local.Play(0, new PartyDecision.Propose(0, new Decision.Enter(Route.Shelter))));
                Assert.True(local.Play(0, new PartyDecision.Confirm(0, 1)));
                Assert.True(local.Play(1, new PartyDecision.Confirm(1, 1)));

                bool preview = true;
                while (local.Battle is { ActiveSeat: int actor } fight)
                {
                    await desktop.Until(s => s.Room?.Revision == Revision(local));
                    await owner.Until($"ревизия {Revision(local)} · экран");
                    var scene = Assert.IsType<RoomBattle>(desktop.Room.Battle);
                    Assert.True(scene.ValidFor(1));
                    Assert.Equal(actor, scene.ActiveSeat);
                    Assert.Equal(fight.Members.Select(m => m.Life), scene.Heroes.Select(h => h.Life));
                    Assert.Equal(fight.Enemies.Select(m => m.Health), scene.Enemies.Select(h => h.Health));
                    Assert.Equal(fight.Events.TakeLast(48).Select(e => e.Event.Kind), scene.Events.Select(e => e.Kind));
                    if (actor == 1)
                    {
                        await desktop.Act("hit:basic:", preview);
                        preview = false;
                    }
                    else await owner.Pick("Удар → враг");
                    Assert.True(local.Play(actor, new PartyDecision.Act(actor, Command.Attack(SkillId.Basic))));
                }
                Assert.False(preview);
                Assert.Equal(1, local.Cleared);
                await desktop.Until(s => s.Room?.Revision == Revision(local));
                Assert.Null(desktop.Room.Battle);
                var ending = Assert.IsType<RoomBattle>(desktop.Room.FinalBattle);
                Assert.Contains(ending.Events, e => e.Kind == EventKind.Death);
                Assert.Equal(local.LastBattle!.Enemies.Select(e => e.Health), ending.Enemies.Select(e => e.Health));
                await owner.Until("Победа отряда");
                await owner.OfferHandoff();
                await desktop.Act("receive-");
                await desktop.Pick("Принять");
                await desktop.Submit("Новый файл отряда", after.Location);
                await desktop.Pick("127.0.0.1");
                await owner.Until("Новый хост подтвердил");
                await owner.WaitForExit();
                var (newUrl, newPin) = await desktop.Invitation();
                Assert.NotEqual(pin, newPin);
                Assert.Equal(2, desktop.Room.Generation);
                var old = VerifyFight(before, local);
                Assert.Equal(HostStatus.Transferred, old.Status);

                using var former = new Player("--adr", newUrl);
                await former.Write(newPin);
                await former.Write("Ива");
                await former.Write("1");
                await desktop.Act("allow-");
                await former.Until("место 1");
                await desktop.Act("resume-");
                await former.Until("готов продолжить");
                await former.Pick("Продолжить поход");
                await former.Pick("Тихий ход");
                await desktop.Until(s => s.Room?.Choices.Any(c => c.Id.StartsWith("yes-")) == true);
                long second = desktop.Room.Sequence;
                await former.Pick("Подтвердить предложение");
                await desktop.Until(s => s.Room?.Sequence > second);
                await desktop.Act("yes-");
                await former.Until("Ход · герой");
                await desktop.Until(s => s.Room?.Battle?.Depth == 2);
                await former.Exit();
                await desktop.Until(s => s.Room?.Battle?.Heroes[0].Online == false);
            }
            var (journal, record) = ReadHost(after);
            Assert.Equal(2, journal.Generation);
            Assert.Equal(HostStatus.Active, journal.Status);
            Assert.Equal(Revision(local) + 1, journal.Revision);
            Assert.Equal(2, journal.Restore().DisplayDepth);
            Assert.False(record.Transferred);
            Assert.True(ReadHost(before).Attempt.Transferred);
            using var restart = new Window(new NetworkSession(host: "127.0.0.1:0", path: after.Location));
            await restart.Until(s => s.Room?.Battle?.Depth == 2);
            Assert.Equal(journal.AttemptId, restart.Room.Attempt);
            Assert.Equal(journal.Revision, restart.Room.Revision);
            await relay.Exit();
        }
        finally { folder.Delete(true); }
    }

    [Fact]
    public async Task DesktopHostConfirmsBeforeHandingThePartyBackToATerminal()
    {
        var folder = Directory.CreateTempSubdirectory("botd-desktop-handoff-");
        try
        {
            var before = new SaveStore(Path.Combine(folder.FullName, "before.sqlite"));
            var after = new SaveStore(Path.Combine(folder.FullName, "after.sqlite"));
            using (var desktop = new Window(new NetworkSession(37)))
            {
                await desktop.Pick("Создать или продолжить");
                await desktop.Pick("127.0.0.1");
                await desktop.Submit("Файл отряда", before.Location);
                await desktop.Pick("2 героя");
                await desktop.Submit("Имя героя", "Ива");
                await desktop.Pick("Воин");
                var (url, pin) = await desktop.Invitation();
                Assert.False(Path.Exists(before.Location));
                using var guest = new Player("--adr", url);
                await guest.Write(pin);
                await guest.Write("Лис");
                await guest.Write("3");
                await guest.Until("Сверьте с хостом код");
                await desktop.Act("allow-");
                await desktop.Act("ready-");
                await guest.Until("Ива · Воин · готов");
                await guest.Pick("Подтвердить состав");
                await desktop.Act("section-shop");
                await desktop.Act("skill:Cover", preview: true);
                await desktop.Until(s => s.Room?.Revision == 1);
                await guest.Until("ревизия 1 · экран");
                await desktop.Act("section-names");
                await desktop.Until(s => s.Room?.Story is { Voting: false });
                Assert.Equal(StoryChapter.Gates, desktop.Room.Story!.Chapter);
                Assert.Contains("Анна прибьёт её к воротам", desktop.Room.Story.Consequence("name:Gates:Give"));
                await desktop.Act("name:Gates:Give", preview: true);
                await desktop.Until(s => s.Room?.Story is { Voting: true });
                long ballot = desktop.Room.Sequence;
                await guest.Until(GateStory.Label(new(StoryChapter.Gates, StoryChoice.Give)));
                await guest.Pick("Подтвердить предложение");
                await desktop.Until(s => s.Room?.Sequence > ballot);
                await desktop.Act("yes-");
                await desktop.Until(s => s.Room?.Revision == 2);
                await guest.Until("ревизия 2 · экран");
                await desktop.Act("handoff:");
                await desktop.Pick("Отмена");
                await desktop.Act("handoff:");
                await desktop.Until(s => s.Title == "Передать хост?");
                await desktop.Pick("Передать хост · Лис");
                await guest.Pick("Принять хост");
                await guest.Write("да");
                await guest.Write(after.Location);
                await guest.Write("1");
                await guest.Write("127.0.0.1:0");
                await guest.Until("Хост принят · поколение 2");
                await desktop.Until(s => s.Title == "Комната закрыта");
                await guest.Exit();
            }
            var (previous, oldEntry) = ReadHost(before);
            var (current, newEntry) = ReadHost(after);
            Assert.True(oldEntry.Transferred);
            Assert.False(newEntry.Transferred);
            Assert.Equal(HostStatus.Transferred, previous.Status);
            Assert.Equal(HostStatus.Active, current.Status);
            Assert.Equal(previous.Transfer, current.Transfer);
            Assert.Equal(previous.AttemptId, current.AttemptId);
            Assert.Equal(2, current.Generation);
            Assert.Equal(1, current.HostSeat);
            Assert.Equal(2, current.Revision);
            Assert.Equal("skill:Cover", current.Commits[0].ActionId);
            Assert.Equal(StoryChoice.Give, current.Restore().Names.Gates);
            Assert.Equal(StoryChoice.Give, Assert.Single(oldEntry.Story).Choice);
            Assert.Equal(oldEntry.Names, newEntry.Names);
        }
        finally { folder.Delete(true); }
    }
}
