using System.Net.Sockets;
using System.Net.WebSockets;
using System.Security.Authentication;

namespace BossOfTheDungeons.Relay.Transport;

public static class ConnectionErrors
{
    public static bool IsConnectionFailure(Exception error) => error is IOException or WebSocketException
        or HttpRequestException or SocketException or AuthenticationException or OperationCanceledException
        or InvalidOperationException or TimeoutException;
}
