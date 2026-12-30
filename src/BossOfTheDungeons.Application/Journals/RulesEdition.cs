namespace BossOfTheDungeons.Application.Journals;

// Validate the rules before reading actions or admitting another client.
// The well introduces a paid decision and a shared vote in both journals.
public static class RulesEdition
{
    public const int Version = 15;
    public const int Solo = 2;
    public const int Party = 3;
}
