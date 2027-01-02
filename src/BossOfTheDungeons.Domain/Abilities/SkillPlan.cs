namespace BossOfTheDungeons.Domain.Abilities;

// Costs and scaling are shared by the action menu, preview and combat resolution.
public sealed record SkillPlan(SkillId Id, DamageType Type, DamageParts Parts, int AilmentBase, int Duration,
    Status? Effect, int Hits, bool Area, int Cost, int LifeCost, int Leech, bool Cull, bool NoEffects, Facet Facet,
    Sigil ActiveSigils, Aura Aura, bool Confluence, bool Fortify, bool Breach, bool Contagion)
{
    public Status? Spends => Facet switch
    {
        Facet.Detonation => Status.Burn,
        Facet.OpenWound => Status.Bleed,
        Facet.VenomBurst => Status.Poison,
        _ => null
    };

    public string TargetDescription => Facet switch
    {
        Facet.Cleave => "Цель и следующий враг",
        Facet.Crosscut => "Последний удар по соседу",
        _ => Area ? "Все враги" : "Одна цель"
    };

    public int SlowPercent => NoEffects ? 0 : Id switch
    {
        SkillId.Slow => 20,
        SkillId.HeavyAir => 10,
        _ => 0
    };
    public int SlowDuration => SlowPercent == 0 ? 0 :
        2 * Domain.Battles.Initiative.Tick + (LingeringChill ? Domain.Battles.Initiative.Tick / 2 : 0);
    private bool LingeringChill { get; init; }
    public int Hit => Parts.Total;
    private bool PoisonOnHit { get; init; }
    private double BleedScale { get; init; } = 1;
    private double BurnScale { get; init; } = 1;
    private double PoisonScale { get; init; } = 1;
    private bool HasFireSource { get; init; }
    private bool DualWield { get; init; }
    private UniqueId Uniques { get; init; }
    public bool ChaosBurn { get; private init; }
    public bool OpensWounds { get; private init; }
    public int ExtraCriticalChance { get; private init; }
    public int TalentBarrierPercent { get; private init; }
    public bool MagicToFire { get; private init; }
    public bool BurnToPoison { get; private init; }
    public double HitMultiplier(bool burning) => MagicToFire ? burning ? 1.35 : .75 : 1;

    public int HitPower(bool burning) => MagicToFire
        ? DamageParts.Types.Where(t => Parts[t] > 0).Sum(t => DamageCalculation.Round(Parts[t] * HitMultiplier(burning)))
        : Hit;

    public static SkillPlan Build(Character hero, HeroStats stats, SkillId id) =>
        Preview(hero, stats, id, hero.Supports(id));

    public static SkillPlan Preview(Character hero, HeroStats stats, SkillId id, IReadOnlyList<Support> links,
        Facet? selected = null)
    {
        var skill = Skill.Get(id);
        if (Skill.IsPartyOnly(id))
            return new SkillPlan(id, skill.Type, default, 0, 0, null, 0, false, skill.Cost, 0, 0, false, true,
                Facet.None, stats.ActiveSigils, stats.Aura, false, false, false, false);
        int Bonus(Talent node, int value) => hero.Has(node) ? value : 0;
        var facet = selected ?? hero.ActiveSet.FacetOf(id);
        bool Has(Support support) => links.Contains(support);
        var source = id == SkillId.Basic ? hero.Profile.BasicType : skill.Type;
        bool kindling = Has(Support.Kindling);
        bool magicToFire = hero.Has(Talent.MagicToFire);
        bool burnToPoison = hero.Has(Talent.BurnToPoison);
        var type = kindling || magicToFire && source == DamageType.MagicalDamage ? DamageType.FireDamage : source;
        bool seal = stats.Has(UniqueId.AshSeal);
        bool trail = hero.Has(Talent.FireTrail);
        if (type == DamageType.FireDamage && (seal || trail)) type = DamageType.ChaosDamage;
        bool physical = !kindling && (source == DamageType.PhysicalDamage || stats.Added.Physical > 0);
        bool sourceMagic = source == DamageType.MagicalDamage || stats.Added.Magic > 0;
        bool magic = sourceMagic && !magicToFire;
        bool holy = source == DamageType.HolyDamage || stats.Added.Holy > 0;
        bool fire = kindling || source == DamageType.FireDamage || stats.Added.Fire > 0 || magicToFire && sourceMagic;
        bool chaos = source == DamageType.ChaosDamage || stats.Added.Chaos > 0 || fire && (seal || trail);
        int kinds = (physical ? 1 : 0) + (magic ? 1 : 0) + (holy ? 1 : 0) + (chaos ? 1 : 0)
            + (fire && !seal && !trail ? 1 : 0);
        var effect = kindling ? Status.Burn : skill.Effect;
        int cost = skill.Cost + links.Sum(link => link switch
        {
            Support.Fan or Support.Echo or Support.Leech => 2,
            Support.Rot or Support.Cull or Support.Kindling or Support.Confluence or
                Support.Fortify or Support.Breach or Support.Contagion => 1,
            Support.Thrift => -2,
            _ => 0
        });
        cost += facet switch
        {
            Facet.Grace or Facet.Firebolt or Facet.Crosscut => -1,
            Facet.Detonation or Facet.Cleave or Facet.OpenWound or Facet.VenomBurst => 1,
            _ => 0
        };
        bool reaction = links.Any(Skill.IsReaction);
        bool area = facet != Facet.Firebolt && (skill.Area || Has(Support.Fan) || Facets.Redirects(facet));
        int hits = Has(Support.Echo) ? 2 : skill.Hits;
        if (physical) cost -= Bonus(Talent.SteelGrip, 1);
        if (sourceMagic) cost -= Bonus(Talent.Capacitor, 1);
        if (fire) cost -= Bonus(Talent.FireWick, 1);
        if (holy) cost -= Bonus(Talent.Prayer, 1);
        if (chaos) cost -= Bonus(Talent.Whisper, 1);
        cost -= Bonus(area ? Talent.CheapSweep : Talent.Economy, 1);
        if (hits > 1) cost -= Bonus(Talent.Silk, 1);
        if (reaction) cost -= Bonus(Talent.Preparation, 1);
        if (reaction && stats.Has(Sigil.Chorus)) cost--;
        if (reaction && hero.Has(Discipline.Liturgy) && stats.Aura != Aura.None) cost -= 2;
        if (reaction && stats.Has(UniqueId.ChoirRing) && stats.Aura != Aura.None) cost -= 2;
        if (area && hero.Has(Discipline.Absence)) cost--;
        cost = id == SkillId.Basic ? 0 : Math.Max(1, cost + stats.SkillCostModifier);
        if (cost >= 5) cost -= Bonus(Talent.Frugality, 1);
        int lifeCost = Has(Support.BloodPrice) ? DamageCalculation.Round(stats.Life * .12) : 0;
        double basis = skill.Percent / 100.0;
        if (facet == Facet.Firebolt) basis *= 1.4;
        if (Has(Support.Echo)) basis *= area ? .56 : .68;
        if (Has(Support.Fan)) basis *= .7;
        if (Has(Support.Thrift)) basis *= .8;
        if (reaction) basis *= .7;
        if (hits > 1 && hero.Has(Talent.ThirdFang))
        {
            hits++;
            basis *= .8;
        }
        if (hero.Has(Discipline.Fingers) && cost >= 4 && lifeCost == 0)
        {
            hits++;
            basis *= .7;
        }
        // Ailments scale from the unmitigated skill base, never from a critical or final hit.
        double hit = basis * (100 + stats.HitBonus + (kinds > 1 ? Bonus(Talent.Prismatic, 12) : 0)) / 100;
        double dot = (stats.BaseDamage(source) + stats.Added.Total) * basis * (100 + stats.DotBonus) / 100;
        if (area && hero.Has(Talent.Gust)) hit *= 1.15;
        if (area && hero.Has(Talent.WideArc)) dot *= 1.15;
        if (!area && hero.Has(Talent.Bodkin)) hit *= 1.14;
        if (kinds >= 3 && hero.Has(Talent.Fusion)) dot *= 1.35;
        if (hits > 1 && hero.Has(Talent.Flurry)) hit *= 1.15;
        if (reaction && hero.Has(Talent.Reflex)) hit *= 1.1;
        if (area && stats.TwoHanded && hero.Has(Talent.Cleave)) hit *= 1.35;
        if (hero.Has(Talent.Meteor)) hit *= 1.35;
        if (hero.Has(Talent.Duelist)) hit *= area ? .7 : 1.35;
        if (hero.Has(Talent.Distill)) dot *= 1.6;
        if (hero.Path == Ascendancy.Occultist) dot *= 1.45;
        if (Has(Support.Rot))
        {
            hit *= .7;
            dot *= 1.8;
        }
        if (Has(Support.Brutality)) hit *= 1.45;
        if (Has(Support.Fortify)) hit *= .9;
        if (facet is Facet.Shelter or Facet.Crosscut) hit *= .9;
        if (facet == Facet.Grace) hit *= .88;
        if (hero.Has(Discipline.BloodOath) && lifeCost > 0) hit *= 1.35;
        if (hero.Has(Discipline.Torment)) hit *= .95;
        if (hero.Has(Discipline.Broadside) && area) hit *= 1.22;
        if (burnToPoison) hit *= .8;
        if (hero.Has(Talent.Haste)) hit *= .85;
        double fireScale = (trail ? .8 : 1) * (hero.Has(Talent.FireLance) ? 1.4 : 1);
        var parts = DamageParts.Build(stats, source, hit, kindling, magicToFire, seal || trail, fireScale);
        if (hero.Has(Discipline.Concentrate) && parts.Chaos > 0) dot *= 1.35;
        int leech = (Has(Support.Leech) ? 16 : 0) + (hero.Has(Talent.Pact) ? 15 : 0);
        if (physical) leech += Bonus(Talent.DeepBite, 9);
        if (!area) leech += Bonus(Talent.QuickCut, 9);
        if (reaction) leech += Bonus(Talent.ReflexDrain, 14);
        if (stats.DualWield) leech += Bonus(Talent.TwinDrain, 14);
        if (facet == Facet.Siphon) leech += 10;
        int duration = (hero.Has(Talent.Duration) ? 4 : 3) + (facet == Facet.Tenacity ? 1 : 0);
        if (hero.Has(Discipline.Lingering)) duration++;
        if (hero.Has(Discipline.Torment)) duration += 2;
        if (hero.Has(Discipline.Refrain) && stats.Aura != Aura.None) duration += 2;
        bool cull = Has(Support.Cull) || (hero.Has(Discipline.Execute) || hero.Has(Talent.Executioner)) && !area ||
            hero.Has(Discipline.Sentence) && (parts.Magic > 0 || parts.Holy > 0);
        return new SkillPlan(id, type, parts, DamageCalculation.Round(dot),
            duration, effect, hits,
            area, lifeCost > 0 ? 0 : cost, lifeCost, leech,
            cull, Has(Support.Brutality), facet, stats.ActiveSigils, stats.Aura,
            Has(Support.Confluence), Has(Support.Fortify), Has(Support.Breach), Has(Support.Contagion))
        {
            LingeringChill = hero.Has(Talent.LingeringChill),
            ExtraCriticalChance = (holy ? Bonus(Talent.GoldenEdge, 10) : 0) + (area ? 0 : Bonus(Talent.Tension, 9))
                + Bonus(Talent.Spectrum, 6 * (kinds - 1)),
            TalentBarrierPercent = (magic ? Bonus(Talent.StormShield, 6) : 0) + (chaos ? Bonus(Talent.NightWard, 6) : 0)
                + (kinds > 1 ? Bonus(Talent.Refraction, 7) : 0) + (area ? Bonus(Talent.BroadGuard, 7) : 0)
                + (cost >= 3 && lifeCost == 0 ? Bonus(Talent.GlassShell, 8) : 0),
            Uniques = stats.Uniques,
            ChaosBurn = seal,
            MagicToFire = magicToFire,
            BurnToPoison = burnToPoison,
            OpensWounds = stats.Has(UniqueId.Spindle) && !Has(Support.Brutality),
            HasFireSource = fire,
            DualWield = stats.DualWield,
            PoisonOnHit = stats.PoisonOnHit > 0 || hero.Has(Talent.Envenom),
            BleedScale = (1 + (stats.Increased.Physical + Bonus(Talent.Barb, 25)) / 100.0)
                * (hero.Has(Discipline.Serration) ? 1.45 : 1),
            BurnScale = (1 + (stats.Increased.Fire + Bonus(Talent.Tinder, 25) + (seal ? stats.Increased.Chaos : 0)) / 100.0)
                * (hero.Has(Discipline.Oil) ? 1.5 : 1),
            PoisonScale = (1 + (stats.Increased.Chaos + stats.PoisonOnHit + Bonus(Talent.VenomSac, 20)) / 100.0)
                * (hero.Has(Discipline.Toxic) ? 1.45 : 1) * (hero.Has(Talent.BlackSap) ? 1.35 : 1)
        };
    }

    public int Power(Status status) => status switch
    {
        Status.Bleed => DamageCalculation.Round(AilmentBase * .22 * BleedScale),
        Status.Burn => DamageCalculation.Round(AilmentBase * .26 * BurnScale),
        Status.Poison => DamageCalculation.Round(AilmentBase * .24 * PoisonScale),
        _ => 0
    };

    // Resolve the complete set from the conditions before the hit. In particular, reciprocal
    // burn/shock triggers cannot recurse. Extra doses are explicit exceptions.
    public IEnumerable<Status> Inflicts(Character hero, bool critical = false, bool burning = false,
        bool fractured = false, IEnumerable<Item>? equipment = null, bool bleeding = false,
        bool poisoned = false, bool shocked = false, bool fullHealth = false, bool secondary = false, bool blocking = false)
    {
        if (NoEffects) yield break;
        bool Wears(Relic relic) => (equipment ?? hero.Inventory.Equipped.Values).Any(i => i.Relic == relic);
        bool Has(UniqueId id) => (Uniques & id) != 0;
        bool physical = Parts.Physical > 0;
        bool magic = Parts.Magic > 0 || Parts.Fire > 0 || Parts.Holy > 0;
        bool chaos = Parts.Chaos > 0;
        bool opening = fullHealth && OpensWounds;
        bool bleed = opening || Effect == Status.Bleed || critical && hero.Has(Talent.Stiletto) ||
            physical && hero.Has(Talent.RedFangs) || poisoned && DualWield && hero.Has(Talent.OpenVeins) ||
            fractured && hero.Has(Talent.Splinter) ||
            fractured && Has(UniqueId.Lockpick) || secondary && Area && Has(UniqueId.Talon) ||
            physical && hero.Has(Discipline.Rend) || magic && hero.Has(Discipline.Stigma) ||
            critical && (hero.Has(Discipline.Incision) || Area && hero.Has(Discipline.Boarding)) ||
            secondary && Area && hero.Has(Discipline.Talons);
        bool burn = Effect == Status.Burn || bleeding && Aura == Aura.Ember ||
            fractured && hero.Has(Talent.FractureIgnition) ||
            poisoned && hero.Has(Talent.Tar) || HasFireSource && hero.Has(Talent.Scorch) ||
            shocked && hero.Has(Talent.ChainBolt) ||
            poisoned && (hero.Path == Ascendancy.Arsonist || hero.Has(Discipline.Oblivion)) ||
            shocked && hero.Path == Ascendancy.Justicar ||
            critical && (ActiveSigils & Sigil.Flame) != 0 ||
            magic && hero.Has(Discipline.Kindle) || chaos && hero.Has(Discipline.BlackFlame) ||
            Aura != Aura.None && Parts.Fire > 0 && Parts.Holy > 0 && hero.Has(Discipline.Chord);
        bool shock = Effect == Status.Shock || critical && (Wears(Relic.Rod) || hero.Has(Talent.ChargedEdge)) ||
            fractured && Parts.Holy > 0 && hero.Has(Talent.JudgmentDay) ||
            burning && Parts[Type] != Hit && hero.Has(Talent.Flux) ||
            critical && fullHealth && Has(UniqueId.DawnNeedle) ||
            poisoned && (hero.Has(Discipline.Snare) || hero.Has(Discipline.Hex) ||
                Hits > 1 && hero.Has(Discipline.LiveWire)) ||
            physical && fractured && hero.Has(Discipline.Quake) ||
            Parts.Holy > 0 && hero.Has(Discipline.SacredSeal) ||
            chaos && hero.Path == Ascendancy.EclipseWeaver && (burning || bleeding || poisoned) ||
            burning && hero.Has(Talent.Conductivity) && magic || physical && hero.Has(Discipline.Judgment);
        bool poison = PoisonOnHit || Effect == Status.Poison || fullHealth && hero.Has(Talent.FirstArrow) ||
            chaos && shocked && hero.Has(Talent.SoulSeal) ||
            burning && (Has(UniqueId.Firefly) || hero.Has(Discipline.Pestilence) || hero.Has(Discipline.Fumes)) ||
            fractured && hero.Has(Discipline.Reagent) ||
            Contagion && (bleeding || burning) ||
            bleeding && hero.Path == Ascendancy.Trapper ||
            bleed && (Wears(Relic.Salt) || hero.Has(Discipline.Blight)) ||
            critical && (hero.Has(Talent.Needle) || hero.Has(Discipline.Infection) ||
                fullHealth && hero.Has(Discipline.AmbushPoison) ||
                (burning || bleeding || poisoned || shocked || fractured) && hero.Has(Discipline.TaintedGold)) ||
            chaos && hero.Path == Ascendancy.Occultist || physical && hero.Has(Discipline.VenomBlade);
        if (hero.Path == Ascendancy.Elementalist && (burn || shock)) burn = shock = true;
        if (hero.Has(Discipline.NightSun) && shock) burn = true;
        if (bleed) yield return Status.Bleed;
        if (burn && !BurnToPoison) yield return Status.Burn;
        if (shock) yield return Status.Shock;
        if (opening || Effect == Status.Fracture || blocking && hero.Has(Talent.Rust) ||
            bleeding && hero.Has(Talent.BloodTrail) || burn && hero.Has(Talent.BurnThrough) ||
            physical && (hero.Has(Talent.Crusher) || (ActiveSigils & Sigil.Anvil) != 0) ||
            chaos && hero.Has(Discipline.Erosion) || bleeding && hero.Has(Discipline.IronTeeth) ||
            poison && hero.Has(Discipline.Solvent) || shocked && hero.Has(Discipline.Indictment) ||
            burning && Parts.Holy > 0 && hero.Has(Discipline.Penalty) ||
            critical && !Area && hero.Has(Discipline.WeakSpot) ||
            burn && Wears(Relic.Cinder) || poison && hero.Has(Talent.Corrosion)) yield return Status.Fracture;
        if (poison) yield return Status.Poison;
        if (poison && bleeding && hero.Has(Talent.Twinsign)) yield return Status.Poison;
        if (poison && chaos && burning && Has(UniqueId.ToxicStar)) yield return Status.Poison;
        if (Id == SkillId.Plague && fractured) yield return Status.Poison;
        if (burn && BurnToPoison) yield return Status.Poison;
    }
}
