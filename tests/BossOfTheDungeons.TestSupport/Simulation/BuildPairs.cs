using static BossOfTheDungeons.Domain.Abilities.Support;
using D = BossOfTheDungeons.Domain.Heroes.Discipline;

namespace BossOfTheDungeons.Tests.Simulation;

// Each tactic names the effect to remove in the paired battle, not a bonus to the bot's score.
internal sealed record Tactic(Build Plan, Discipline Key);

internal static class BuildPairs
{
    public static Talent[] WithInitiative(Build plan, bool haste) =>
        [.. plan.Priorities[..16], Talent.Fleet, Talent.SteadyStride, Talent.LightStep,
            haste ? Talent.Haste : Talent.LingeringChill];

    // Keep the defining discipline and skill bar, but budget for hits before
    // the first action. These legal alternatives require neither speed nor a rare drop.
    public static (Tactic A, Tactic B) For(CharacterClassEnum kind, Ascendancy path)
    {
        var (a, b) = Templates(kind, path);
        var shared = ClassBuilds.Shared(kind);
        var original = ClassBuilds.For(kind, path);
        Talent[] durable = [.. shared[..8], .. original.Priorities[8..16],
            Talent.Duration, Talent.Storm, Talent.Bastion, Talent.Overload];
        Tactic Prepare(Tactic tactic) => tactic with
        {
            Plan = tactic.Key switch
            {
                D.Stigma or D.Detonation or D.VenomTrail => tactic.Plan with { Priorities = durable },
                D.Distillation or D.AshMantle => tactic.Plan with { Priorities = durable, Aura = Aura.Ward },
                D.Absence => tactic.Plan with
                {
                    Priorities = durable,
                    Aura = Aura.Ward,
                    Links = [(Echo, SkillId.Hex), (Thrift, SkillId.Hex), (OnGuard, SkillId.Nightfall),
                        (Fortify, SkillId.Nightfall), (Cull, SkillId.Lance)]
                },
                D.Corona => tactic.Plan with
                {
                    Priorities = durable,
                    Aura = Aura.Ward,
                    Links = [(Echo, SkillId.Hex), (Thrift, SkillId.Hex), (OnGuard, SkillId.Nightfall),
                        (Fortify, SkillId.Nightfall), (Cull, SkillId.Storm)]
                },
                D.RendVeil => tactic.Plan with { Aura = Aura.Ward },
                D.Chord or D.Exalt => tactic.Plan with
                {
                    Priorities = tactic.Key == D.Chord ? durable : tactic.Plan.Priorities,
                    Aura = Aura.Ward,
                    Links = [(OnGuard, SkillId.Smite), (Echo, SkillId.Smite), (Thrift, SkillId.Sanctuary),
                        (Fortify, SkillId.Sanctuary), (Cull, SkillId.FireBall)]
                },
                D.Clinch => tactic.Plan with { Priorities = shared },
                _ => tactic.Plan
            }
        };
        return (Prepare(a), Prepare(b));
    }

    private static (Tactic A, Tactic B) Templates(CharacterClassEnum kind, Ascendancy path)
    {
        var original = ClassBuilds.For(kind, path);
        var general = original with { Priorities = ClassBuilds.Shared(kind) };
        // Shared's Shatter needs Crusher, which these paths did not buy.
        Build Bastion(Build opening, Talent last = Talent.Alchemy) => original with
        {
            Priorities = [.. opening.Priorities[..8], .. original.Priorities[8..16],
                Talent.Duration, Talent.Storm, Talent.Bastion, last]
        };

        Build Bar(Build source, (Support, Support) first, (Support, Support) second, SkillId third, Support extra)
        {
            var x = source.Skills[0];
            var y = source.Skills[1];
            return source with
            {
                Skills = [x, y, third],
                Links = [(first.Item1, x), (first.Item2, x), (second.Item1, y), (second.Item2, y), (extra, third)]
            };
        }

        static Tactic Use(Build plan, Discipline key, params Discipline[] order) =>
            new(order.Length == 0 ? plan : plan with { PathOrder = order }, key);

        return path switch
        {
            Ascendancy.Berserker => (
                Use(original, D.BloodOath, D.BloodOath, D.LastWall, D.Rend, D.Feast),
                Use(Bar(general, (Echo, Thrift), (Leech, Cull), SkillId.Drain, OnGuard),
                    D.Bloodlust, D.Rend, D.Bloodlust, D.Frenzy, D.Feast)),
            Ascendancy.Guardian => (
                Use(Bar(general, (Echo, Thrift), (OnGuard, Fortify), SkillId.Drain, Cull),
                    D.Counter, D.ShieldBash, D.Counter, D.Shelter, D.ThunderGuard),
                Use(Bastion(original), D.Discharge)),
            Ascendancy.Inquisitor => (
                Use(Bar(original, (Kindling, Echo), (OnGuard, Thrift), SkillId.Lance, Confluence), D.Stigma),
                Use(Bar(general, (Echo, Leech), (Thrift, Confluence), SkillId.Storm, OnGuard),
                    D.Condemn, D.Judgment, D.Indictment, D.Condemn, D.Verdict)),

            Ascendancy.Assassin => (
                Use(Bar(general, (Fan, Thrift), (OnCritical, Confluence), SkillId.SteelStrike, Echo),
                    D.AmbushPoison, D.AmbushPoison, D.Incision, D.Retreat, D.Bounty),
                Use(original, D.Execute)),
            Ascendancy.Raider => (
                Use(original, D.Weave),
                Use(Bar(general, (Rot, Thrift), (OnCritical, Confluence), SkillId.Plague, Echo),
                    D.Cycle, D.Cycle, D.LiveWire, D.Slipstream, D.Relentless)),
            Ascendancy.Trickster => (
                Use(Bar(general, (Rot, Thrift), (OnGuard, Cull), SkillId.SteelStrike, Echo),
                    D.VenomBlade, D.Lingering, D.VenomBlade, D.Erosion, D.FalseTrail),
                Use(Bastion(original) with { Aura = Aura.Ward }, D.Shroud,
                    D.Erosion, D.Shroud, D.FalseTrail, D.Siphon)),

            Ascendancy.Elementalist => (
                Use(Bar(original, (Echo, Thrift), (Fortify, OnCritical), SkillId.Lance, Cull),
                    D.Wildfire, D.Thunder, D.Wildfire, D.Kindle, D.Prism),
                Use(Bar(general, (Echo, Confluence), (OnGuard, Thrift), SkillId.Lance, Leech),
                    D.Plasma, D.HeatExchange, D.Plasma, D.Thunder, D.Kindle)),
            Ascendancy.Necromancer => (
                Use(original, D.Detonation),
                Use(Bar(Bastion(general, Talent.Overload), (Echo, Contagion), (Thrift, OnGuard), SkillId.Plague, Rot),
                    D.BoneArmor, D.Pestilence, D.BoneArmor, D.Infection, D.SoulDrain)),
            Ascendancy.Occultist => (
                Use(Bastion(original, Talent.Overload), D.Torment, D.Blight, D.Torment, D.Hex, D.BlackRite),
                Use(Bar(Bastion(general, Talent.Overload) with { Aura = Aura.Miasma },
                        (Echo, Fortify), (OnGuard, Thrift), SkillId.Plague, Rot),
                    D.Void, D.BlackFlame, D.Void, D.Hex, D.BlackRite)),

            Ascendancy.Alchemist => (
                Use(original, D.Distillation),
                Use(Bar(Bastion(original, Talent.Overload), (Rot, Echo), (Thrift, Confluence), SkillId.Sunder, OnGuard),
                    D.Caustic, D.Reagent, D.Caustic, D.Concentrate, D.Panacea)),
            Ascendancy.EclipseWeaver => (
                Use(original, D.Absence, D.AstralBody, D.Absence, D.Starlight, D.NightSun),
                Use(Bar(Bastion(original, Talent.Overload), (Echo, Confluence), (Thrift, Leech), SkillId.Storm, OnGuard),
                    D.Corona, D.Afterglow, D.Corona, D.Starlight, D.NightSun)),
            Ascendancy.VoidCaller => (
                Use(original, D.RendVeil),
                Use(Bar(Bastion(original, Talent.Overload), (Echo, Fortify), (Thrift, Confluence), SkillId.Storm, OnGuard),
                    D.NullBlade, D.NullBlade, D.GraveTide, D.Oblivion, D.DarkExchange)),

            Ascendancy.Breaker => (
                Use(Bar(general, (Echo, Thrift), (OnGuard, Leech), SkillId.Plague, Rot),
                    D.Pulse, D.Battering, D.Pulse, D.Quake, D.Rampart),
                Use(original, D.Ruins)),
            Ascendancy.Corsair => (
                Use(original, D.Plunder),
                Use(Bar(general, (OnCritical, Fortify), (Echo, Thrift), SkillId.SteelStrike, Leech),
                    D.BlackFlag, D.Boarding, D.BlackFlag, D.Bloodguard, D.Broadside)),
            Ascendancy.Swashbuckler => (
                Use(original, D.Clinch),
                Use(Bar(general, (Echo, Leech), (Thrift, Fortify), SkillId.Drain, OnGuard),
                    D.Flourish, D.Backstep, D.Lunge, D.Flourish, D.Feint)),

            Ascendancy.Pickpocket => (
                Use(original, D.Fingers, D.Scrape, D.Fingers, D.TaintedGold, D.EasyPrey),
                Use(Bar(general with { Aura = Aura.Miasma }, (Echo, Cull), (Rot, Fortify), SkillId.Storm, OnGuard),
                    D.Escape, D.Reserve, D.Escape, D.TaintedGold, D.EasyPrey)),
            Ascendancy.Arsonist => (
                Use(general, D.SmokeBlast, D.Torch, D.Oil, D.SmokeBlast, D.Gleam),
                Use(Bar(original, (Kindling, Echo), (Rot, Thrift), SkillId.FireBall, OnGuard),
                    D.AshMantle, D.Torch, D.Fumes, D.AshMantle, D.Oil)),
            Ascendancy.Acrobat => (
                Use(Bar(general, (Echo, Thrift), (OnGuard, Fortify), SkillId.SteelStrike, Leech),
                    D.Tumble, D.Balance, D.Tumble, D.FanKnives, D.Rebound),
                Use(Bastion(general), D.Dance)),

            Ascendancy.Templar => (
                Use(original, D.Reprisal),
                Use(Bar(general with { Aura = Aura.Ward }, (Echo, Leech), (Thrift, Fortify), SkillId.Lance, OnGuard),
                    D.Vigil, D.ArmorOfLight, D.SacredSeal, D.Vigil, D.Providence)),
            Ascendancy.Justicar => (
                Use(Bar(original, (Echo, Confluence), (Thrift, Leech), SkillId.FireBall, OnGuard),
                    D.Exalt, D.Chains, D.Exalt, D.Penalty, D.Fervor),
                Use(Bar(original with { Priorities = [.. general.Priorities[..8], .. original.Priorities[8..]] },
                        (Echo, Thrift), (Fortify, OnGuard), SkillId.Lance, Confluence),
                    D.Sentence, D.Inquest, D.Sentence, D.Penalty, D.Fervor)),
            Ascendancy.Cantor => (
                Use(original, D.Liturgy, D.Choir, D.Liturgy, D.Refrain, D.Harmonize),
                Use(Bar(original with { Aura = Aura.Miasma },
                         (Echo, Thrift), (OnGuard, Fortify), SkillId.FireBall, Rot),
                    D.Chord, D.FireHymn, D.Chord, D.Choir, D.Refrain)),

            Ascendancy.Marksman => (
                Use(original, D.Bolt, D.EagleEye, D.Bolt, D.WeakSpot, D.ThroughShot),
                Use(Bar(general, (Echo, Leech), (Thrift, Fortify), SkillId.Storm, OnGuard),
                    D.FirstBlood, D.FirstBlood, D.Heartshot, D.WeakSpot, D.ThroughShot)),
            Ascendancy.Falconer => (
                Use(Bar(general, (Echo, Thrift), (Fortify, Cull), SkillId.Drain, OnGuard),
                    D.Swift, D.Kite, D.Crosswind, D.Swift, D.Hunt),
                Use(original, D.Roundup)),
            Ascendancy.Trapper => (
                Use(original, D.VenomTrail, D.Snare, D.Toxic, D.VenomTrail, D.Serration),
                Use(Bar(Bastion(general), (Rot, Echo), (Thrift, Fortify), SkillId.Plague, OnGuard),
                    D.Antidote, D.Snare, D.Toxic, D.VenomTrail, D.Antidote)),
            _ => throw new ArgumentOutOfRangeException(nameof(path))
        };
    }
}
