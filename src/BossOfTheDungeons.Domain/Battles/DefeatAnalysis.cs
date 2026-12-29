namespace BossOfTheDungeons.Domain.Battles;

public sealed record DefeatAnalysis(PlayedTurn Fatal, BattleEvent Cause)
{
    internal static DefeatAnalysis Analyze(PlayedTurn fatal)
    {
        // A boss can change phases after a lethal hit. The last event isn't always the cause.
        var cause = fatal.Result.Events.Last(e => e.Kind is EventKind.EnemyStrike or
            EventKind.WoundDamage or EventKind.Collapse or EventKind.Wave);
        return new(fatal, cause);
    }
}
