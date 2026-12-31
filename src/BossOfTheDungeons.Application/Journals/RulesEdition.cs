namespace BossOfTheDungeons.Application.Journals;

// Validate the rules before reading actions or admitting another client.
// The decisions at the gates are shared by solo campaigns and parties.
public static class RulesEdition
{
    public const int Version = 15;
    public const int Solo = 4;
    public const int Party = 6;
}
