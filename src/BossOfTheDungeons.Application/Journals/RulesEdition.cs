namespace BossOfTheDungeons.Application.Journals;

// Validate the rules before reading actions or admitting another client.
// The same crossings and on-hit techniques apply in solo and party combat.
public static class RulesEdition
{
    public const int Version = 17;
    public const int Solo = 4;
    public const int Party = 6;
}
