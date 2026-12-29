using static BossOfTheDungeons.Domain.Abilities.SkillId;
using static BossOfTheDungeons.Domain.Abilities.Support;

namespace BossOfTheDungeons.Tests.Simulation;

// Only change choices after EnterEcho. All variants keep the same hero, talents and active skills.
internal sealed record EchoPlan((Support Support, SkillId Skill)[]? Links = null,
    Infusion Infusion = Infusion.None, bool Scout = false, ContractKind? Contract = null, bool Craft = false,
    (Support Support, SkillId Skill)[]? HallLinks = null, bool Interrupt = false)
{
    public static EchoPlan For(Ascendancy path) => path switch
    {
        Ascendancy.Trickster => new(
            [(Leech, DoubleStrike), (Cull, DoubleStrike), (OnGuard, Harvest), (Thrift, Harvest),
                (Echo, Plague), (Rot, Plague)], Infusion.Chime, true),
        Ascendancy.Assassin => new(
            [(Leech, DoubleStrike), (Cull, DoubleStrike), (OnCritical, Harvest), (Thrift, Harvest),
                (Echo, Plague), (Rot, Plague)], Infusion.Chime, true),
        Ascendancy.Elementalist => new(
            [(Echo, FireBall), (Leech, FireBall), (OnGuard, Storm), (Thrift, Storm),
                (Brutality, Lance), (Cull, Lance)], Infusion.Ash, true),
        _ => throw new ArgumentOutOfRangeException(nameof(path))
    };
}
