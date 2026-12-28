using static BossOfTheDungeons.Skills.Support;
using static BossOfTheDungeons.Units.Talent;

namespace BossOfTheDungeons.Tests.Simulation;

internal static class ClassBuilds
{
    // Eight points are identical and taken at the same levels. The other twelve can
    // complete either three personal branches or investments in the shared ring.
    public static Talent[] Shared(CharacterClassEnum kind)
    {
        var first = Skill.Get(Archetypes.For(kind).First);
        // Shatter's penalty on unfractured enemies makes it a poor control for casters.
        return Order([Agility, Precision, Ambush, Might], [Edge, Crusher, Alchemy, Talent.Harvest],
            [Duration, Talent.Storm, Bastion, first.Type == DamageType.PhysicalDamage ? Shatter : Overload]);
    }

    private static Talent[] Order(Talent[] first, Talent[] second, Talent[] style) =>
    [
        Vigor, .. first, Plates, Shelter, .. second, Insight, Reservoir,
        Blood, Blight, Venom, .. style
    ];

    public static Build For(CharacterClassEnum kind, Ascendancy path)
    {
        var profile = Archetypes.For(kind);
        var branches = Talents.Personal(kind);
        Build Plan((Talent, Talent) first, (Talent, Talent) second, (Talent, Talent) style,
            (Support, Support) primary, (Support, Support) secondary, SkillId third, Support extra,
            Discipline school, Discipline mastery, Aura aura = Aura.None)
        {
            Talent[] Pick(int branch, (Talent Focus, Talent Keystone) choice) =>
                [branches[branch].Root, branches[branch].Junction, choice.Focus, choice.Keystone];
            return new Build(path, Order(Pick(0, first), Pick(1, second), Pick(2, style)),
                [profile.First, profile.Second, third],
                [(primary.Item1, profile.First), (primary.Item2, profile.First),
                 (secondary.Item1, profile.Second), (secondary.Item2, profile.Second), (extra, third)],
                aura, school, mastery);
        }

        return path switch
        {
            Ascendancy.Berserker => Plan((DeepBite, GreatCut), (Quake, RivenEarth), (FieldRation, WarDrum),
                (Echo, BloodPrice), (OnGuard, Thrift), SkillId.Drain, Cull, Discipline.BloodOath, Discipline.Feast),
            Ascendancy.Guardian => Plan((SteelGrip, HalfSword), (DustWall, Chasm), (ShieldLine, SecondWind),
                (Leech, Cull), (OnGuard, Thrift), SkillId.Drain, Breach, Discipline.ShieldBash, Discipline.Mirror),
            Ascendancy.Inquisitor => Plan((SteelGrip, GreatCut), (DustWall, Chasm), (ShieldLine, WarDrum),
                (Confluence, Contagion), (Echo, Thrift), SkillId.Lance, OnGuard, Discipline.Judgment, Discipline.Verdict),

            Ascendancy.Assassin => Plan((QuickCut, ThirdFang), (LastCut, BlackReap), (CatStep, BlackSap),
                (Fan, Leech), (OnCritical, Thrift), SkillId.Plague, Rot, Discipline.Clarity, Discipline.Execute),
            Ascendancy.Raider => Plan((Silk, RedFangs), (LastCut, Aftertaste), (Counterbeat, Syncopation),
                (BloodPrice, Leech), (Cull, Confluence), SkillId.Plague, OnGuard, Discipline.Weave, Discipline.Slipstream),
            Ascendancy.Trickster => Plan((Silk, ThirdFang), (SilentCut, Aftertaste), (CatStep, BlackSap),
                (Rot, Thrift), (OnGuard, Cull), SkillId.Plague, Echo, Discipline.Lingering, Discipline.VenomBlade),

            Ascendancy.Elementalist => Plan((FireWick, FireLance), (Capacitor, ChainBolt), (GlassShell, HighTide),
                (Echo, Thrift), (OnGuard, Confluence), SkillId.Lance, Cull, Discipline.Thunder, Discipline.Prism),
            Ascendancy.Necromancer => Plan((FireTrail, Pyre), (StormShield, Cloudburst), (Ionize, Grounding),
                (Contagion, Echo), (Thrift, OnCritical), SkillId.Plague, Rot, Discipline.Infection, Discipline.Detonation),
            Ascendancy.Occultist => Plan((FireTrail, Pyre), (StormShield, Cloudburst), (GlassShell, Grounding),
                (Rot, Thrift), (OnGuard, Confluence), SkillId.Plague, Echo, Discipline.BlackFlame, Discipline.Torment),

            Ascendancy.Alchemist => Plan((LastingHex, Twinsign), (QuietNight, EndlessNight), (BlackVeil, DarkSustenance),
                (Rot, Echo), (OnGuard, Thrift), SkillId.Harvest, Confluence, Discipline.Solvent, Discipline.Panacea),
            Ascendancy.EclipseWeaver => Plan((Whisper, SoulSeal), (Starfall, Solstice), (Meditation, HollowMoon),
                (Fan, BloodPrice), (Echo, Confluence), SkillId.Lance, OnGuard, Discipline.Starlight, Discipline.NightSun),
            Ascendancy.VoidCaller => Plan((Whisper, Twinsign), (QuietNight, Solstice), (Meditation, DarkSustenance),
                (Echo, Thrift), (OnGuard, Confluence), SkillId.Storm, Breach, Discipline.DuskHarvest, Discipline.RendVeil),

            Ascendancy.Breaker => Plan((Rust, Board), (CheapSweep, BloodyDeck), (Scavenger, Knuckles),
                (Echo, Thrift), (OnGuard, Leech), SkillId.Plague, Rot, Discipline.Battering, Discipline.Ruins),
            Ascendancy.Corsair => Plan((Harpoon, Tow), (BroadGuard, BoardingAxe), (Taunt, PowderKeg),
                (OnCritical, Fortify), (Thrift, Echo), SkillId.Drain, Cull, Discipline.Bloodguard, Discipline.Broadside),
            Ascendancy.Swashbuckler => Plan((Harpoon, Board), (CheapSweep, BoardingAxe), (Scavenger, PowderKeg),
                (Leech, BloodPrice), (Thrift, OnCritical), SkillId.Drain, OnGuard, Discipline.Backstep, Discipline.Clinch),

            Ascendancy.Pickpocket => Plan((Swipe, QuickHands), (CheapSmoke, Suffocate), (Bread, Smokescreen),
                (Leech, Breach), (Echo, Thrift), SkillId.Drain, OnGuard, Discipline.Scrape, Discipline.Fingers),
            Ascendancy.Arsonist => Plan((BloodPurse, Ransack), (DenseSmoke, Tar), (Bread, Stiletto),
                (Echo, Confluence), (Rot, Thrift), SkillId.Harvest, OnGuard, Discipline.Torch, Discipline.Oil),
            Ascendancy.Acrobat => Plan((BloodPurse, QuickHands), (CheapSmoke, Tar), (Scoundrel, Stiletto),
                (OnCritical, Thrift), (Echo, Fortify), SkillId.Drain, Cull, Discipline.FanKnives, Discipline.Dance),

            Ascendancy.Templar => Plan((GoldenEdge, SunHammer), (QuietHymn, SilverDawn), (Pilgrim, Retribution),
                (Echo, Thrift), (OnGuard, Fortify), SkillId.Lance, Cull, Discipline.ArmorOfLight, Discipline.Reprisal),
            Ascendancy.Justicar => Plan((Prayer, JudgmentDay), (SanctuaryLight, Purification), (Mercy, Beacon),
                (Echo, Confluence), (Thrift, OnGuard), SkillId.Lance, Breach, Discipline.Chains, Discipline.Exalt),
            Ascendancy.Cantor => Plan((Prayer, SunHammer), (SanctuaryLight, SilverDawn), (Mercy, Retribution),
                (OnGuard, Echo), (Thrift, Fortify), SkillId.Lance, Cull, Discipline.Choir, Discipline.Liturgy, Aura.Ward),

            Ascendancy.Marksman => Plan((Tension, TwinShot), (LightQuiver, RazorRain), (SteadyAim, KillZone),
                (Leech, Thrift), (OnGuard, Contagion), SkillId.Drain, Cull, Discipline.EagleEye, Discipline.Heartshot),
            Ascendancy.Falconer => Plan((Economy, Sniper), (Hail, WindTunnel), (Camouflage, FirstArrow),
                (Fan, Thrift), (BloodPrice, Leech), SkillId.Drain, OnGuard, Discipline.Kite, Discipline.Hunt),
            Ascendancy.Trapper => Plan((Economy, TwinShot), (LightQuiver, RazorRain), (SteadyAim, FirstArrow),
                (Rot, Fortify), (OnGuard, Thrift), SkillId.Harvest, Cull, Discipline.Snare, Discipline.Toxic),
            _ => throw new ArgumentOutOfRangeException(nameof(path))
        };
    }
}
