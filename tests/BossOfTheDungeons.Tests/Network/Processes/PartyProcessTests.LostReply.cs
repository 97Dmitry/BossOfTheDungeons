using System.Net;
using System.Net.Sockets;
using System.Threading.Channels;

namespace BossOfTheDungeons.Tests.Network;

public sealed partial class PartyProcessTests
{
    // The interactive clients check the receipt instead of resending blindly.
    // Exercise explicit retransmission with the original id, vote and sequence.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ResendingTheLostBraceVoteOverANewSocketReturnsTheOriginalReceipt(bool throughRelay)
    {
        var folder = Directory.CreateTempSubdirectory("botd-vote-");
        try
        {
            var store = new SaveStore(Path.Combine(folder.FullName, "party.sqlite"));
            var local = BeforeBrace(store);
            string config = Path.Combine(folder.FullName, "relay");
            using var relay = throughRelay ? Relay(config) : null;
            string? address = relay == null ? null : await RelayAddress(relay, config);
            using var owner = new Player("--host", address == null ? "127.0.0.1:0" : "internet", "--save", store.Location);
            if (address != null) await ChooseRelay(owner, address, config);
            var (url, pin) = await Invitation(owner);
            await using var link = new LostReply(url);
            var endpoint = new Uri(link.Invitation);
            var seat = new JoinRequest("Лис", CharacterClassEnum.Warrior);
            var token = TestContext.Current.CancellationToken;
            var updates = Channel.CreateUnbounded<RoomView>();
            async Task<RoomView> AwaitChoice(string prefix)
            {
                using var stop = CancellationTokenSource.CreateLinkedTokenSource(token);
                stop.CancelAfter(TimeSpan.FromSeconds(10));
                while (true)
                {
                    var view = await updates.Reader.ReadAsync(stop.Token);
                    if (view.Choices.Any(c => c.Id.StartsWith(prefix, StringComparison.Ordinal))) return view;
                }
            }

            static GameRequest Choose(RoomView view, string prefix) =>
                new(view.Attempt, view.Generation, view.Revision, Guid.NewGuid(),
                    Assert.Single(view.Choices, c => c.Id.StartsWith(prefix, StringComparison.Ordinal)).Id, Sequence: view.Sequence);

            GameRequest consent;
            await using (var guest = await PartyClient.ConnectAsync(endpoint, pin,
                view => updates.Writer.TryWrite(view), () => updates.Writer.TryComplete(), token))
            {
                Assert.True((await guest.JoinAsync(seat)).Accepted);
                await owner.Pick("Допустить");
                var joined = await AwaitChoice("resume-");
                var resumed = await guest.SendAsync(Choose(joined, "resume-"));
                Assert.True(resumed.Accepted);
                await Align(owner, resumed.State!);
                await owner.Pick("Продолжить поход");
                await owner.Until("Ход · герой");
                await owner.Pick("Щит к щиту");
                var proposal = await AwaitChoice("yes-");
                seat = seat with { Ticket = proposal.Ticket, Seen = proposal.Revision };
                consent = Choose(proposal, "yes-");
                link.Hold();
                var pending = guest.SendAsync(consent);
                await owner.Until("ревизия 2 · экран");
                await link.Disconnect();
                var failure = await Record.ExceptionAsync(() => pending);
                Assert.NotNull(failure);
                Assert.True(PartyClient.ConnectionError(failure), failure.ToString());
            }

            await using (var next = await PartyClient.ConnectAsync(endpoint, pin, _ => { }, () => { }, token))
            {
                var joined = await next.JoinAsync(seat);
                Assert.True(joined.Accepted);
                Assert.Equal(consent.Id, joined.State!.LastRequest);
                Assert.Equal(2, joined.State.LastAppliedAt);
                var duplicate = await next.SendAsync(consent);
                Assert.True(duplicate.Accepted, duplicate.Message);
                Assert.Equal(consent.Id, duplicate.Id);
                Assert.Equal(2, duplicate.AppliedAt);
                Assert.True(local.Play(0, new PartyDecision.Brace(0, 1)));
                Assert.True(local.Play(1, new PartyDecision.Confirm(1, local.Pending!.Number)));
                MatchBattle(duplicate.State!, local, 2);
            }
            await owner.Exit();
            var journal = ReadHost(store).Journal;
            Assert.Equal(2, journal.Revision);
            Assert.Equal(consent.Id, journal.Commits[1].RequestId);
            Assert.Equal(local.History, journal.Restore().History);
            if (relay != null) await relay.Exit();
        }
        finally { folder.Delete(true); }
    }

    // Pass the encrypted bytes through unchanged. Once armed, hold *all* traffic
    // towards the guest, including a push that could beat the confirmation reply.
    // The test observes the commit on the host before dropping both sockets.
    private sealed class LostReply : IAsyncDisposable
    {
        private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
        private readonly CancellationTokenSource _stop = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        private readonly CancellationTokenSource _drop = new();
        private readonly TaskCompletionSource _held = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly Task _worker;
        private volatile bool _holding;

        public string Invitation { get; }

        public LostReply(string invitation)
        {
            var target = new Uri(invitation);
            Assert.Equal("127.0.0.1", target.Host);
            _listener.Start();
            Invitation = new UriBuilder(target) { Port = ((IPEndPoint)_listener.LocalEndpoint).Port }.Uri.AbsoluteUri;
            _worker = Run(target.Port);
        }

        public void Hold() => _holding = true;

        public async Task Disconnect()
        {
            await _held.Task.WaitAsync(TimeSpan.FromSeconds(5), _stop.Token);
            _drop.Cancel();
        }

        private async Task Run(int port)
        {
            await Forward(port, first: true);
            await Forward(port, first: false);
        }

        private async Task Forward(int port, bool first)
        {
            using var guest = await _listener.AcceptTcpClientAsync(_stop.Token);
            using var server = new TcpClient();
            await server.ConnectAsync(IPAddress.Loopback, port, _stop.Token);
            using var connection = CancellationTokenSource.CreateLinkedTokenSource(
                _stop.Token, first ? _drop.Token : CancellationToken.None);
            var upstream = guest.GetStream().CopyToAsync(server.GetStream(), connection.Token);
            var downstream = Return(server.GetStream(), guest.GetStream(), first, connection.Token);
            await Task.WhenAny(upstream, downstream);
            connection.Cancel();
            try { await Task.WhenAll(upstream, downstream); }
            catch (OperationCanceledException) when (connection.IsCancellationRequested) { }
            catch (IOException) when (!first || _drop.IsCancellationRequested || _stop.IsCancellationRequested) { }
        }

        private async Task Return(NetworkStream source, NetworkStream destination, bool first, CancellationToken token)
        {
            var buffer = new byte[16384];
            int count;
            while ((count = await source.ReadAsync(buffer, token)) > 0)
            {
                if (first && _holding)
                {
                    _held.TrySetResult();
                    await Task.Delay(Timeout.Infinite, token);
                }
                await destination.WriteAsync(buffer.AsMemory(0, count), token);
            }
        }

        public async ValueTask DisposeAsync()
        {
            _stop.Cancel();
            try { await _worker; }
            catch (OperationCanceledException) when (_stop.IsCancellationRequested) { }
            finally
            {
                _listener.Dispose();
                _drop.Dispose();
                _stop.Dispose();
            }
        }
    }
}
