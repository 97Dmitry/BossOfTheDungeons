using static BossOfTheDungeons.Domain.Abilities.Support;
using static BossOfTheDungeons.Domain.Heroes.Talent;
using D = BossOfTheDungeons.Domain.Heroes.Discipline;

namespace BossOfTheDungeons.Tests.Simulation;

internal static class ClassBuilds
{
    // Eight points at identical levels. Compare a general-purpose build from
    // the first six groups with three groups chosen for the same loadout.
    public static Talent[] Shared(CharacterClassEnum kind)
    {
        var first = Skill.Get(Archetypes.For(kind).First);
        // Shatter's penalty on unfractured enemies makes it a poor control for casters.
        return Order([Agility, Precision, Ambush, Might], [Edge, Crusher, Alchemy, Talent.Harvest],
            [Duration, Talent.Storm, Bastion, first.Type == DamageType.PhysicalDamage ? Shatter : Overload]);
    }

    private static Talent[] Order(Talent[] first, Talent[] second, Talent[] style) =>
    [
        Vigor, .. first, Plates, Shelter, Blood, .. second, Insight, Reservoir,
        Blight, Venom, .. style
    ];

    // Keep the class loadout and the last fifteen purchases fixed while comparing
    // all four routes through a group in the starting area.
    public static IEnumerable<Build> AreaPlans(TalentArea area)
    {
        var baseline = For(area.Class, Talents.Paths(area.Class)[0]);
        foreach (var group in area.Branches.Skip(4))
            foreach (var focus in new[] { group.Focus, group.OtherFocus })
                foreach (var key in new[] { group.Keystone, group.OtherKeystone })
                    yield return baseline with
                    {
                        Priorities = [Vigor, group.Root, group.Junction, focus, key, .. baseline.Priorities[5..]]
                    };
    }

    public static Build For(CharacterClassEnum kind, Ascendancy path)
    {
        var profile = Archetypes.For(kind);
        Build Plan((Talent, Talent) first, (Talent, Talent) second, (Talent, Talent) style,
            (Support, Support) primary, (Support, Support) secondary, SkillId third, Support extra,
            Discipline[] pathOrder, Aura aura = Aura.None)
        {
            static Talent[] Pick((Talent Focus, Talent Keystone) choice)
            {
                var branch = Talents.Branches.Single(b => b.Nodes.Contains(choice.Focus));
                return [branch.Root, branch.Junction, choice.Focus, choice.Keystone];
            }
            return new Build(path, Order(Pick(first), Pick(second), Pick(style)),
                [profile.First, profile.Second, third],
                [(primary.Item1, profile.First), (primary.Item2, profile.First),
                 (secondary.Item1, profile.Second), (secondary.Item2, profile.Second), (extra, third)],
                aura, pathOrder);
        }

        return path switch
        {
            Ascendancy.Berserker => Plan((DeepBite, GreatCut), (RedFangs, PowderKeg), (HeavyGuard, GiantSlayer),
                (Echo, BloodPrice), (OnGuard, Thrift), SkillId.Drain, Cull, [D.BloodOath, D.Bloodlust, D.Frenzy, D.LastWall]),
            Ascendancy.Guardian => Plan((SteelGrip, HalfSword), (BroadGuard, Chasm), (ShieldLine, Retribution),
                (Leech, Cull), (OnGuard, Thrift), SkillId.Drain, Breach, [D.ThunderGuard, D.Shelter, D.Mirror, D.Discharge]),
            Ascendancy.Inquisitor => Plan((Envenom, BlackSap), (BlackVeil, Solstice), (ReflexWard, Rejoinder),
                (Confluence, Contagion), (Echo, Thrift), SkillId.Lance, OnGuard, [D.Judgment, D.Verdict, D.Stigma, D.Penance]),

            Ascendancy.Assassin => Plan((QuickHands, ThirdFang), (DeepBite, GreatCut), (SteadyAim, KillZone),
                (Fortify, Thrift), (OnCritical, Breach), SkillId.Storm, OnGuard, [D.Incision, D.Clarity, D.Bounty, D.Execute]),
            Ascendancy.Raider => Plan((Silk, FollowThrough), (OpenVeins, TwinDrain), (BlackVeil, DarkSustenance),
                (BloodPrice, Fortify), (Cull, Confluence), SkillId.Plague, OnGuard, [D.LiveWire, D.Weave, D.Relentless, D.Paired]),
            Ascendancy.Trickster => Plan((Silk, ThirdFang), (Envenom, BlackSap), (BlackVeil, DarkSustenance),
                (Rot, Thrift), (OnGuard, Cull), SkillId.Plague, Echo, [D.Lingering, D.Erosion, D.Shroud, D.FalseTrail]),

            Ascendancy.Elementalist => Plan((FireWick, FireLance), (Capacitor, Cloudburst), (GlassShell, Beacon),
                (Echo, Thrift), (OnGuard, Confluence), SkillId.Lance, Cull, [D.Thunder, D.HeatExchange, D.Plasma, D.Wildfire]),
            Ascendancy.Necromancer => Plan((FireWick, Pyre), (StormShield, SpellPierce), (WardFocus, Beacon),
                (Contagion, Echo), (Thrift, OnCritical), SkillId.Plague, Rot, [D.Infection, D.Tithe, D.Detonation, D.SoulDrain]),
            Ascendancy.Occultist => Plan((FireTrail, Pyre), (NightWard, HollowMoon), (Mercy, Grounding),
                (Rot, Thrift), (OnGuard, Confluence), SkillId.Plague, Echo, [D.BlackFlame, D.Hex, D.BlackRite, D.Void]),

            Ascendancy.Alchemist => Plan((Envenom, BlackSap), (NightWard, HollowMoon), (BlackVeil, DarkSustenance),
                (Rot, Echo), (OnGuard, Thrift), SkillId.Harvest, Confluence, [D.Concentrate, D.Panacea, D.Solvent, D.Distillation]),
            Ascendancy.EclipseWeaver => Plan((Whisper, SoulSeal), (VeinTap, Solstice), (WardFocus, Beacon),
                (Fan, BloodPrice), (Echo, Confluence), SkillId.Lance, OnGuard, [D.AstralBody, D.Starlight, D.NightSun, D.Afterglow]),
            Ascendancy.VoidCaller => Plan((Whisper, HollowMoon), (Refraction, Fusion), (WardFocus, Beacon),
                (Echo, Thrift), (OnGuard, Confluence), SkillId.Storm, Breach, [D.Oblivion, D.DuskHarvest, D.RendVeil, D.DarkExchange]),

            Ascendancy.Breaker => Plan((Scavenger, Splinter), (CheapSweep, Chasm), (SteelGrip, GreatCut),
                (Echo, Thrift), (OnGuard, Leech), SkillId.Plague, Rot, [D.Quake, D.IronTeeth, D.Ruins, D.Rampart]),
            Ascendancy.Corsair => Plan((DeepBite, GreatCut), (BroadGuard, Chasm), (RedFangs, PowderKeg),
                (OnCritical, Fortify), (Thrift, Echo), SkillId.Drain, Cull, [D.Bloodguard, D.Broadside, D.Plunder, D.SeaWolf]),
            Ascendancy.Swashbuckler => Plan((Sidestep, Cadence), (QuickCut, Isolation), (Rust, Board),
                (Leech, Echo), (Thrift, OnCritical), SkillId.Drain, OnGuard, [D.Backstep, D.Razor, D.Clinch, D.Feint]),

            Ascendancy.Pickpocket => Plan((DeepBite, GreatCut), (Silk, FollowThrough), (RedFangs, BloodTrail),
                (Confluence, Fortify), (Echo, Thrift), SkillId.Storm, OnGuard, [D.Scrape, D.Fingers, D.Reserve, D.Escape]),
            Ascendancy.Arsonist => Plan((FireWick, FireLance), (Scorch, KindledLife), (Economy, Isolation),
                (Echo, Confluence), (OnGuard, Thrift), SkillId.Drain, Breach, [D.Torch, D.Oil, D.Fumes, D.AshMantle]),
            Ascendancy.Acrobat => Plan((WardFocus, Beacon), (QuickHands, FollowThrough), (Scoundrel, Smokescreen),
                (OnCritical, Thrift), (Echo, Fortify), SkillId.Drain, Cull, [D.FanKnives, D.Dance, D.Rebound, D.Grasp]),

            Ascendancy.Templar => Plan((GoldenEdge, SunHammer), (GlassShell, Beacon), (ShieldLine, Retribution),
                (Echo, Thrift), (OnGuard, Fortify), SkillId.Lance, Cull, [D.ArmorOfLight, D.ShieldVow, D.Reprisal, D.Providence]),
            Ascendancy.Justicar => Plan((Talent.Prayer, SunHammer), (Flux, Spectrum), (Mercy, Grounding),
                (Echo, Confluence), (Thrift, OnGuard), SkillId.Lance, Breach, [D.Chains, D.Inquest, D.Exalt, D.Sentence]),
            Ascendancy.Cantor => Plan((Talent.Prayer, SunHammer), (ReflexWard, Rejoinder), (Meditation, SecondWind),
                (OnGuard, Echo), (Thrift, Fortify), SkillId.Lance, Cull, [D.Choir, D.Liturgy, D.FireHymn, D.Chord], Aura.Ward),

            Ascendancy.Marksman => Plan((DeepBite, GreatCut), (Economy, Isolation), (SteadyAim, KillZone),
                (Echo, Fortify), (Contagion, Thrift), SkillId.Storm, OnGuard, [D.FirstBlood, D.EagleEye, D.Heartshot, D.Bolt]),
            Ascendancy.Falconer => Plan((BroadGuard, Chasm), (DeepBite, GreatCut), (SteadyAim, KillZone),
                (Fan, Thrift), (BloodPrice, Leech), SkillId.Drain, OnGuard, [D.Kite, D.Crosswind, D.Talons, D.Roundup]),
            Ascendancy.Trapper => Plan((Envenom, Twinsign), (BlackVeil, DarkSustenance), (DeepBite, GreatCut),
                (Rot, Echo), (OnGuard, Thrift), SkillId.Harvest, Cull, [D.Snare, D.Toxic, D.VenomTrail, D.Antidote]),
            _ => throw new ArgumentOutOfRangeException(nameof(path))
        };
    }
}
