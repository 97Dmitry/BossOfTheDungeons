namespace BossOfTheDungeons.Application.Journals;

// Validate the rules before reading actions or admitting another client.
// Guardian training and the target of an intercepted attack must agree on every client.
public static class RulesEdition
{
    public const int Version = 18;
    public const int Solo = 4;
    public const int Party = 6;
}
