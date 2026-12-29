namespace BossOfTheDungeons.Tests.Battles;

internal static class TrialRooms
{
    internal static Dungeon Room(District district, params District[] won)
    {
        var visit = new Crossing(district, 3, won.Length + 1, true, won.Length, new Rewards(0, 0, 0, 0, []))
        {
            Trial = true,
            TrialOrder = [.. won]
        };
        var boss = Arena.Foe(Atlas.Ruler(district), life: 2000, strength: 10);
        return new Dungeon(40, Route.Boss, [], [boss]) { Visit = visit };
    }
}
