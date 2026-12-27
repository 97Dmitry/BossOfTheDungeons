namespace BossOfTheDungeons.Skills;

public static class Grimoire
{
    // Stable order is part of the replay format. Never take a random index into a hash set.
    public static readonly ImmutableArray<SkillId> All =
        [.. Enum.GetValues<SkillId>().Where(id => Skill.Get(id).Source != null)];

    internal static SkillId? Roll(EnemyKind guardian, IReadOnlySet<SkillId> known, Dice dice)
    {
        var choices = All.Where(id => Skill.Get(id).Source == guardian && !known.Contains(id)).ToArray();
        return choices.Length == 0 ? null : choices[dice.Next(choices.Length)];
    }
}
