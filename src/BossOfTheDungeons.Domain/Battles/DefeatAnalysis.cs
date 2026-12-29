namespace BossOfTheDungeons.Domain.Battles;

// A round includes an optional free drink followed by exactly one committed move.
public sealed record RoundChoice(Forecast? Flask, PlayedTurn Move);

public sealed record SurvivalLine(RoundChoice First, RoundChoice? Second = null)
{
    public Battle Outcome => (Second ?? First).Move.Result.Next;
}

public sealed record DefeatAnalysis(PlayedTurn Fatal, BattleEvent Cause, int LastRoundOptions,
    bool LookedBack, ImmutableArray<SurvivalLine> Escapes)
{
    internal static DefeatAnalysis Analyze(Character hero, IReadOnlyList<PlayedTurn> turns, int seed)
    {
        var fatal = turns[^1];
        // A boss can change phases after a lethal hit. The last event isn't always the cause.
        var cause = fatal.Result.Events.Last(e => e.Kind is EventKind.EnemyStrike or
            EventKind.WoundDamage or EventKind.Collapse or EventKind.Wave);
        // A hypothetical line would have to ask the AI for unplayed actions.
        if (fatal.Before.Tactical) return new(fatal, cause, 0, false, []);
        int start = StartOfRound(turns.Count - 1);
        var options = Choices(hero, turns[start].Before, seed).ToArray();
        var lines = options.Where(c => c.Move.Result.Next.Life > 0)
            .Select(c => new SurvivalLine(c)).ToList();

        // Search a second round only when the fatal round is already forced.
        // Keep the best continuation per opening, including wins before the fatal round.
        bool lookBack = lines.Count == 0 && start > 0;
        if (lookBack)
        {
            var previous = turns[StartOfRound(start - 1)].Before;
            foreach (var first in Choices(hero, previous, seed))
            {
                var after = first.Move.Result.Next;
                if (after.Won) lines.Add(new(first));
                else if (after.Life > 0)
                {
                    var second = Choices(hero, after, seed).Where(c => c.Move.Result.Next.Life > 0)
                        .MaxBy(c => Rank(c.Move.Result.Next));
                    if (second != null) lines.Add(new(first, second));
                }
            }
        }
        return new DefeatAnalysis(fatal, cause, options.Length, lookBack,
            [.. lines.OrderByDescending(line => Rank(line.Outcome))]);

        int StartOfRound(int i) => i > 0 && turns[i - 1].Command.Kind == ActionKind.Flask ? i - 1 : i;
    }

    private static (bool Won, int Protection, int EnemyDamage, int Flasks) Rank(Battle battle) =>
        (battle.Won, battle.Life + battle.Barrier, -battle.Enemies.Sum(e => e.Health), battle.Flasks);

    private static IEnumerable<RoundChoice> Choices(Character hero, Battle before, int seed)
    {
        var combat = new Combat(hero, before, seed);
        foreach (var move in Moves(combat, before)) yield return new(null, move);
        if (combat.Preview(Command.Flask) is not { } flask) yield break;
        foreach (var move in Moves(new Combat(hero, flask.Next, seed), flask.Next))
            yield return new(flask, move);

        IEnumerable<PlayedTurn> Moves(Combat fight, Battle state)
        {
            foreach (var skill in hero.Skills.Append(SkillId.Basic))
            {
                // Even an area skill can direct a critical-hit reaction to its selected target.
                for (int i = 0; i < state.Enemies.Count; i++)
                {
                    if (!state.Enemies[i].Alive) continue;
                    var attack = Command.Attack(skill, i);
                    if (fight.Preview(attack) is { } result) yield return new(state, attack, result);
                    if (state.CanEmpower(hero))
                    {
                        var empowered = Command.Empower(skill, i);
                        if (fight.Preview(empowered) is { } buff) yield return new(state, empowered, buff);
                    }
                    if (!state.CanInterrupt(i)) continue;
                    var interrupt = Command.Interrupt(skill, i);
                    if (fight.Preview(interrupt) is { } interrupted) yield return new(state, interrupt, interrupted);
                }
            }
            if (fight.Preview(Command.Guard) is { } guard) yield return new(state, Command.Guard, guard);
        }
    }
}
