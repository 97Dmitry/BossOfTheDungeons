namespace BossOfTheDungeons.Application.Journals;

// Validate the rules before reading actions or admitting another client.
// A skill facet now determines the hit order and which wound the attack spends.
public static class RulesEdition
{
    public const int Version = 20;
    public const int Solo = 4;
    public const int Party = 6;
}
