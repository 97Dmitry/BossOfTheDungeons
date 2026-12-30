using System.Net;

namespace BossOfTheDungeons.Infrastructure.Multiplayer;

public static class LanAddress
{
    public static bool IsLocalAddress(IPAddress address) =>
        IPAddress.IsLoopback(address) || address.IsIPv6UniqueLocal ||
        address.GetAddressBytes() is [10, _, _, _] or [192, 168, _, _] or
            [172, >= 16 and <= 31, _, _] or [100, >= 64 and <= 127, _, _];
}
