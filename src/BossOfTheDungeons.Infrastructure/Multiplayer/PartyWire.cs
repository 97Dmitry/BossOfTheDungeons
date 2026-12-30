namespace BossOfTheDungeons.Infrastructure.Multiplayer;

internal static class PartyWire
{
    public const string Path = "/party";
    public const int MaxPayload = 128 * 1024;
    public const int BufferSize = MaxPayload + 32 * 1024;
}
