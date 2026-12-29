namespace BossOfTheDungeons.Domain.Battles;

// Called once, after the player's action and its death queue, before periodic damage.
// A reaction never becomes the source of another reaction.
internal readonly record struct Reaction(SkillId Skill, int Target)
{
    public static Reaction? Match(Character hero, Command action, Battle battle, IReadOnlyList<BattleEvent> events)
    {
        bool Linked(Support trigger, out SkillId skill) =>
            hero.Links.TryGetValue(trigger, out skill) && skill != action.Skill;

        if (action.Kind == ActionKind.Guard && Linked(Support.OnGuard, out var guard))
            return new(guard, FirstAlive());
        if (Linked(Support.OnKill, out var pursuit) && events.Any(e => e.Kind == EventKind.Death))
            return new(pursuit, FirstAlive());
        if (Linked(Support.OnCritical, out var spark) && events.Any(e => e.Critical))
            return new(spark, battle.Provoker ?? (battle.Enemies[action.Target].Alive ? action.Target : FirstAlive()));
        return null;

        int FirstAlive() => battle.Provoker ?? Enumerable.Range(0, battle.Enemies.Count).First(i => battle.Enemies[i].Alive);
    }
}
