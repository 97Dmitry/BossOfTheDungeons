using BossOfTheDungeons.Domain.Battles;
using BossOfTheDungeons.Domain.Heroes;

namespace BossOfTheDungeons.Desktop.Rendering;

// A read-only edit of the resolved command. Opening attacks and replays
// take the same path, with no second resolution or write to the journal.
internal sealed class TurnFilm : CombatFilm
{
    internal const int Hero = -1;
    public Battle Before { get; }
    public CharacterClassEnum Class => Actor(Hero).Class;

    public TurnFilm(PlayedTurn turn, CharacterClassEnum hero)
        : this(turn.Before, turn.Command, turn.Result, hero) { }

    public static TurnFilm? Opening(Battle battle, CharacterClassEnum hero) =>
        battle.OpeningEvents.Any(e => e.Kind == EventKind.EnemyMove)
            ? new TurnFilm(battle, null, new Forecast(battle, battle.OpeningEvents), hero) : null;

    private TurnFilm(Battle before, Command? command, Forecast result, CharacterClassEnum hero)
        : base([new Fighter(Hero, "Герой", BattlePainter.HeroSpot, hero, default, Fallen: result.Next.Life == 0)],
            [.. before.Enemies.Select((enemy, i) => new Fighter(i, enemy.Name,
                BattlePainter.EnemySpot(enemy, i, before.Enemies.Count), default, enemy.Kind,
                Hidden: !enemy.Alive && command != null, Enraged: enemy.Enraged))],
            [.. result.Events.Select(e => new Beat(e, Hero))], command)
    {
        Before = before;
    }
}

// This is an estimate at current rates, not a second initiative clock. Ties remain grouped.
internal readonly record struct TurnOrder(int Actor, int Delay)
{
    public static TurnOrder[] Read(Battle state)
    {
        static int DelayOf(int readiness, float speed)
        {
            int rate = Math.Max(1, (int)MathF.Round(speed * 100));
            return Math.Max(0, (Initiative.Threshold - readiness + rate - 1) / rate);
        }

        var order = new List<TurnOrder>(state.Enemies.Count + 1);
        if (state.Life > 0) order.Add(new(TurnFilm.Hero, DelayOf(state.HeroReadiness, state.HeroInitiative)));
        for (int i = 0; i < state.Enemies.Count; i++)
            if (state.Enemies[i] is { Alive: true } enemy)
                order.Add(new(i, DelayOf(enemy.Readiness, enemy.Initiative)));
        return order.OrderBy(x => x.Delay).ToArray();
    }
}
