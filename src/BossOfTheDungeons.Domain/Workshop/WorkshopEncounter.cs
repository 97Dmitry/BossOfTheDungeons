namespace BossOfTheDungeons.Domain.Workshop;

public sealed record Opponent(EnemyKind Kind, int Life, int Strength);

// Validated definitions may be shared by multiple attempts. The mutable
// enemies, effects and initiative clocks always belong to a single battle.
public sealed record WorkshopEncounter(int Depth, ImmutableArray<Hazard> Hazards, ImmutableArray<Opponent> Enemies)
{
    internal Dungeon CreateRoom()
    {
        double vitality = Hazards.Contains(Hazard.Vitality) ? 1.3 : 1;
        double fury = Hazards.Contains(Hazard.Fury) ? 1.25 : 1;
        Enemy Spawn(Opponent opponent)
        {
            int life = DamageCalculation.Round(opponent.Life * vitality);
            return new Enemy
            {
                Kind = opponent.Kind,
                MaxHealth = life,
                Health = life,
                Strength = DamageCalculation.Round(opponent.Strength * fury),
                Defense = Bestiary.Get(opponent.Kind).Defense
            };
        }

        // A custom room has no campaign boss seal or twin inheritance.
        return new Dungeon(Depth, Route.Shelter, Hazards, [.. Enemies.Select(Spawn)]);
    }
}
