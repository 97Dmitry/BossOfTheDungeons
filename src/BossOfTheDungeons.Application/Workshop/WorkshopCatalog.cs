using System.Collections.Frozen;
using System.Text;
using BossOfTheDungeons.Domain.Enemies;

namespace BossOfTheDungeons.Application.Workshop;

// Stable file IDs are independent of enum ordinals, display text and asset names.
// The depth is the first floor of each backdrop and sets the usual hazard intensity.
public static class WorkshopCatalog
{
    public const int Schema = 3;
    public const int MaxBytes = 64 * 1024;
    public const int MaxHalls = 32;
    public const int MaxExits = 4;
    public const int MaxTransitions = 64;

    public const int MaxGroups = 16;
    public const int MaxParents = 4;
    public const int MaxPoints = Character.LevelCap;
    public const int MaxTalents = 64;

    public static string EffectId(Talent talent)
    {
        var id = new StringBuilder();
        foreach (char c in talent.ToString())
        {
            if (id.Length > 0 && char.IsAsciiLetterUpper(c)) id.Append('-');
            id.Append(char.ToLowerInvariant(c));
        }
        return id.ToString();
    }

    public static FrozenDictionary<string, Talent> Effects { get; } =
        Enum.GetValues<Talent>().ToFrozenDictionary(EffectId, StringComparer.Ordinal);

    public static FrozenDictionary<string, int> Regions { get; } = new Dictionary<string, int>
    {
        ["gates"] = 1,
        ["bridges"] = 5,
        ["mines"] = 9,
        ["cathedral"] = 13,
        ["crypt"] = 17,
        ["heart"] = 21
    }.ToFrozenDictionary(StringComparer.Ordinal);

    public static FrozenDictionary<string, Hazard> Hazards { get; } = new Dictionary<string, Hazard>
    {
        ["fury"] = Hazard.Fury,
        ["vitality"] = Hazard.Vitality,
        ["drought"] = Hazard.Drought,
        ["miasma"] = Hazard.Miasma,
        ["silence"] = Hazard.Silence,
        ["shackles"] = Hazard.Shackles
    }.ToFrozenDictionary(StringComparer.Ordinal);

    public static FrozenDictionary<string, EnemyKind> Enemies { get; } = new Dictionary<string, EnemyKind>
    {
        ["guard"] = EnemyKind.Guard,
        ["hound"] = EnemyKind.Hound,
        ["viper"] = EnemyKind.Viper,
        ["chimera"] = EnemyKind.Chimera,
        ["revenant"] = EnemyKind.Revenant,
        ["oracle"] = EnemyKind.Oracle,
        ["leech"] = EnemyKind.Leech,
        ["bear"] = EnemyKind.Bear,
        ["keeper"] = EnemyKind.Keeper,
        ["widow"] = EnemyKind.Widow,
        ["kiln"] = EnemyKind.Kiln,
        ["ringer"] = EnemyKind.Ringer,
        ["cinderling"] = EnemyKind.Cinderling,
        ["briar"] = EnemyKind.Briar,
        ["wisp"] = EnemyKind.Wisp,
        ["smelter"] = EnemyKind.Smelter,
        ["gardener"] = EnemyKind.Gardener,
        ["astronomer"] = EnemyKind.Astronomer,
        ["namesake"] = EnemyKind.Namesake,
        ["bran"] = EnemyKind.Bran,
        ["iva"] = EnemyKind.Iva,
        ["roy"] = EnemyKind.Roy,
        ["tollkeeper"] = EnemyKind.Tollkeeper
    }.ToFrozenDictionary(StringComparer.Ordinal);
}
