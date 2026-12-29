using System.Diagnostics;
using System.Net;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Channels;
using BossOfTheDungeons.Transport.Relay;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace BossOfTheDungeons.Relay;

// The relay never opens outbound connections. Every byte travels between
// two WebSockets already accepted by this server, inside the same room.
internal sealed class RelayBroker(string token)
{
    private const int RoomLimit = 32;
    private const int PairLimit = 8;
    private readonly byte[] _authorization = token is { Length: 64 } && token.All(Uri.IsHexDigit)
        ? Encoding.ASCII.GetBytes("Bearer " + token)
        : throw new ArgumentException("Ключ ретранслятора должен содержать 64 шестнадцатеричные цифры.", nameof(token));

    internal TimeSpan PairTimeout { get; init; } = TimeSpan.FromSeconds(10);
    private readonly Lock _gate = new();
    private readonly Dictionary<string, Room> _rooms = [];
    private readonly Dictionary<IPAddress, int> _sources = [];
    private long _window = Stopwatch.GetTimestamp();
    private int _requests;

    private sealed class Room(CancellationToken closed)
    {
        public CancellationToken Closed { get; } = closed;
        public Dictionary<string, Pair> Pairs { get; } = [];
        public Channel<byte[]> Requests { get; } = Channel.CreateBounded<byte[]>(
            new BoundedChannelOptions(PairLimit) { SingleReader = true });
    }

    private sealed record Peer(WebSocket Socket, CancellationToken Disconnected);

    private sealed class Pair
    {
        public bool Claimed { get; set; }
        public TaskCompletionSource<Peer> Link { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Finished { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    private bool Allow(IPAddress source)
    {
        lock (_gate)
        {
            if (Stopwatch.GetElapsedTime(_window) >= TimeSpan.FromSeconds(1))
            {
                _window = Stopwatch.GetTimestamp();
                _sources.Clear();
                _requests = 0;
            }
            int count = _sources.GetValueOrDefault(source);
            if (count >= 64 || _requests >= 256) return false;
            _sources[source] = count + 1;
            _requests++;
            return true;
        }
    }

    private bool Authorized(HttpRequest request) =>
        request.Headers.Authorization is { Count: 1 } values &&
        values[0] is { Length: 71 } value &&
        CryptographicOperations.FixedTimeEquals(_authorization, Encoding.UTF8.GetBytes(value));

    private static bool Identifier(string text) => text.Length == 32 && text.All(char.IsAsciiHexDigitLower);

    public async Task HandleAsync(HttpContext http)
    {
        var request = http.Request;
        if (http.Connection.RemoteIpAddress is not { } address || !Allow(address))
        {
            http.Response.StatusCode = StatusCodes.Status429TooManyRequests;
            return;
        }

        // RawTarget also excludes encoded separators, dot segments, absolute
        // request targets and even an empty query normalized by the HTTP stack.
        if (!request.IsHttps || !HttpMethods.IsGet(request.Method) || !http.WebSockets.IsWebSocketRequest ||
            request.Headers.ContainsKey("Origin") || request.Headers.ContainsKey("Sec-WebSocket-Protocol") ||
            request.ContentLength > 0 || request.Headers.ContainsKey("Transfer-Encoding") ||
            request.QueryString.HasValue || request.PathBase.HasValue || request.Path.Value is not { } path ||
            http.Features.Get<IHttpRequestFeature>()?.RawTarget != path)
        {
            http.Response.StatusCode = StatusCodes.Status400BadRequest;
            return;
        }

        try
        {
            if (path == RelayWire.Host)
            {
                if (!Authorized(request)) http.Response.StatusCode = StatusCodes.Status401Unauthorized;
                else await HostAsync(http);
            }
            else if (path.StartsWith(RelayWire.Join, StringComparison.Ordinal) &&
                !request.Headers.ContainsKey("Authorization") && Identifier(path[RelayWire.Join.Length..]))
                await JoinAsync(http, path[RelayWire.Join.Length..]);
            else if (path.StartsWith(RelayWire.Link, StringComparison.Ordinal) &&
                path[RelayWire.Link.Length..].Split('/') is [var room, var link] && Identifier(room) && Identifier(link))
            {
                if (!Authorized(request)) http.Response.StatusCode = StatusCodes.Status401Unauthorized;
                else await LinkAsync(http, room, link);
            }
            else http.Response.StatusCode = StatusCodes.Status404NotFound;
        }
        catch (Exception error) when (error is IOException or WebSocketException or TimeoutException
            or OperationCanceledException or InvalidOperationException)
        {
            if (http.Response.HasStarted) http.Abort();
            else http.Response.StatusCode = StatusCodes.Status400BadRequest;
        }
    }

    private static Task<WebSocket> Accept(HttpContext http) =>
        http.WebSockets.AcceptWebSocketAsync(new WebSocketAcceptContext
        {
            KeepAliveInterval = TimeSpan.FromSeconds(15),
            KeepAliveTimeout = TimeSpan.FromSeconds(10)
        });

    private async Task HostAsync(HttpContext http)
    {
        var shutdown = http.RequestServices.GetRequiredService<IHostApplicationLifetime>().ApplicationStopping;
        using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(http.RequestAborted, shutdown);
        var room = new Room(lifetime.Token);
        byte[] id = RandomNumberGenerator.GetBytes(16);
        string key = Convert.ToHexStringLower(id);
        lock (_gate)
        {
            if (_rooms.Count >= RoomLimit || !_rooms.TryAdd(key, room))
            {
                http.Response.StatusCode = StatusCodes.Status429TooManyRequests;
                return;
            }
        }

        try
        {
            using var control = await Accept(http);
            // There is exactly one writer. Receiving any application data or
            // losing the control connection revokes the room and all its pairs.
            var reader = control.ReceiveAsync(new byte[1].AsMemory(), lifetime.Token).AsTask();
            var writer = AnnounceAsync(control, id, room);
            await Task.WhenAny(reader, writer);
            await lifetime.CancelAsync();
            await Task.WhenAll(reader, writer);
        }
        finally
        {
            Task[] pending;
            lock (_gate)
            {
                _rooms.Remove(key);
                pending = room.Pairs.Values.Select(pair => pair.Finished.Task).ToArray();
            }
            await lifetime.CancelAsync();
            await Task.WhenAll(pending);
        }
    }

    private static async Task AnnounceAsync(WebSocket control, byte[] id, Room room)
    {
        await control.SendAsync(id.AsMemory(), WebSocketMessageType.Binary, true, room.Closed);
        await foreach (var request in room.Requests.Reader.ReadAllAsync(room.Closed))
            await control.SendAsync(request.AsMemory(), WebSocketMessageType.Binary, true, room.Closed);
    }

    private async Task JoinAsync(HttpContext http, string roomId)
    {
        byte[] id = RandomNumberGenerator.GetBytes(16);
        string key = Convert.ToHexStringLower(id);
        var pair = new Pair();
        Room? room;
        lock (_gate)
        {
            if (!_rooms.TryGetValue(roomId, out room) || room.Closed.IsCancellationRequested)
            {
                http.Response.StatusCode = StatusCodes.Status404NotFound;
                return;
            }
            if (room.Pairs.Count >= PairLimit || !room.Pairs.TryAdd(key, pair))
            {
                http.Response.StatusCode = StatusCodes.Status429TooManyRequests;
                return;
            }
        }

        try
        {
            using var guest = await Accept(http);
            using var waiting = CancellationTokenSource.CreateLinkedTokenSource(http.RequestAborted, room.Closed);
            if (!room.Requests.Writer.TryWrite(id)) return;
            var peer = await pair.Link.Task.WaitAsync(PairTimeout, waiting.Token);
            using var stop = CancellationTokenSource.CreateLinkedTokenSource(waiting.Token, peer.Disconnected);
            await RelayWire.BridgeAsync(guest, peer.Socket, stop.Token);
        }
        finally
        {
            lock (_gate) room.Pairs.Remove(key);
            pair.Finished.TrySetResult();
        }
    }

    private async Task LinkAsync(HttpContext http, string roomId, string linkId)
    {
        Pair? pair;
        lock (_gate)
        {
            if (!_rooms.TryGetValue(roomId, out var room) || room.Closed.IsCancellationRequested ||
                !room.Pairs.TryGetValue(linkId, out pair) || pair.Claimed)
            {
                http.Response.StatusCode = StatusCodes.Status404NotFound;
                return;
            }
            pair.Claimed = true;
        }

        try
        {
            using var socket = await Accept(http);
            pair.Link.TrySetResult(new(socket, http.RequestAborted));
            // JoinAsync owns the bridge. Do not return this Kestrel request,
            // even after an abort, while the bridge can still use its socket.
            await pair.Finished.Task;
        }
        finally { pair.Link.TrySetCanceled(); }
    }
}
