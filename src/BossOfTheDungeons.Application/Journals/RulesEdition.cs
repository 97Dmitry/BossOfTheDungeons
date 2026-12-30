namespace BossOfTheDungeons.Application.Journals;

// Validate the rules before reading actions or admitting another client.
// The bridge trade and the secret route must be understood by every client.
public static class RulesEdition
{
    public const int Version = 15;
    public const int Solo = 3;
    public const int Party = 4;
}
