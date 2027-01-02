namespace BossOfTheDungeons.Application.Journals;

// Validate the rules before reading actions or admitting another client.
// All clients replay the same branch choices and decide when a poison dose protects the Trapper.
public static class RulesEdition
{
    public const int Version = 19;
    public const int Solo = 4;
    public const int Party = 6;
}
