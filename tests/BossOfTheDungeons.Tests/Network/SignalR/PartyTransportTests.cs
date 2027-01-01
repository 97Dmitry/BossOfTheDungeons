using System.Collections.Concurrent;
using System.Net;
using System.Net.WebSockets;
using System.Threading.Channels;
using BossOfTheDungeons.Application.Workshop;

namespace BossOfTheDungeons.Tests.Network;

public sealed class PartyTransportTests
{
    private sealed class Endpoint : IPartyEndpoint
    {
        public event Action<string, RoomView>? Updated;
        public ConcurrentDictionary<string, string> Names { get; } = new();
        public Channel<string> Left { get; } = Channel.CreateUnbounded<string>();
        public Channel<GameRequest> Requests { get; } = Channel.CreateUnbounded<GameRequest>();

        public Reply Join(string connection, JoinRequest request)
        {
            Names.TryAdd(connection, request.Name);
            return new(true, request.Name);
        }

        public Reply Send(string connection, GameRequest request)
        {
            Requests.Writer.TryWrite(request);
            return new(true, Names[connection], Id: request.Id);
        }

        public void Notify(string connection, RoomView view) => Updated?.Invoke(connection, view);
        public void Leave(string connection) => Left.Writer.TryWrite(connection);
    }

    private static Task<T> Read<T>(Channel<T> channel) => channel.Reader
        .ReadAsync(TestContext.Current.CancellationToken).AsTask()
        .WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

    [Fact]
    public async Task GuestRejectsPushedStateForAnotherPackBeforeItCanOfferCommands()
    {
        var endpoint = new Endpoint();
        await using var server = await PartyServer.StartAsync(endpoint, IPAddress.Loopback, 0);
        var updates = Channel.CreateUnbounded<RoomView>();
        await using var client = await PartyClient.ConnectAsync(server.Address, server.Fingerprint,
            v => updates.Writer.TryWrite(v), () => { }, TestContext.Current.CancellationToken);
        var local = new ModStamp("fork", WorkshopCatalog.Schema, new string('a', 64));
        var join = await client.JoinAsync(new("Лис", CharacterClassEnum.Warrior, Mod: local));
        Assert.True(join.Accepted);
        var key = Assert.Single(endpoint.Names).Key;
        var remote = local with { Checksum = new string('b', 64) };
        endpoint.Notify(key, new(Guid.NewGuid(), 1, 0, 1, 1, ["Сбор отряда"], [new("ready", "Начать")], Mod: remote));
        var refused = await Read(updates);
        Assert.Equal(-1, refused.Seat);
        Assert.Empty(refused.Choices);
        Assert.Contains(local.Checksum, Assert.Single(refused.Lines));
        Assert.Contains(remote.Checksum, Assert.Single(refused.Lines));
        Assert.False(endpoint.Requests.Reader.TryRead(out _));
    }

    [Fact]
    public async Task KestrelRoutesNotificationsAndRepliesOnlyToTheBoundWebSocket()
    {
        var endpoint = new Endpoint();
        await using var server = await PartyServer.StartAsync(endpoint, IPAddress.Loopback, 0);
        Assert.True(server.Address.Port > 0);
        Assert.True(PartyClient.IsValidAddress(server.Address));
        Assert.Equal(64, server.Fingerprint.Length);
        var first = Channel.CreateUnbounded<RoomView>();
        var second = Channel.CreateUnbounded<RoomView>();
        await using var client = await PartyClient.ConnectAsync(server.Address, server.Fingerprint,
            view => first.Writer.TryWrite(view), () => { }, TestContext.Current.CancellationToken);
        var reply = await client.JoinAsync(new("Лис", CharacterClassEnum.Rogue));
        Assert.True(reply.Accepted);
        Assert.Equal("Лис", reply.Message);
        var key = Assert.Single(endpoint.Names).Key;
        string otherKey;
        await using (var other = await PartyClient.ConnectAsync(server.Address, server.Fingerprint,
            view => second.Writer.TryWrite(view), () => { }, TestContext.Current.CancellationToken))
        {
            Assert.True((await other.JoinAsync(new("Ива", CharacterClassEnum.Mage))).Accepted);
            otherKey = Assert.Single(endpoint.Names, pair => pair.Value == "Ива").Key;
            Assert.NotEqual(key, otherKey);
            var view = new RoomView(Guid.NewGuid(), 1, 0, 1, 1, ["Личный запас"], [new("guard", "Защита")]);
            endpoint.Notify(key, view);
            endpoint.Notify(otherKey, view with { Seat = 2, Lines = ["Маг"] });
            var firstUpdate = await Read(first);
            Assert.Equal(1, firstUpdate.Seat);
            Assert.Equal("Защита", Assert.Single(firstUpdate.Choices).Label);
            Assert.Equal("Маг", Assert.Single((await Read(second)).Lines));
            var request = view.Request("guard");
            var result = await other.SendAsync(request);
            Assert.Equal(request, await Read(endpoint.Requests));
            Assert.Equal(request.Id, result.Id);
            Assert.Equal("Ива", result.Message);
            Assert.Equal("Лис", (await client.SendAsync(request)).Message);
        }
        Assert.Equal(otherKey, await Read(endpoint.Left));
    }

    [Fact]
    public async Task ClosingTheTunnelAndGuestWithAPendingUpdateReleasesEachConnectionExactlyOnce()
    {
        var folder = Directory.CreateTempSubdirectory("botd-stop-");
        try
        {
            var token = TestContext.Current.CancellationToken;
            var config = Path.Combine(folder.FullName, "private");
            await using var relay = await RelayServer.StartAsync(new(IPAddress.Loopback, 0), new("https://127.0.0.1"), config, token);
            string key = RelayIdentity.ReadToken(Path.Combine(config, "host.key"));
            for (int i = 0; i < 4; i++)
            {
                var endpoint = new Endpoint();
                await using var server = await PartyServer.StartAsync(endpoint, IPAddress.Loopback, 0);
                await using var tunnel = await RelayTunnel.OpenAsync(server.Address, relay.Address, key, token);
                await using var guest = await PartyClient.ConnectAsync(tunnel.Address, server.Fingerprint, _ => { }, () => { }, token);
                Assert.True((await guest.JoinAsync(new("Ива", CharacterClassEnum.Mage))).Accepted);
                var connection = Assert.Single(endpoint.Names).Key;
                var attempt = Guid.NewGuid();
                for (int j = 1; j <= 32; j++)
                    endpoint.Notify(connection, new(attempt, 1, 0, j, 1, ["Конец сеанса"], []));
                await Task.WhenAll(tunnel.DisposeAsync().AsTask(), guest.DisposeAsync().AsTask(),
                    tunnel.DisposeAsync().AsTask(), server.DisposeAsync().AsTask(), server.DisposeAsync().AsTask())
                    .WaitAsync(TimeSpan.FromSeconds(8), token);
                Assert.True(tunnel.Completion.IsCompletedSuccessfully);
                Assert.Equal(connection, await Read(endpoint.Left));
                Assert.False(endpoint.Left.Reader.TryRead(out _));
            }
        }
        finally { folder.Delete(true); }
    }

    [Fact]
    public async Task ANewCertificateRequiresAnExplicitlyUpdatedPin()
    {
        var endpoint = new Endpoint();
        string oldPin;
        int port;
        await using (var first = await PartyServer.StartAsync(endpoint, IPAddress.Loopback, 0))
        {
            oldPin = first.Fingerprint;
            port = first.Address.Port;
        }
        await using var server = await PartyServer.StartAsync(endpoint, IPAddress.Loopback, port);
        Assert.NotEqual(oldPin, server.Fingerprint);
        await Assert.ThrowsAnyAsync<WebSocketException>(() =>
            PartyClient.ConnectAsync(server.Address, oldPin, _ => { }, () => { }, TestContext.Current.CancellationToken));
        Assert.Empty(endpoint.Names);
        Assert.False(endpoint.Left.Reader.TryRead(out _));
        await using var connected = await PartyClient.ConnectAsync(server.Address, server.Fingerprint,
            _ => { }, () => { }, TestContext.Current.CancellationToken);
        Assert.True((await connected.JoinAsync(new("Лис", CharacterClassEnum.Mage))).Accepted);
    }

    [Fact]
    public async Task AnOversizeCommandIsDroppedBeforeTheGameSeesIt()
    {
        var endpoint = new Endpoint();
        await using var server = await PartyServer.StartAsync(endpoint, IPAddress.Loopback, 0);
        var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var client = await PartyClient.ConnectAsync(server.Address, server.Fingerprint, _ => { },
            () => closed.TrySetResult(), TestContext.Current.CancellationToken);
        Assert.True((await client.JoinAsync(new("Лис", CharacterClassEnum.Rogue))).Accepted);
        var request = new GameRequest(Guid.NewGuid(), 1, 0, Guid.NewGuid(), new string('x', 5000), Sequence: 1);
        Assert.NotNull(await Record.ExceptionAsync(() => client.SendAsync(request)));
        await closed.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        Assert.Equal(Assert.Single(endpoint.Names).Key, await Read(endpoint.Left));
        Assert.False(endpoint.Requests.Reader.TryRead(out _));
    }

    [Fact]
    public async Task AnOversizeViewClosesOnlyTheAffectedConnectionWithoutSendingPartialData()
    {
        var endpoint = new Endpoint();
        await using var server = await PartyServer.StartAsync(endpoint, IPAddress.Loopback, 0);
        var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var updates = Channel.CreateUnbounded<RoomView>();
        await using var client = await PartyClient.ConnectAsync(server.Address, server.Fingerprint,
            view => updates.Writer.TryWrite(view), () => closed.TrySetResult(), TestContext.Current.CancellationToken);
        Assert.True((await client.JoinAsync(new("Лис", CharacterClassEnum.Rogue))).Accepted);
        string key = Assert.Single(endpoint.Names).Key;
        await using var other = await PartyClient.ConnectAsync(server.Address, server.Fingerprint, _ => { }, () => { }, TestContext.Current.CancellationToken);
        Assert.True((await other.JoinAsync(new("Ива", CharacterClassEnum.Mage))).Accepted);
        endpoint.Notify(key, new(Guid.NewGuid(), 1, 0, 1, 1, [new string('x', 129 * 1024)], []));
        await closed.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        Assert.Equal(key, await Read(endpoint.Left));
        Assert.False(updates.Reader.TryRead(out _));
        Assert.True((await other.SendAsync(new(Guid.NewGuid(), 1, 0, Guid.NewGuid(), "guard", Sequence: 1))).Accepted);
    }

    [Fact]
    public async Task ReachabilityRequiresTheExpectedHostAndNeverAdmitsAProbe()
    {
        var endpoint = new Endpoint();
        var token = TestContext.Current.CancellationToken;
        await using var server = await PartyServer.StartAsync(endpoint, IPAddress.Loopback, 0);
        await using var guest = await PartyClient.ConnectAsync(server.Address, server.Fingerprint, _ => { }, () => { }, token);
        await guest.ProbeAsync(server.Identity, token);
        await Assert.ThrowsAsync<IOException>(() => guest.ProbeAsync(Guid.NewGuid(), token));
        Assert.Empty(endpoint.Names);
        Assert.False(endpoint.Requests.Reader.TryRead(out _));
    }

    [Theory]
    [InlineData("http://127.0.0.1:800/", false)]
    [InlineData("https://127.0.0.1:800/../", false)]
    [InlineData("https://127.0.0.1:800/?key=1", false)]
    [InlineData("https://127.0.0.1:800/#test", false)]
    [InlineData("https://127.0.0.1:800/\r\n", false)]
    [InlineData("https://username@127.0.0.1:800", false)]
    [InlineData("https://@127.0.0.1:800", false)]
    [InlineData("https://0.0.0.0", false)]
    [InlineData("https://[::]:800", false)]
    [InlineData("https://example.com", false)]
    [InlineData("https://203.0.113.1", false)]
    [InlineData("https://127.0.0.1:0", false)]
    [InlineData("https://127.0.0.1:443/", true)]
    [InlineData("https://127.0.0.1:6140", true)]
    [InlineData("https://[::1]:6140/", true)]
    [InlineData("https://192.168.10.1:9900/", true)]
    [InlineData("https://100.64.10.1:9900/", true)]
    public void TheLocalInvitationIsAnExactHttpsOrigin(string url, bool accepted) =>
        Assert.Equal(accepted, PartyClient.IsValidAddress(new Uri(url)));
}
