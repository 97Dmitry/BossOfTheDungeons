using BossOfTheDungeons.Domain.Abilities;
using BossOfTheDungeons.Domain.Enemies;
using BossOfTheDungeons.Domain.Heroes;

namespace BossOfTheDungeons.Desktop.Rendering.Ranged;

// Spell identity comes from the actual action, never from a tint or a status
// roll. For example, a resisted ignition still has the same casting motion.
internal readonly record struct RangedMotion(float Wind, float Flight, float Recovery, float Interval = .28f)
{
    internal static RangedArt Player(CharacterClassEnum hero, SkillId skill) => skill switch
    {
        SkillId.Basic => hero switch
        {
            CharacterClassEnum.Ranger => RangedArt.Arrow,
            CharacterClassEnum.ShadowMage => RangedArt.Shadow,
            CharacterClassEnum.Mage => RangedArt.Arcane,
            _ => RangedArt.None
        },
        SkillId.Pin => RangedArt.Pin,
        SkillId.Volley => RangedArt.Volley,
        SkillId.Needles => RangedArt.Needles,
        SkillId.FireBall => RangedArt.Fireball,
        SkillId.Crucible => RangedArt.Crucible,
        SkillId.Cauterize => RangedArt.Cauterize,
        SkillId.EmberWard => RangedArt.EmberWard,
        SkillId.Storm => RangedArt.Storm,
        SkillId.Lance => RangedArt.Lance,
        SkillId.Sparks => RangedArt.Sparks,
        SkillId.Overtone => RangedArt.Overtone,
        SkillId.Vespers => RangedArt.Vespers,
        SkillId.Requiem => RangedArt.Requiem,
        SkillId.Sanctuary => RangedArt.Sanctuary,
        SkillId.Drain => RangedArt.Drain,
        SkillId.Hex => RangedArt.Hex,
        SkillId.Nightfall => RangedArt.Nightfall,
        SkillId.Plague => RangedArt.Plague,
        SkillId.Smoke => RangedArt.Smoke,
        SkillId.Web => RangedArt.Web,
        SkillId.Fetters => RangedArt.Fetters,
        SkillId.Slow => RangedArt.Slow,
        SkillId.HeavyAir => RangedArt.HeavyAir,
        _ => RangedArt.None
    };

    internal static RangedArt Enemy(EnemyKind enemy, Move? move) => move switch
    {
        Move.GlassHail => RangedArt.GlassHail,
        Move.Strike or Move.Bleed when enemy == EnemyKind.Roy => RangedArt.Arrow,
        Move.Strike or Move.Bleed or Move.Fracture or null => RangedArt.Arcane,
        Move.Burn => RangedArt.Breath,
        Move.Flare => RangedArt.Flare,
        Move.Cast => RangedArt.Forge,
        Move.Shock => RangedArt.Shock,
        Move.Toll => RangedArt.Toll,
        Move.Poison => RangedArt.Poison,
        Move.Siphon => RangedArt.Siphon,
        Move.Bloom => RangedArt.Bloom,
        Move.Eclipse => RangedArt.Eclipse,
        Move.Oblivion => RangedArt.Oblivion,
        Move.Exile => RangedArt.Exile,
        Move.Slow => RangedArt.Slow,
        Move.Collect => RangedArt.Collect,
        _ => RangedArt.None
    };

    internal static RangedMotion Timing(RangedArt art, int distance)
    {
        float gap = Math.Min(1, distance / 1050f);
        return art switch
        {
            RangedArt.None => default,
            RangedArt.Arrow => new(.39f, .18f + .22f * gap, .34f),
            RangedArt.Pin => new(.50f, .18f + .19f * gap, .41f),
            RangedArt.Volley or RangedArt.GlassHail => new(.43f, .39f + .24f * gap, .43f),
            RangedArt.Needles => new(.32f, .15f + .19f * gap, .32f, .19f),
            RangedArt.Fireball => new(.48f, .36f + .28f * gap, .49f),
            RangedArt.Breath or RangedArt.Cauterize => new(.35f, .27f + .24f * gap, .43f),
            RangedArt.Flare or RangedArt.Crucible or RangedArt.Forge or RangedArt.EmberWard => new(.43f, .54f, .48f),
            RangedArt.Storm or RangedArt.Shock => new(.47f, .34f, .42f),
            RangedArt.Lance or RangedArt.Sparks => new(.41f, .23f + .19f * gap, .37f),
            RangedArt.Drain or RangedArt.Siphon or RangedArt.Collect => new(.36f, .32f + .13f * gap, .55f),
            RangedArt.Eclipse or RangedArt.Oblivion or RangedArt.Sanctuary or RangedArt.Nightfall or
                RangedArt.Exile or RangedArt.Bloom or RangedArt.Requiem => new(.49f, .55f, .49f),
            RangedArt.Smoke or RangedArt.Plague or RangedArt.Web or RangedArt.Fetters => new(.33f, .56f, .44f),
            RangedArt.Slow or RangedArt.HeavyAir => new(.36f, .48f, .43f),
            RangedArt.Vespers or RangedArt.Overtone or RangedArt.Toll => new(.41f, .54f, .42f),
            RangedArt.Arcane or RangedArt.Shadow or RangedArt.Hex or RangedArt.Poison => new(.35f, .24f + .23f * gap, .37f),
            _ => throw new ArgumentOutOfRangeException(nameof(art))
        };
    }
}
