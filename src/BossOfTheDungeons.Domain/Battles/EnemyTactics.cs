namespace BossOfTheDungeons.Domain.Battles;

// Target is an ally in the enemy roster. Victim identifies the opposing hero in party fights.
internal readonly record struct EnemyAction(Move Kind, int Target = -1)
{
    internal int Victim { get; init; }
    internal int? ProtectedSeat { get; init; }
    internal bool Attacks => Target < 0 && Kind is not (Move.Block or Move.Taunt or Move.Slow);
    internal int Cost => Kind switch
    {
        Move.Strike => 0,
        Move.Restore or Move.Cleanse => 2,
        _ => Intent.IsHeavy(Kind) ? 2 : 1
    };

    internal static IEnumerable<EnemyAction> Legal(Character hero, Battle battle, int index)
    {
        var actor = battle.Enemies[index];
        if (!actor.Alive || battle.Over) yield break;
        // The pattern lists abilities available in the current phase.
        ImmutableArray<Move> moves = actor.ThirdPhase ? actor.Kind == EnemyKind.Kiln
            ? [Move.Burn, Move.Flare, Move.Block] : [Move.Siphon, Move.Toll, Move.Shock] : actor.Pattern;
        foreach (var move in moves.Append(Move.Strike).Distinct().Order())
        {
            var action = new EnemyAction(move);
            if (action.Cost <= actor.Energy && !(move == Move.Block && actor.Blocking)) yield return action;
        }

        if (actor.Energy == 0) yield break;
        if (actor.Kind == EnemyKind.Guard && actor.TurnsTaken >= actor.TauntReady &&
            !hero.Has(Discipline.Providence) && battle.Provoker != index &&
            battle.Enemies.Any(other => !ReferenceEquals(other, actor) && other.Alive))
            yield return new(Move.Taunt);

        if (actor.Kind is not (EnemyKind.Oracle or EnemyKind.Leech or EnemyKind.Wisp)) yield break;
        if (actor.Kind != EnemyKind.Wisp && actor.TurnsTaken >= actor.AidReady &&
            battle.Room is { Depth: >= 9, Hunt: null } && !battle.Enemies.Any(e => e.Boss))
        {
            foreach (var kind in new[] { Move.Aid, Move.Restore, Move.Cleanse })
            {
                if (kind != Move.Aid && actor.Kind != EnemyKind.Oracle) continue;
                for (int i = 0; i < battle.Enemies.Count; i++)
                {
                    var ally = battle.Enemies[i];
                    if (index == i || !ally.Alive) continue;
                    var action = new EnemyAction(kind, i);
                    if (action.Cost > actor.Energy) continue;
                    if (kind == Move.Aid && ally.AllySource != null) continue;
                    if (kind == Move.Restore && ally.Health == ally.MaxHealth) continue;
                    if (kind == Move.Cleanse && ally.Effects.Active.Count == 0 && ally.Slows.Percent == 0) continue;
                    yield return action;
                }
            }
        }
        if (actor.Kind != EnemyKind.Leech && !battle.Guarded && battle.Slows.Percent < 20)
            yield return new(Move.Slow);
    }
}

internal readonly record struct EnemyOption(EnemyAction Action, int Score)
{
    // One draw for the whole shortlist. Candidate order is move ID, then roster slot.
    internal static EnemyAction Select(IReadOnlyList<EnemyOption> options, Dice choice)
    {
        int cutoff = options.Max(o => o.Score) - 11;
        int roll = choice.Next(options.Sum(o => Math.Max(0, o.Score - cutoff)));
        foreach (var option in options)
        {
            roll -= Math.Max(0, option.Score - cutoff);
            if (roll < 0) return option.Action;
        }
        throw new InvalidOperationException("Не удалось выбрать допустимый приём.");
    }

    // A blocked or weaker wound can still justify its cost through damage, healing or heat.
    internal static bool WastedWound(Move move, int index, Battle strike, Battle hit) =>
        move is Move.Bleed or Move.Burn or Move.Fracture or Move.Shock or Move.Poison &&
        hit.Life >= strike.Life && hit.Barrier >= strike.Barrier && hit.Mana >= strike.Mana &&
        hit.Enemies[index].Health <= strike.Enemies[index].Health &&
        hit.Enemies[index].BoostUntil <= strike.Enemies[index].BoostUntil &&
        hit.Wounds.Active.SequenceEqual(strike.Wounds.Active);

    // Only the immediate action is simulated. No subsequent actors, time advances or rolls.
    internal static int? ScorePosition(Battle before, Battle after, int index, EnemyAction action)
    {
        var source = before.Enemies[index];
        var actor = after.Enemies[index];
        if (after.Life == 0) return 100;
        if (!actor.Alive) return 0;
        int energy = action.Cost * 4;
        if (action.Target >= 0)
        {
            var ally = before.Enemies[action.Target];
            int wound = ally.Effects.Damage(ally.Defense, remaining: true);
            int healed = after.Enemies[action.Target].Health - ally.Health;
            return action.Kind switch
            {
                Move.Cleanse when wound >= ally.Health => 88,
                Move.Cleanse => Math.Min(75, 38 + 120 * wound / ally.MaxHealth + (ally.Slows.Percent > 0 ? 12 : 0)) - energy,
                Move.Restore when healed == 0 => null,
                Move.Restore => 26 + 200 * healed / ally.MaxHealth - energy,
                _ => 40 + Math.Min(18, 12 * ally.Strength / Math.Max(1, source.Strength)) - energy
            };
        }
        bool threatened = source.Health * 3 <= source.MaxHealth;
        if (action.Kind == Move.Block) return (threatened ? 58 : 40) - energy;
        if (action.Kind == Move.Taunt)
            return before.Enemies.Any(ally => !ReferenceEquals(ally, source) && ally.Alive && ally.Health * 2 < ally.MaxHealth)
                ? 68 : 48;
        if (action.Kind == Move.Slow) return before.Slows.Percent == 0 ? 48 : 36;

        int life = before.Life - after.Life;
        int barrier = before.Barrier - after.Barrier;
        int damage = 20 * life + 12 * barrier;
        int resource = (Math.Max(0, before.Mana - after.Mana) + Math.Max(0, before.Flasks - after.Flasks)) * 4;
        int conditions = after.Wounds.Active.Count(effect => !before.Wounds.Active.Contains(effect));
        if (action.Kind != Move.Strike && conditions == 0 && life + barrier == 0 && resource == 0) return null;
        int value = 27 + damage / Math.Max(1, source.Strength) + resource + 13 * conditions - energy;
        if (actor.Health > source.Health) value += 12;
        if (actor.BoostUntil > source.BoostUntil) value += 15;
        if (source.Energy <= 1 && action.Kind == Move.Strike) value += 6;
        return Math.Clamp(value, 1, 84);
    }
}
