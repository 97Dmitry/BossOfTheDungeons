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

    public static Task BridgeAsync(Stream left, Stream right, CancellationToken token) =>
        BridgeAsync(stop => left.CopyToAsync(right, BufferSize, stop), stop => right.CopyToAsync(left, BufferSize, stop), token);

    public static Task BridgeAsync(WebSocket left, WebSocket right, CancellationToken token) =>
        BridgeAsync(stop => ForwardAsync(left, right, stop), stop => ForwardAsync(right, left, stop), token);

    // WebSocketStream's message type only controls writes. Inspect every
    // read in the broker to prevent forwarding text as binary data.
    private static async Task ForwardAsync(WebSocket from, WebSocket to, CancellationToken token)
    {
        var buffer = new byte[BufferSize].AsMemory();
        while (true)
        {
            var frame = await from.ReceiveAsync(buffer, token);
            if (frame.MessageType != WebSocketMessageType.Binary) return;
            if (frame.Count > 0) await to.SendAsync(buffer[..frame.Count], WebSocketMessageType.Binary, true, token);
        }
    }

    // One read and one write per stream. Backpressure propagates across both
    // sockets. Losing either direction cancels the other, including idle reads.
    private static async Task BridgeAsync(Func<CancellationToken, Task> send, Func<CancellationToken, Task> receive,
        CancellationToken token)
    {
        using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(token);
        var outgoing = send(lifetime.Token);
        var incoming = receive(lifetime.Token);
        await Task.WhenAny(outgoing, incoming);
        await lifetime.CancelAsync();
        try { await Task.WhenAll(outgoing, incoming); }
        catch (OperationCanceledException) when (lifetime.IsCancellationRequested) { }
    }
}
