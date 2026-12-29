using System.Diagnostics;
using System.Net;
using System.Threading.Channels;
using BossOfTheDungeons.Network;
using BossOfTheDungeons.Persistence;
using Microsoft.AspNetCore.SignalR.Protocol;

namespace BossOfTheDungeons.Tests.Network;

public sealed class PartyConnectionTests(ITestOutputHelper output)
{
    private static readonly PartyMember[] Roster = [
        new("Лис", CharacterClassEnum.Warrior), new("Ива", CharacterClassEnum.Mage),
        new("Ясень", CharacterClassEnum.Shadow), new("Ветер", CharacterClassEnum.Ranger)
    ];

    private sealed class Guest : IAsyncDisposable
    {
        private readonly Channel<RoomView> _incoming = Channel.CreateUnbounded<RoomView>();
        public PartyClient Client { get; private set; } = null!;
        public RoomView? Current { get; private set; }

        public async Task Connect(PartyHost server) =>
            Client = await PartyClient.ConnectAsync(server.Address, server.Fingerprint,
                view => _incoming.Writer.TryWrite(view), () => _incoming.Writer.TryComplete());

        public async Task<RoomView> Read(long sequence)
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(10));
            while (Current == null || Current.Sequence < sequence)
                Current = await _incoming.Reader.ReadAsync(timeout.Token);
            Assert.Equal(sequence, Current.Sequence);
            return Current;
        }

        public ValueTask DisposeAsync() => Client.DisposeAsync();
    }

    private static GameRequest Request(RoomView view, string action) =>
        new(view.Attempt, view.Generation, view.Revision, Guid.NewGuid(), action);

    private static string Option(RoomView view, string prefix) =>
        Assert.Single(view.Choices, choice => choice.Id.StartsWith(prefix, StringComparison.Ordinal)).Id;

    private static JoinRequest Claim(int seat) => new(Roster[seat].Name, Roster[seat].Class);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ThreeWebSocketGuestsResumeAPurchaseAndReproduceTheLocalFirstBattle(bool throughRelay)
    {
        var folder = Directory.CreateTempSubdirectory("botd-loopback-");
        try
        {
            var store = new SaveStore(Path.Combine(folder.FullName, "party.json"));
            using var session = store.OpenSession();
            var room = new PartyRoom(Roster[0], 4, 37, store.ReadNetwork, store.WriteNetwork);
            var token = TestContext.Current.CancellationToken;
            var bind = new IPEndPoint(IPAddress.Loopback, 0);
            string config = Path.Combine(folder.FullName, "relay");
            await using var relay = throughRelay
                ? await RelayServer.StartAsync(bind, new Uri("https://127.0.0.1"), config, token)
                : null;
            await using var server = relay == null ? await PartyHost.Open(bind, token)
                : await PartyHost.OpenInternet(relay.Address, RelayIdentity.ReadToken(Path.Combine(config, "host.key")), token);
            server.Start(room);
            await using var mage = new Guest();
            await using var shadow = new Guest();
            await using var ranger = new Guest();
            Guest[] guests = [mage, shadow, ranger];
            for (int i = 0; i < guests.Length; i++)
            {
                var guest = guests[i];
                await guest.Connect(server);
                var join = await guest.Client.JoinAsync(Claim(i + 1));
                Assert.True(join.Accepted);
                Assert.Null(join.State);
                var owner = room.HostView();
                Assert.False((await guest.Client.SendAsync(Request(owner, "guard"))).Accepted);
                Assert.True(room.Send(PartyRoom.Local, Request(owner, Option(owner, "allow-"))).Accepted);
                var admitted = await guest.Read(room.HostView().Sequence);
                Assert.Equal(i + 1, admitted.Seat);
                Assert.NotNull(admitted.Ticket);
            }
            await using (var outsider = new Guest())
            {
                await outsider.Connect(server);
                foreach (var request in new[] { Claim(1) with { Protocol = 99 }, new JoinRequest("Пятый", CharacterClassEnum.Paladin) })
                {
                    var denied = await outsider.Client.JoinAsync(request);
                    Assert.False(denied.Accepted);
                    Assert.Null(denied.State);
                }
            }

            var sizes = new List<int>();
            var latencies = new List<double>();
            var protocol = new JsonHubProtocol();

            async Task<RoomView[]> Sync(long? started = null)
            {
                var host = room.HostView();
                var updates = await Task.WhenAll(guests.Select(guest => guest.Read(host.Sequence)));
                if (started is long from) latencies.Add(Stopwatch.GetElapsedTime(from).TotalMilliseconds);
                for (int i = 0; i < updates.Length; i++)
                {
                    var update = updates[i];
                    Assert.Equal(i + 1, update.Seat);
                    Assert.Equal(host.Attempt, update.Attempt);
                    Assert.Equal(host.Revision, update.Revision);
                    sizes.Add(protocol.GetMessageBytes(new InvocationMessage("Update", [update])).Length);
                }
                Assert.Distinct(updates.Select(v => v.Ticket));
                return [host, .. updates];
            }

            var views = await Sync();
            async Task Apply(int seat, string action)
            {
                var request = Request(views[seat], action);
                long started = Stopwatch.GetTimestamp();
                var result = seat == 0 ? room.Send(PartyRoom.Local, request)
                    : await guests[seat - 1].Client.SendAsync(request);
                Assert.True(result.Accepted, result.Message);
                Assert.Equal(request.Id, result.Id);
                views = await Sync(started);
            }

            for (int seat = 0; seat < 4; seat++) await Apply(seat, Option(views[seat], "ready-"));
            var local = PartyCampaign.Start(Roster, 37, views[0].Attempt);
            Assert.Equal(0, store.ReadNetwork()!.Revision);
            var paid = Request(views[1], "skill:Cover");
            var ticket = views[1].Ticket;
            Assert.True(local.Play(1, new PartyDecision.Personal(1, new Decision.BuySkill(SkillId.Cover))));
            // Deliberately discard the acknowledgement. Reconnect using only
            // the old ticket and revision before querying the same request.
            _ = await mage.Client.SendAsync(paid);
            await mage.DisposeAsync();
            var paused = await shadow.Read(views[2].Sequence + 2);
            Assert.Empty(paused.Choices);
            Assert.Equal(1, paused.Revision);
            await using var replacement = new Guest();
            await replacement.Connect(server);
            var resumed = await replacement.Client.JoinAsync(Claim(1) with { Ticket = ticket });
            Assert.True(resumed.Accepted);
            Assert.NotEqual(ticket, resumed.State!.Ticket);
            Assert.Equal(paid.Id, resumed.State.LastRequest);
            Assert.Equal(1, resumed.State.LastAppliedAt);
            guests[0] = replacement;
            await using (var stale = new Guest())
            {
                await stale.Connect(server);
                var old = await stale.Client.JoinAsync(Claim(1) with { Ticket = ticket });
                Assert.False(old.Accepted);
                Assert.Null(old.State);
            }
            views = await Sync();
            Assert.Null(views[2].LastRequest);
            var retry = await replacement.Client.SendAsync(paid);
            Assert.True(retry.Accepted);
            Assert.Equal(1, retry.AppliedAt);
            Assert.Equal(1, store.ReadNetwork()!.Revision);
            for (int seat = 0; seat < 4; seat++) await Apply(seat, Option(views[seat], "resume-"));

            Assert.True(local.Play(0, new PartyDecision.Propose(0, new Decision.Enter(Route.Treasury))));
            await Apply(0, "enter:treasury");
            for (int seat = 0; seat < 4; seat++)
            {
                Assert.True(local.Play(seat, new PartyDecision.Confirm(seat, local.Pending!.Number)));
                await Apply(seat, Option(views[seat], "yes-"));
                Assert.Equal(seat == 3 ? 2 : 1, views[0].Revision);
            }

            bool previewed = false;
            while (local.Battle is { ActiveSeat: int seat } battle)
            {
                var attack = views[seat].Choices.First(choice => choice.Id.StartsWith("hit:basic:", StringComparison.Ordinal));
                int target = int.Parse(attack.Id.AsSpan("hit:basic:".Length));
                if (!previewed && seat > 0)
                {
                    await Task.Delay(TimeSpan.FromMilliseconds(20), TestContext.Current.CancellationToken);
                    var forecast = await guests[seat - 1].Client.SendAsync(Request(views[seat], attack.Id) with { Preview = true });
                    Assert.True(forecast.Accepted);
                    Assert.NotEmpty(forecast.Preview!);
                    Assert.Equal(views[seat].Sequence, room.HostView().Sequence);
                    Assert.False(room.Send(PartyRoom.Local, Request(views[0], attack.Id)).Accepted);
                    previewed = true;
                }
                Assert.True(local.Play(seat, new PartyDecision.Act(seat, Command.Attack(SkillId.Basic, target))));
                await Apply(seat, attack.Id);
                var replay = store.ReadForReview()!.Party!;
                var restored = replay.Battle ?? replay.LastBattle!;
                Assert.Equal(local.History, replay.History);
                Assert.Equal(battle.Time, restored.Time);
                Assert.Equal(battle.ActiveSeat, restored.ActiveSeat);
                Assert.Equal(battle.Events, restored.Events);
                Assert.Equal(battle.Enemies.Select(e => e.Health), restored.Enemies.Select(e => e.Health));
                Assert.Equal(battle.Members.Select(m => m.Life), restored.Members.Select(m => m.Life));
            }
            Assert.True(previewed);
            Assert.True(local.LastBattle!.Won);
            var final = store.ReadNetwork()!.Restore();
            Assert.Equal(local.Cleared, final.Cleared);
            Assert.Equal(local.Heroes.Select(h => h.Gold), final.Heroes.Select(h => h.Gold));
            Assert.InRange(sizes.Max(), 1, 128 * 1024);
            latencies.Sort();
            output.WriteLine($"Updates {sizes.Count}, max {sizes.Max()} bytes, {latencies.Count} commands, " +
                $"median {latencies[latencies.Count / 2]:F2} ms, max {latencies[^1]:F2} ms, revision {views[0].Revision}");
        }
        finally { folder.Delete(true); }
    }
}
