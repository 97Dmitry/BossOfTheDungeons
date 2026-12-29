namespace BossOfTheDungeons.Tests.Progression;

// Drive only the trip rules. Combat and the replay of whole campaigns are covered separately.
internal sealed class AtlasJourney
{
    internal Atlas City { get; } = new();
    internal Character Hero { get; } = Character.Create("Дозор", CharacterClassEnum.Warrior);
    internal RunRandom Random { get; set; } = new(37);

    internal Dungeon Scout(District district, AtlasRoute? route = null, bool peril = false) =>
        City.Scout(Random, new Decision.Venture(district, peril, route), Hero.Trophies)!;

    internal Dungeon? Trial(District district) => City.Scout(Random, new Decision.Trial(district), Hero.Trophies);

    internal void Fight(Dungeon room, int turns = 4, bool win = true)
    {
        City.Depart(room.Visit!);
        var battle = Battle.Begin(Hero, room) with { Round = turns };
        if (win)
            foreach (var foe in battle.Enemies) foe.Health = 0;
        else battle = battle with { Life = 0 };
        City.Finish(battle, Hero);
    }

    internal void Conquer(District district, AtlasRoute? route = null)
    {
        Fight(Scout(district, route));
        while (City.Active != null) Fight(Scout(district));
    }

    internal void Crown()
    {
        foreach (var district in Enum.GetValues<District>()) Conquer(district);
    }
}
