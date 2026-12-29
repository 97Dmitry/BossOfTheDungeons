namespace BossOfTheDungeons.Tests.Simulation;

// One encounter from a camp snapshot. No changes to the hero, room, drops or future decisions.
internal readonly record struct EncounterTrial(bool Won, int Rounds, int Flasks, double Life, int Wounds, int Damage,
    int Mana, int Barrier)
{
    public static EncounterTrial Play(Character hero, Dungeon room, int seed, int flaskPercent = 50,
        Action<Battle, Command, Forecast>? observe = null)
    {
        var battle = Combat.Open(hero, Battle.Begin(hero, room), seed);
        int flasks = 0, wounds = 0, damage = 0;
        while (!battle.Over)
        {
            var move = Expedition.Move(hero, battle, seed, Strategy.Tactical, interrupt: true, empower: true,
                flaskPercent: flaskPercent);
            if (move.Kind == ActionKind.Flask) flasks++;
            var turn = new Combat(hero, battle, seed).Commit(move)!;
            observe?.Invoke(battle, move, turn);
            foreach (var e in turn.Events)
                if (e.Kind is EventKind.Ailment or EventKind.Harvest) wounds += e.Amount;
            for (int i = 0; i < battle.Enemies.Count; i++) damage += turn.DamageTo(i);
            battle = turn.Next;
        }
        return new(battle.Won, battle.Round, flasks, 100.0 * battle.Life / hero.Stats().Life, wounds, damage,
            battle.Mana, battle.Barrier);
    }
}
