namespace BossOfTheDungeons.Application.Journals;

// Validate the rules before reading actions or admitting another client.
// Both campaign types must agree on which talents a learned keystone unlocks.
public static class RulesEdition
{
    public const int Version = 16;
    public const int Solo = 4;
    public const int Party = 6;
}
