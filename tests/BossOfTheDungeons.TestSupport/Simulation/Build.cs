using static BossOfTheDungeons.Domain.Abilities.SkillId;
using static BossOfTheDungeons.Domain.Abilities.Support;
using static BossOfTheDungeons.Domain.Heroes.Talent;

namespace BossOfTheDungeons.Tests.Simulation;

// Alternate builds switch skills on reaching the first guardian and add links as they unlock.
// Each one has at least one reaction and a distinct combination of talents, skills and links.
internal sealed record Build(Ascendancy Path, Talent[] Priorities, SkillId[] Skills,
    (Support Support, SkillId Skill)[] Links, Aura Aura = Aura.None, Discipline[]? PathOrder = null)
{
    public static Build For(Ascendancy path)
    {
        Talent[] armor = [Vigor, Might, Edge, Plates, Shelter, Crusher, Shatter, Blood, Alchemy, Thirst];
        Talent[] venom = [Vigor, Agility, Precision, Blight, Venom, Corrosion, Plates, Shelter, Ambush, Outbreak];
        Talent[] magic = [Vigor, Insight, Reservoir, Talent.Storm, Blight, Venom, Plates, Shelter, Conduit, Edge];
        Talent[] reserve = [Insight, Reservoir, Agility, Precision, Ambush, Blood, Alchemy, Talent.Harvest,
            Blight, Venom, Duration, Might, Edge, Talent.Storm, Conduit, Crusher, Needle, Bastion];
        return path switch
        {
            Ascendancy.Berserker => new(path, [.. armor, Pact, .. reserve],
                [SteelStrike, Sunder, Drain],
                [(Echo, SteelStrike), (Thrift, SteelStrike), (OnGuard, Sunder), (BloodPrice, Drain), (Cull, Drain)]),
            Ascendancy.Guardian => new(path, [.. armor, Riposte, .. reserve],
                [SteelStrike, Sunder, DoubleStrike],
                [(Fan, SteelStrike), (Thrift, SteelStrike), (OnGuard, Sunder), (Leech, DoubleStrike), (Cull, DoubleStrike)]),
            Ascendancy.Inquisitor => new(path, [.. armor, .. reserve],
                [SteelStrike, SkillId.Storm, Lance],
                [(Fan, SteelStrike), (Thrift, SteelStrike), (OnGuard, SkillId.Storm), (Echo, Lance), (Cull, Lance)]),
            Ascendancy.Assassin => new(path, [.. venom, Needle, .. reserve],
                [DoubleStrike, SkillId.Harvest, Plague],
                [(Fan, DoubleStrike), (Thrift, DoubleStrike), (OnCritical, SkillId.Harvest), (Cull, SkillId.Harvest), (Rot, Plague)]),
            Ascendancy.Raider => new(path, [.. venom, Duelist, .. reserve],
                [DoubleStrike, SkillId.Harvest, SteelStrike],
                [(Rot, DoubleStrike), (Leech, DoubleStrike), (OnKill, SkillId.Harvest), (Echo, SteelStrike), (Thrift, SteelStrike)]),
            Ascendancy.Trickster => new(path, [.. venom, .. reserve],
                [DoubleStrike, SkillId.Harvest, Plague],
                [(Rot, DoubleStrike), (Cull, SkillId.Harvest), (OnGuard, SkillId.Harvest), (Echo, Plague), (Thrift, Plague)]),
            Ascendancy.Elementalist => new(path, [.. magic, .. reserve],
                [FireBall, SkillId.Storm, Lance],
                [(Echo, FireBall), (Thrift, FireBall), (OnGuard, SkillId.Storm), (OnKill, Lance), (Cull, Lance)]),
            Ascendancy.Necromancer => new(path, [.. magic, Duration, .. reserve],
                [DoubleStrike, Drain, Plague],
                [(OnCritical, DoubleStrike), (Cull, Drain), (Echo, Plague), (Thrift, Plague)]),
            Ascendancy.Occultist => new(path, [.. magic, Duration, Distill, .. reserve],
                [Drain, SkillId.Harvest, Plague],
                [(OnGuard, Drain), (Cull, SkillId.Harvest), (Echo, Plague), (Thrift, Plague)]),
            _ => throw new ArgumentOutOfRangeException(nameof(path))
        };
    }
}
