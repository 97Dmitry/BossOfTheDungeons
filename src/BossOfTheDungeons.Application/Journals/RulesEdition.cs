namespace BossOfTheDungeons.Application.Journals;

// Party rewards can change inventory indices after a resurrection. Reject an
// incompatible history before resolving the next index against a different bag.
public static class RulesEdition
{
    public const int Version = 15;
    public const int Solo = 1;
    public const int Party = 2;
}
