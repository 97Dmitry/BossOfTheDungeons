namespace BossOfTheDungeons.Application.Journals;

// Validate the rules before reading actions or admitting another client.
// Joint defence changes only the party decision stream.
public static class RulesEdition
{
    public const int Version = 15;
    public const int Solo = 3;
    public const int Party = 5;
}
