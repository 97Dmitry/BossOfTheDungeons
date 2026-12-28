using static BossOfTheDungeons.Skills.Support;
using static BossOfTheDungeons.Units.Talent;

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

    public static Build For(CharacterClassEnum kind, Ascendancy path)
    {
        var profile = Archetypes.For(kind);
        Build Plan((Talent, Talent) first, (Talent, Talent) second, (Talent, Talent) style,
            (Support, Support) primary, (Support, Support) secondary, SkillId third, Support extra,
            Discipline school, Discipline mastery, Aura aura = Aura.None)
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
                aura, school, mastery);
        }

        return path switch
        {
            Ascendancy.Berserker => Plan((DeepBite, GreatCut), (RedFangs, PowderKeg), (HeavyGuard, GiantSlayer),
                (Echo, BloodPrice), (OnGuard, Thrift), SkillId.Drain, Cull, Discipline.BloodOath, Discipline.Feast),
            Ascendancy.Guardian => Plan((SteelGrip, HalfSword), (BroadGuard, Chasm), (ShieldLine, Retribution),
                (Leech, Cull), (OnGuard, Thrift), SkillId.Drain, Breach, Discipline.ShieldBash, Discipline.Mirror),
            Ascendancy.Inquisitor => Plan((Envenom, BlackSap), (BlackVeil, Solstice), (ReflexWard, Rejoinder),
                (Confluence, Contagion), (Echo, Thrift), SkillId.Lance, OnGuard, Discipline.Judgment, Discipline.Verdict),

            Ascendancy.Assassin => Plan((QuickHands, ThirdFang), (Envenom, BlackSap), (ReflexDrain, Rejoinder),
                (Fan, Leech), (OnCritical, Breach), SkillId.Plague, Rot, Discipline.Clarity, Discipline.Execute),
            Ascendancy.Raider => Plan((Silk, FollowThrough), (OpenVeins, TwinDrain), (Counterbeat, Syncopation),
                (BloodPrice, Leech), (Cull, Confluence), SkillId.Plague, OnGuard, Discipline.Weave, Discipline.Slipstream),
            Ascendancy.Trickster => Plan((Silk, ThirdFang), (Envenom, BlackSap), (BlackVeil, DarkSustenance),
                (Rot, Thrift), (OnGuard, Cull), SkillId.Plague, Echo, Discipline.Lingering, Discipline.VenomBlade),

            Ascendancy.Elementalist => Plan((FireWick, FireLance), (Capacitor, Cloudburst), (GlassShell, Beacon),
                (Echo, Thrift), (OnGuard, Confluence), SkillId.Lance, Cull, Discipline.Thunder, Discipline.Prism),
            Ascendancy.Necromancer => Plan((FireWick, Pyre), (StormShield, SpellPierce), (Ionize, HighTide),
                (Contagion, Echo), (Thrift, OnCritical), SkillId.Plague, Rot, Discipline.Infection, Discipline.Detonation),
            Ascendancy.Occultist => Plan((FireTrail, Pyre), (NightWard, HollowMoon), (Mercy, Grounding),
                (Rot, Thrift), (OnGuard, Confluence), SkillId.Plague, Echo, Discipline.BlackFlame, Discipline.Torment),

            Ascendancy.Alchemist => Plan((Envenom, BlackSap), (NightWard, HollowMoon), (BlackVeil, DarkSustenance),
                (Rot, Echo), (OnGuard, Thrift), SkillId.Harvest, Confluence, Discipline.Solvent, Discipline.Panacea),
            Ascendancy.EclipseWeaver => Plan((Whisper, SoulSeal), (VeinTap, Solstice), (Meditation, HighTide),
                (Fan, BloodPrice), (Echo, Confluence), SkillId.Lance, OnGuard, Discipline.Starlight, Discipline.NightSun),
            Ascendancy.VoidCaller => Plan((Whisper, HollowMoon), (Refraction, Fusion), (WardFocus, Beacon),
                (Echo, Thrift), (OnGuard, Confluence), SkillId.Storm, Breach, Discipline.DuskHarvest, Discipline.RendVeil),

            Ascendancy.Breaker => Plan((Scavenger, Splinter), (CheapSweep, Chasm), (SteelGrip, GreatCut),
                (Echo, Thrift), (OnGuard, Leech), SkillId.Plague, Rot, Discipline.Battering, Discipline.Ruins),
            Ascendancy.Corsair => Plan((DeepBite, GreatCut), (BroadGuard, Chasm), (RedFangs, PowderKeg),
                (OnCritical, Fortify), (Thrift, Echo), SkillId.Drain, Cull, Discipline.Bloodguard, Discipline.Broadside),
            Ascendancy.Swashbuckler => Plan((Sidestep, Cadence), (QuickCut, Isolation), (Rust, Board),
                (Leech, BloodPrice), (Thrift, OnCritical), SkillId.Drain, OnGuard, Discipline.Backstep, Discipline.Clinch),

            Ascendancy.Pickpocket => Plan((Envenom, BlackSap), (CheapSweep, WindTunnel), (Bread, Smokescreen),
                (Leech, Breach), (Echo, Thrift), SkillId.Drain, OnGuard, Discipline.Scrape, Discipline.Fingers),
            Ascendancy.Arsonist => Plan((FireWick, Pyre), (Scorch, KindledLife), (Bread, EmptyWell),
                (Kindling, Leech), (Rot, Echo), SkillId.Harvest, OnGuard, Discipline.Torch, Discipline.Oil),
            Ascendancy.Acrobat => Plan((WardFocus, Beacon), (QuickHands, FollowThrough), (Scoundrel, Smokescreen),
                (OnCritical, Thrift), (Echo, Fortify), SkillId.Drain, Cull, Discipline.FanKnives, Discipline.Dance),

            Ascendancy.Templar => Plan((GoldenEdge, SunHammer), (GlassShell, LastBastion), (ShieldLine, Retribution),
                (Echo, Thrift), (OnGuard, Fortify), SkillId.Lance, Cull, Discipline.ArmorOfLight, Discipline.Reprisal),
            Ascendancy.Justicar => Plan((Prayer, SunHammer), (Flux, Spectrum), (Mercy, Grounding),
                (Echo, Confluence), (Thrift, OnGuard), SkillId.Lance, Breach, Discipline.Chains, Discipline.Exalt),
            Ascendancy.Cantor => Plan((Prayer, SunHammer), (ReflexWard, Rejoinder), (Meditation, SecondWind),
                (OnGuard, Echo), (Thrift, Fortify), SkillId.Lance, Cull, Discipline.Choir, Discipline.Liturgy, Aura.Ward),

            Ascendancy.Marksman => Plan((Economy, Isolation), (CheapSweep, Chasm), (SteadyAim, KillZone),
                (Leech, Thrift), (OnGuard, Contagion), SkillId.Drain, Cull, Discipline.EagleEye, Discipline.Heartshot),
            Ascendancy.Falconer => Plan((BroadGuard, WindTunnel), (RedFangs, BloodTrail), (Camouflage, Sniper),
                (Fan, Thrift), (BloodPrice, Leech), SkillId.Drain, OnGuard, Discipline.Kite, Discipline.Hunt),
            Ascendancy.Trapper => Plan((Envenom, Twinsign), (RedFangs, PowderKeg), (SteadyAim, KillZone),
                (Rot, Echo), (OnGuard, Thrift), SkillId.Harvest, Cull, Discipline.Snare, Discipline.Toxic),
            _ => throw new ArgumentOutOfRangeException(nameof(path))
        };
    }
}
