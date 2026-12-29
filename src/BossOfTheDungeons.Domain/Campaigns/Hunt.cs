namespace BossOfTheDungeons.Domain.Campaigns;

public sealed record Hunt(EnemyKind Kind, Catalyst Catalyst, Item Prize)
{
    internal static Hunt? At(RunRandom streams, int depth)
    {
        int index = depth switch { 5 or 17 => 0, 9 or 21 => 1, 13 or 23 => 2, _ => -1 };
        if (index < 0) return null;
        EnemyKind[] hunters = [EnemyKind.Bran, EnemyKind.Iva, EnemyKind.Roy];
        streams.For(StreamId.Hunt).Shuffle(hunters);
        bool echo = depth > Dungeon.CampaignDepth;
        var kind = hunters[index];
        return kind switch
        {
            EnemyKind.Bran => new(kind, Catalyst.Bulwark, Uniques.Get(echo ? UniqueId.Reaper : UniqueId.Reprisal)),
            EnemyKind.Iva => new(kind, Catalyst.Purifier, Uniques.Get(echo ? UniqueId.Midnight : UniqueId.AshSeal)),
            EnemyKind.Roy => new(kind, Catalyst.Veil, Uniques.Get(echo ? UniqueId.WindAsh : UniqueId.Spindle)),
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };
    }

    internal static void Protect(List<Enemy> enemies, Dice dice)
    {
        if (enemies.Count < 2 || dice.Next(3) != 0) return;
        int index = dice.Next(enemies.Count);
        enemies[index] = enemies[index] with { Catalyst = (Catalyst)dice.Next(1, 4) };
    }
}
