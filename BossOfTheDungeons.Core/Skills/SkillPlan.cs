namespace BossOfTheDungeons.Skills;

// Costs and scaling are shared by the action menu, preview and combat resolution.
public sealed record SkillPlan(SkillId Id, DamageType Type, DamageParts Parts, int AilmentBase, int Duration,
    Status? Effect, int Hits, bool Area, int Cost, int LifeCost, int Leech, bool Cull, bool NoEffects, Facet Facet,
    Sigil ActiveSigils, Aura Aura, bool Confluence, bool Fortify, bool Breach, bool Contagion)
{
    public int Hit => Parts.Total;
    private bool PoisonOnHit { get; init; }
    private double BleedScale { get; init; } = 1;
    private double BurnScale { get; init; } = 1;
    private double PoisonScale { get; init; } = 1;
    private bool ExtraPoison { get; init; }
    private UniqueId Uniques { get; init; }
    public bool ChaosBurn { get; private init; }
    public bool OpensWounds { get; private init; }
    internal SkillTraining Training { get; init; }
    public int ExtraCriticalChance => Training.Critical;
    public int TalentBarrierPercent => Training.Barrier;

    public static SkillPlan Build(Character hero, HeroStats stats, SkillId id) =>
        Preview(hero, stats, id, hero.Supports(id));

    public static SkillPlan Preview(Character hero, HeroStats stats, SkillId id, IReadOnlyList<Support> links,
        Facet? selected = null) => Calculate(hero, stats, id, links, selected, null);

    // Only a starting skill's own branch may change its training. Keep the
    // equipped links, facet and equipment unchanged while inspecting a node.
    public static SkillPlan? PreviewLearning(Character hero, Talent talent)
    {
        if (!Talents.CanReach(talent, hero.Learned)) return null;
        var branch = Talents.Personal(hero.Class).FirstOrDefault(b => b.Nodes.Contains(talent));
        if (branch?.Skill is not { } id) return null;
        return Calculate(hero, hero.Stats(), id, hero.Supports(id), null, talent);
    }

    private static SkillPlan Calculate(Character hero, HeroStats stats, SkillId id, IReadOnlyList<Support> links,
        Facet? selected, Talent? next)
    {
        var skill = Skill.Get(id);
        var training = ClassTalents.Training(hero, id, next);
        bool Trained(Talent node) => next == node || hero.Has(node);
        var facet = selected ?? hero.ActiveSet.FacetOf(id);
        bool Has(Support support) => links.Contains(support);
        var source = id == SkillId.Basic ? hero.Profile.BasicType : skill.Type;
        bool kindling = Has(Support.Kindling);
        var type = kindling ? DamageType.FireDamage : source;
        bool seal = stats.Has(UniqueId.AshSeal);
        bool trail = id == SkillId.FireBall && hero.Path == Ascendancy.Occultist && Trained(Talent.FireTrail);
        if (type == DamageType.FireDamage && (seal || trail)) type = DamageType.ChaosDamage;
        var effect = kindling ? Status.Burn : skill.Effect;
        int cost = skill.Cost - training.Discount + links.Sum(link => link switch
        {
            Support.Fan or Support.Echo or Support.Leech => 2,
            Support.Rot or Support.Cull or Support.Kindling or Support.Confluence or
                Support.Fortify or Support.Breach or Support.Contagion => 1,
            Support.Thrift => -2,
            _ => 0
        });
        if (facet == Facet.Grace) cost--;
        bool reaction = links.Any(Skill.IsReaction);
        bool lance = id == SkillId.FireBall && Trained(Talent.FireLance);
        bool area = !lance && (skill.Area || Has(Support.Fan));
        if (reaction && stats.Has(Sigil.Chorus)) cost--;
        if (reaction && hero.Mastery == Discipline.Liturgy && stats.Aura != Aura.None) cost -= 2;
        if (reaction && stats.Has(UniqueId.ChoirRing) && stats.Aura != Aura.None) cost -= 2;
        if (area && hero.Mastery == Discipline.Absence) cost--;
        if (id != SkillId.Basic) cost = Math.Max(1, cost + stats.SkillCostModifier);
        int lifeCost = Has(Support.BloodPrice) ? DamageCalculation.Round(stats.Life * .12) : 0;
        int hits = Has(Support.Echo) ? 2 : skill.Hits;
        double basis = skill.Percent / 100.0;
        if (Has(Support.Echo)) basis *= .68;
        if (Has(Support.Fan)) basis *= .7;
        if (Has(Support.Thrift)) basis *= .8;
        if (reaction) basis *= .7;
        if (id == SkillId.DoubleStrike && Trained(Talent.ThirdFang) ||
            id == SkillId.Filch && Trained(Talent.QuickHands) ||
            id == SkillId.Pin && Trained(Talent.TwinShot))
        {
            hits++;
            basis *= id == SkillId.DoubleStrike ? .82 : .7;
        }
        if (hero.Mastery == Discipline.Fingers && cost >= 4 && lifeCost == 0)
        {
            hits++;
            basis *= .7;
        }
        // Ailments scale from the unmitigated skill base, never from a critical or final hit.
        double hit = basis * (100 + stats.HitBonus) / 100;
        double dot = (stats.BaseDamage(source) + stats.Added.Total) * basis * (100 + stats.DotBonus) / 100;
        if (training.Hit != 0) hit *= 1 + training.Hit / 100.0;
        if (training.Wounds != 0) dot *= 1 + training.Wounds / 100.0;
        if (lance) hit *= 1.65;
        if (trail) hit *= .8;
        if (id == SkillId.Basic && hero.Has(Talent.Knuckles)) hit *= 1.65;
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
        if (facet == Facet.Shelter) hit *= .9;
        if (facet == Facet.Grace) hit *= .88;
        if (hero.School == Discipline.BloodOath && lifeCost > 0) hit *= 1.35;
        if (hero.Mastery == Discipline.Torment) hit *= .9;
        if (hero.Mastery == Discipline.Broadside && area) hit *= 1.22;
        var parts = DamageParts.Build(stats, source, hit, kindling, seal || trail);
        if (hero.School == Discipline.Concentrate && parts.Chaos > 0) dot *= 1.35;
        int leech = (Has(Support.Leech) ? 16 : 0) + (hero.Has(Talent.Pact) ? 15 : 0);
        leech += training.Leech;
        if (id == SkillId.Basic && hero.Has(Talent.FieldRation)) leech += 25;
        if (facet == Facet.Siphon) leech += 10;
        int duration = (hero.Has(Talent.Duration) ? 4 : 3) + (facet == Facet.Tenacity ? 1 : 0) + training.Duration;
        if (hero.School == Discipline.Lingering) duration++;
        if (hero.Mastery == Discipline.Torment) duration += 2;
        if (hero.School == Discipline.Refrain && stats.Aura != Aura.None) duration += 2;
        bool cull = Has(Support.Cull) || hero.Mastery == Discipline.Execute && !area ||
            hero.Mastery == Discipline.Sentence && (parts.Magic > 0 || parts.Holy > 0);
        return new SkillPlan(id, type, parts, DamageCalculation.Round(dot),
            duration, effect, hits,
            area, lifeCost > 0 ? 0 : cost, lifeCost, leech,
            cull, Has(Support.Brutality), facet, stats.ActiveSigils, stats.Aura,
            Has(Support.Confluence), Has(Support.Fortify), Has(Support.Breach), Has(Support.Contagion))
        {
            Training = training,
            Uniques = stats.Uniques,
            ChaosBurn = seal,
            OpensWounds = stats.Has(UniqueId.Spindle) && !Has(Support.Brutality),
            ExtraPoison = id == SkillId.Hex && Trained(Talent.Twinsign),
            PoisonOnHit = stats.PoisonOnHit > 0,
            BleedScale = (1 + stats.Increased.Physical / 100.0) * (hero.School == Discipline.Serration ? 1.45 : 1),
            BurnScale = (1 + (stats.Increased.Fire + (seal ? stats.Increased.Chaos : 0)) / 100.0)
                * (hero.Mastery == Discipline.Oil ? 1.5 : 1),
            PoisonScale = (1 + (stats.Increased.Chaos + stats.PoisonOnHit) / 100.0)
                * (hero.Mastery == Discipline.Toxic ? 1.45 : 1) * (hero.Has(Talent.BlackSap) ? 1.3 : 1)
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
        bool poisoned = false, bool shocked = false, bool fullHealth = false, bool secondary = false)
    {
        if (NoEffects) yield break;
        bool Wears(Relic relic) => (equipment ?? hero.Inventory.Equipped.Values).Any(i => i.Relic == relic);
        bool Has(UniqueId id) => (Uniques & id) != 0;
        bool physical = Parts.Physical > 0;
        bool magic = Parts.Magic > 0 || Parts.Fire > 0 || Parts.Holy > 0;
        bool chaos = Parts.Chaos > 0;
        bool opening = fullHealth && OpensWounds;
        bool bleed = opening || Effect == Status.Bleed || Training.Adds(Status.Bleed) || critical && hero.Has(Talent.Stiletto) ||
            fractured && Has(UniqueId.Lockpick) || secondary && Area && Has(UniqueId.Talon) ||
            physical && hero.School == Discipline.Rend ||
            magic && hero.School == Discipline.Stigma || critical && hero.School == Discipline.Incision;
        bool burn = Effect == Status.Burn || Training.Adds(Status.Burn) || bleeding && Aura == Aura.Ember ||
            poisoned && hero.Path == Ascendancy.Arsonist || shocked && hero.Path == Ascendancy.Justicar ||
            critical && (ActiveSigils & Sigil.Flame) != 0 ||
            magic && hero.School == Discipline.Kindle || chaos && hero.School == Discipline.BlackFlame;
        bool shock = Effect == Status.Shock || Training.Adds(Status.Shock) || critical && Wears(Relic.Rod) ||
            critical && fullHealth && Has(UniqueId.DawnNeedle) ||
            poisoned && hero.School == Discipline.Snare ||
            chaos && hero.Path == Ascendancy.EclipseWeaver && (burning || bleeding || poisoned) ||
            burning && hero.Has(Talent.Conductivity) && magic || physical && hero.School == Discipline.Judgment;
        bool poison = PoisonOnHit || Effect == Status.Poison || Training.Adds(Status.Poison) || fullHealth && hero.Has(Talent.FirstArrow) ||
            burning && Has(UniqueId.Firefly) ||
            Contagion && (bleeding || burning) ||
            bleeding && hero.Path == Ascendancy.Trapper ||
            bleed && (Wears(Relic.Salt) || hero.School == Discipline.Blight) ||
            critical && (hero.Has(Talent.Needle) || hero.School == Discipline.Infection) ||
            chaos && hero.Path == Ascendancy.Occultist || physical && hero.Mastery == Discipline.VenomBlade;
        if (hero.Path == Ascendancy.Elementalist && (burn || shock)) burn = shock = true;
        if (hero.Mastery == Discipline.NightSun && shock) burn = true;
        if (bleed) yield return Status.Bleed;
        if (burn) yield return Status.Burn;
        if (shock) yield return Status.Shock;
        if (opening || Effect == Status.Fracture || Training.Adds(Status.Fracture) ||
            physical && (hero.Has(Talent.Crusher) || (ActiveSigils & Sigil.Anvil) != 0) ||
            chaos && hero.School == Discipline.Erosion || bleeding && hero.School == Discipline.IronTeeth ||
            poison && hero.School == Discipline.Solvent ||
            burn && Wears(Relic.Cinder) || poison && hero.Has(Talent.Corrosion)) yield return Status.Fracture;
        if (poison) yield return Status.Poison;
        if (poison && (ExtraPoison || chaos && burning && Has(UniqueId.ToxicStar))) yield return Status.Poison;
        if (Id == SkillId.Plague && fractured) yield return Status.Poison;
    }
}
