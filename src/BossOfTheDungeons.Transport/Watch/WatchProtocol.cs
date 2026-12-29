namespace BossOfTheDungeons.Transport.Watch;

public static class WatchProtocol
{
    public const string Root = "/api/watch";
    public const string Today = Root + "/today";
    public const string Profile = Root + "/me";
    public const string Entries = Root + "/entries";
    public const string Leaders = Root + "/leaders";
    public const int MaxPayload = 128 * 1024;
    public const int MaxRequest = 180 * 1024;
    public const int MaxRows = 50;
}

public sealed record Profile(string Player);
public sealed record Assignment(DateOnly Day, int Seed, string HeroClass, string[] Order, int Limit, int BossLife);
public sealed record EntryRequest(DateOnly Day, Guid Attempt, byte[] Decisions);
public sealed record Score(int Floors, int Seals, int Ticks, int Points, int Damage);
public sealed record Receipt(Guid Attempt, DateOnly Day, string State, Score? Result);
public sealed record Standing(string Player, int Points, int Floors, int Seals, int Ticks, int Damage);
public sealed record Leaderboard(DateOnly Day, int Participants, int Damage, int BossLife, Standing[] Leaders);
