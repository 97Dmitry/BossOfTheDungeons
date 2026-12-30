using System.Diagnostics.Metrics;
using System.Net;
using System.Net.WebSockets;
using System.Text.Json;

namespace BossOfTheDungeons.Tests.Network;

public sealed class RelayOperationsTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("botd-ops-");
    private string Config => Path.Combine(_root.FullName, "private");
    private static CancellationToken Token => TestContext.Current.CancellationToken;
    private static IPEndPoint Local => new(IPAddress.Loopback, 0);
    private static Uri Origin => new("https://127.0.0.1");
    public void Dispose() => _root.Delete(recursive: true);

    [Fact]
    public void RejectionMetricsUseOnlyFixedReasonTags()
    {
        using var counters = new RelayCounters();
        counters.Export(() => counters.Snapshot(0, 0, 0));
        counters.Reject(401);
        counters.Reject(429);
        using var listener = new MeterListener();
        listener.InstrumentPublished = (instrument, receiver) =>
        {
            if (instrument.Meter.Name == "BossOfTheDungeons.Relay" && instrument.Name == "botd.relay.rejections")
                receiver.EnableMeasurementEvents(instrument);
        };
        var readings = new List<(long Value, string Reason)>();
        listener.SetMeasurementEventCallback<long>((_, value, tags, _) =>
        {
            var tag = Assert.Single(tags.ToArray());
            Assert.Equal("reason", tag.Key);
            readings.Add((value, Assert.IsType<string>(tag.Value)));
        });
        listener.Start();
        listener.RecordObservableInstruments();
        Assert.Contains((1, "authorization"), readings);
        Assert.Contains((1, "capacity"), readings);
        Assert.All(readings, r => Assert.True(r.Reason is "authorization" or "protocol" or "unavailable" or "capacity"));
    }

    [Fact]
    public async Task StatusIsLocalAndOnDemandAndNeverCreatesAnIdentity()
    {
        using var output = new StringWriter();
        using var errors = new StringWriter();
        Assert.Equal(1, await RelayCommand.StatusAsync(Config, true, output, errors));
        Assert.False(Directory.Exists(Config));
        Assert.Empty(output.ToString());
        Assert.DoesNotContain(_root.FullName, errors.ToString());
        Assert.Equal(2, await RelayCommand.RunAsync(["--status", "--config", Config, "--public"]));
    }

    [Fact]
    public async Task LiveReportTracksLoadWithoutDisclosingAddressesKeysOrIdentifiers()
    {
        await using var relay = await RelayServer.StartAsync(Local, Origin, Config, Token);
        await using var monitor = new RelayMonitor(Config, relay);
        using var transport = new HttpMessageInvoker(RelayWire.Pinned(relay.Address.Fingerprint));
        var key = RelayIdentity.ReadToken(Path.Combine(Config, "host.key"));
        Task<ClientWebSocket> Connect(string path, string? auth = null) =>
            RelayWire.ConnectAsync(transport, relay.Address, path, auth, Token);
        await Assert.ThrowsAsync<WebSocketException>(() => Connect(RelayWire.Host));
        using var control = await Connect(RelayWire.Host, key);
        var room = await RelayWire.ReadIdAsync(control, Token);
        using var guest = await Connect(RelayWire.Join + room);
        var link = await RelayWire.ReadIdAsync(control, Token);
        var waiting = await RelayMonitor.ReadAsync(Config, Token);
        Assert.True(waiting.Ready);
        Assert.Equal(1, waiting.Traffic.Pending);
        Assert.Equal(0, waiting.Traffic.Active);
        Assert.Equal(1, waiting.Traffic.Unauthorized);
        using var host = await Connect(RelayWire.Link + room + "/" + link, key);
        using var sending = WebSocketStream.Create(host, WebSocketMessageType.Binary, ownsWebSocket: false);
        using var receiving = WebSocketStream.Create(guest, WebSocketMessageType.Binary, ownsWebSocket: false);
        byte[] message = "private guest data"u8.ToArray();
        await sending.WriteAsync(message, Token);
        var received = new byte[message.Length];
        await receiving.ReadExactlyAsync(received, Token);
        Assert.Equal(message, received);
        // The socket reader can finish before the writer's continuation has
        // recorded the completed send. Wait for the same event on the broker.
        using var delivered = CancellationTokenSource.CreateLinkedTokenSource(Token);
        delivered.CancelAfter(TimeSpan.FromSeconds(5));
        while (relay.Status.Traffic.Bytes == 0) await Task.Delay(10, delivered.Token);
        using var metrics = new StringWriter();
        using var output = new StringWriter();
        using var errors = new StringWriter();
        Assert.Equal(0, await RelayCommand.ReportAsync(Config, RelayHost.PrometheusReport.Write, metrics, errors));
        var textMetrics = metrics.ToString();
        Assert.Contains("botd_relay_ready 1\n", textMetrics);
        Assert.Contains("botd_relay_active_pairs 1\n", textMetrics);
        Assert.Contains($"botd_relay_forwarded_bytes_total {message.Length}\n", textMetrics);
        Assert.Contains("botd_relay_unauthorized_requests_total 1\n", textMetrics);
        Assert.DoesNotContain(key, textMetrics);
        Assert.DoesNotContain(room, textMetrics);
        Assert.DoesNotContain(link, textMetrics);
        Assert.Equal(0, await RelayCommand.StatusAsync(Config, true, output, errors));
        Assert.Empty(errors.ToString());
        string json = output.ToString();
        var report = JsonSerializer.Deserialize<RelayStatus>(json)!;
        Assert.Equal(relay.ExpiresUtc, report.ExpiresUtc);
        Assert.Equal(1, report.Traffic.Rooms);
        Assert.Equal(0, report.Traffic.Pending);
        Assert.Equal(1, report.Traffic.Active);
        Assert.Equal(1, report.Traffic.Paired);
        Assert.Equal(message.Length, report.Traffic.Bytes);
        foreach (var value in new[] { key, room, link, Config, "127.0.0.1", "private guest data", relay.Address.Fingerprint })
            Assert.DoesNotContain(value, json);
        using var text = new StringWriter();
        Assert.Equal(0, await RelayCommand.StatusAsync(Config, false, text, errors));
        Assert.Contains("Активных пар 1", text.ToString());
        Assert.DoesNotContain(key, text.ToString());
    }

    [Fact]
    public async Task ConcurrentShutdownDrainsActiveAndWaitingSocketsAndReleasesOperatorIpc()
    {
        await using var relay = await RelayServer.StartAsync(Local, Origin, Config, Token);
        using var transport = new HttpMessageInvoker(RelayWire.Pinned(relay.Address.Fingerprint));
        var key = RelayIdentity.ReadToken(Path.Combine(Config, "host.key"));
        await using (var monitor = new RelayMonitor(Config, relay))
        {
            using var control = await RelayWire.ConnectAsync(transport, relay.Address, RelayWire.Host, key, Token);
            var room = await RelayWire.ReadIdAsync(control, Token);
            using var guest = await RelayWire.ConnectAsync(transport, relay.Address, RelayWire.Join + room, null, Token);
            string link = await RelayWire.ReadIdAsync(control, Token);
            using var host = await RelayWire.ConnectAsync(transport, relay.Address, RelayWire.Link + room + "/" + link, key, Token);
            using var waiting = await RelayWire.ConnectAsync(transport, relay.Address, RelayWire.Join + room, null, Token);
            await RelayWire.ReadIdAsync(control, Token);
            await Task.WhenAll(relay.DisposeAsync().AsTask(), relay.DisposeAsync().AsTask())
                .WaitAsync(TimeSpan.FromSeconds(8), Token);
            var stopped = await RelayMonitor.ReadAsync(Config, Token);
            Assert.False(stopped.Ready);
            Assert.Equal(0, stopped.Traffic.Rooms);
            Assert.Equal(0, stopped.Traffic.Pending);
            Assert.Equal(0, stopped.Traffic.Active);
        }
        await using var replacement = await RelayServer.StartAsync(Local, Origin, Config, Token);
        await using var reopened = new RelayMonitor(Config, replacement);
        var next = await RelayMonitor.ReadAsync(Config, Token);
        Assert.True(next.Ready);
        Assert.Equal(0, next.Traffic.Paired);
    }

    [Fact]
    public async Task PrivateStatusChannelAlsoSupportsLongMultibytePaths()
    {
        string directory = Path.Combine(_root.FullName, new string('я', 56));
        await using var relay = await RelayServer.StartAsync(Local, Origin, directory, Token);
        await using var monitor = new RelayMonitor(directory, relay);
        Assert.Equal(relay.Status, await RelayMonitor.ReadAsync(directory, Token));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AbortedWebSocketIsAConnectionFailureInEitherDirection(bool writing)
    {
        using var socket = WebSocket.CreateFromStream(new MemoryStream(), false, null, Timeout.InfiniteTimeSpan);
        using var remote = WebSocketStream.Create(socket, WebSocketMessageType.Binary);
        using var local = new MemoryStream([1]);
        // Both pumps start synchronously. Choose which operation observes the abort first.
        socket.Abort();
        var bridge = writing ? RelayWire.BridgeAsync(local, remote, Token) : RelayWire.BridgeAsync(remote, local, Token);
        var error = await Assert.ThrowsAsync<IOException>(() => bridge);
        Assert.True(ConnectionErrors.IsConnectionFailure(error));
    }

    [Fact]
    public async Task ClosingTheTunnelAfterLocalEofDrainsAnAlreadyAbortedWebSocket()
    {
        using var socket = WebSocket.CreateFromStream(new MemoryStream(), false, null, Timeout.InfiniteTimeSpan);
        using var remote = WebSocketStream.Create(socket, WebSocketMessageType.Binary);
        using var local = new MemoryStream();
        socket.Abort();
        await RelayWire.BridgeAsync(local, remote, Token);
    }

    [Fact]
    public async Task NonWritableStreamsStillReportProgrammingErrors()
    {
        using var source = new MemoryStream([1]);
        using var readOnly = new MemoryStream([], writable: false);
        await Assert.ThrowsAsync<NotSupportedException>(() => RelayWire.BridgeAsync(source, readOnly, Token));
    }

    private sealed class SlowPeer : MemoryStream
    {
        internal int Writes { get; private set; }

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            return 0;
        }

        public override async ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
        {
            Writes++;
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
        }
    }

    [Fact]
    public async Task ABlockedWriteStopsReadingMoreBytesAndCancelsTheOppositePump()
    {
        using var source = new MemoryStream(new byte[1024 * 1024]);
        using var slow = new SlowPeer();
        var bridge = RelayWire.BridgeAsync(source, slow, TimeSpan.FromMilliseconds(100), Token);
        await Assert.ThrowsAsync<TimeoutException>(() => bridge.WaitAsync(TimeSpan.FromSeconds(5), Token));
        Assert.True(bridge.IsCompleted);
        Assert.Equal(1, slow.Writes);
        Assert.Equal(16384, source.Position);
    }
}
