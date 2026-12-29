using System.Net.Http.Headers;
using System.Net.Security;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace BossOfTheDungeons.Transport.Relay;

public static class RelayWire
{
    public const string Host = "/botd/v1/host";
    public const string Join = "/botd/v1/join/";
    public const string Link = "/botd/v1/link/";

    // A pin replaces the issuer trust decision for this connection only.
    // The certificate must still match the name and be within its lifetime.
    public static SocketsHttpHandler Pinned(string fingerprint)
    {
        if (fingerprint.Length != 64 || !fingerprint.All(char.IsAsciiHexDigit))
            throw new ArgumentException("Нужен отпечаток SHA-256.", nameof(fingerprint));
        var pin = Convert.FromHexString(fingerprint);
        return new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            UseCookies = false,
            UseProxy = false,
            SslOptions = new SslClientAuthenticationOptions
            {
                RemoteCertificateValidationCallback = (_, remote, _, errors) =>
                    remote is X509Certificate2 cert &&
                    (errors & ~SslPolicyErrors.RemoteCertificateChainErrors) == 0 &&
                    DateTime.UtcNow >= cert.NotBefore.ToUniversalTime() &&
                    DateTime.UtcNow <= cert.NotAfter.ToUniversalTime() &&
                    CryptographicOperations.FixedTimeEquals(pin, cert.GetCertHash(HashAlgorithmName.SHA256))
            }
        };
    }

    public static async Task<ClientWebSocket> ConnectAsync(HttpMessageInvoker transport, RelayAddress relay,
        string path, string? hostKey, CancellationToken token)
    {
        var address = new UriBuilder(relay.Origin) { Scheme = "wss", Path = path }.Uri;
        var socket = new ClientWebSocket();
        try
        {
            socket.Options.KeepAliveInterval = TimeSpan.FromSeconds(15);
            socket.Options.KeepAliveTimeout = TimeSpan.FromSeconds(10);
            if (hostKey != null)
                socket.Options.SetRequestHeader("Authorization", new AuthenticationHeaderValue("Bearer", hostKey).ToString());
            await socket.ConnectAsync(address, transport, token);
            return socket;
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }

    public static async Task<string> ReadIdAsync(WebSocket socket, CancellationToken token)
    {
        byte[] bytes = new byte[16];
        int used = 0;
        while (used < bytes.Length)
        {
            var frame = await socket.ReceiveAsync(bytes.AsMemory(used), token);
            if (frame.MessageType != WebSocketMessageType.Binary || frame.Count == 0) break;
            used += frame.Count;
            if (frame.EndOfMessage)
            {
                if (used == bytes.Length) return Convert.ToHexStringLower(bytes);
                break;
            }
        }
        throw new IOException("Ретранслятор закрыл комнату или нарушил протокол.");
    }

    private const int BufferSize = 16384;
    public const int PairLimit = 8;
    private static readonly TimeSpan SendTimeout = TimeSpan.FromSeconds(10);

    public static Task BridgeAsync(Stream left, Stream right, CancellationToken token) =>
        BridgeAsync(left, right, SendTimeout, token);

    internal static Task BridgeAsync(Stream left, Stream right, TimeSpan timeout, CancellationToken token) =>
        BridgeAsync(stop => CopyAsync(left, right, timeout, stop), stop => CopyAsync(right, left, timeout, stop), token);

    public static Task BridgeAsync(WebSocket left, WebSocket right, CancellationToken token, Action<int>? delivered = null) =>
        BridgeAsync(stop => ForwardAsync(left, right, delivered, stop), stop => ForwardAsync(right, left, delivered, stop), token);

    // Time only a pending write. An idle player must be able to wait indefinitely.
    // The next read is always after the previous write, with one bounded buffer.
    private static async Task CopyAsync(Stream from, Stream to, TimeSpan timeout, CancellationToken token)
    {
        var buffer = new byte[BufferSize].AsMemory();
        while (true)
        {
            // WebSocketStream checks its capabilities before checking cancellation.
            // The opposite pump can abort the socket between any two operations.
            int length;
            try { length = await from.ReadAsync(buffer, token); }
            catch (NotSupportedException error) when (from is WebSocketStream { CanRead: false, WebSocket.State: not WebSocketState.Open })
            {
                throw new IOException("Соединение туннеля закрыто для чтения.", error);
            }
            if (length == 0) return;
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
            deadline.CancelAfter(timeout);
            try { await to.WriteAsync(buffer[..length], deadline.Token); }
            catch (Exception error) when (deadline.IsCancellationRequested && !token.IsCancellationRequested)
            {
                throw new TimeoutException("Истекло время записи в туннель.", error);
            }
            catch (NotSupportedException error) when (to is WebSocketStream { CanWrite: false, WebSocket.State: not WebSocketState.Open })
            {
                throw new IOException("Соединение туннеля закрыто для записи.", error);
            }
        }
    }

    public static async ValueTask SendAsync(WebSocket socket, ReadOnlyMemory<byte> data, CancellationToken token)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(SendTimeout);
        try { await socket.SendAsync(data, WebSocketMessageType.Binary, true, deadline.Token); }
        catch (Exception error) when (deadline.IsCancellationRequested && !token.IsCancellationRequested)
        {
            throw new TimeoutException("Истекло время записи в соединение.", error);
        }
    }

    // WebSocketStream's message type only controls writes. Inspect every
    // read in the broker to prevent forwarding text as binary data.
    private static async Task ForwardAsync(WebSocket from, WebSocket to, Action<int>? delivered, CancellationToken token)
    {
        var buffer = new byte[BufferSize].AsMemory();
        while (true)
        {
            var frame = await from.ReceiveAsync(buffer, token);
            if (frame.MessageType == WebSocketMessageType.Close) return;
            if (frame.MessageType != WebSocketMessageType.Binary)
                throw new InvalidDataException("Ожидался двоичный поток.");
            if (frame.Count == 0) continue;
            await SendAsync(to, buffer[..frame.Count], token);
            delivered?.Invoke(frame.Count);
        }
    }

    // Drain both pumps before the owners release their sockets. A failed
    // write can abort the opposite read too. Preserve the initiating error.
    private static async Task BridgeAsync(Func<CancellationToken, Task> send, Func<CancellationToken, Task> receive,
        CancellationToken token)
    {
        using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(token);
        var outgoing = send(lifetime.Token);
        var incoming = receive(lifetime.Token);
        var first = await Task.WhenAny(outgoing, incoming);
        await lifetime.CancelAsync();
        try { await Task.WhenAll(outgoing, incoming); }
        catch (Exception error) when (ConnectionErrors.IsConnectionFailure(error) || error is InvalidDataException)
        {
            if (!token.IsCancellationRequested && first.IsFaulted) await first;
        }
    }
}
