namespace BossOfTheDungeons.Skills;

// Costs and scaling are shared by the action menu, preview and combat resolution.
public sealed record SkillPlan(SkillId Id, DamageType Type, int Hit, int AilmentBase, int Duration,
    Status? Effect, int Hits, bool Area, int Cost, int LifeCost, int Leech, bool Cull, bool NoEffects, Facet Facet,
    Sigil ActiveSigils, Aura Aura, bool Confluence, bool Fortify, bool Breach, bool Contagion)
{
    public static SkillPlan Build(Character hero, HeroStats stats, SkillId id) =>
        Preview(hero, stats, id, hero.Supports(id));

    public static SkillPlan Preview(Character hero, HeroStats stats, SkillId id, IReadOnlyList<Support> links,
        Facet? selected = null)
    {
        var skill = Skill.Get(id);
        var facet = selected ?? hero.ActiveSet.FacetOf(id);
        bool Has(Support support) => links.Contains(support);
        var type = id == SkillId.Basic ? hero.Profile.BasicType : skill.Type;
        if (Has(Support.Kindling)) type = DamageType.MagicalDamage;
        var effect = Has(Support.Kindling) ? Status.Burn : skill.Effect;
        int cost = skill.Cost + links.Sum(link => link switch
        {
            Support.Fan or Support.Echo or Support.Leech => 2,
            Support.Rot or Support.Cull or Support.Kindling or Support.Confluence or
                Support.Fortify or Support.Breach or Support.Contagion => 1,
            Support.Thrift => -2,
            _ => 0
        });
        if (facet == Facet.Grace) cost--;
        bool reaction = links.Any(Skill.IsReaction);
        if (reaction && stats.Has(Sigil.Chorus)) cost--;
        if (id != SkillId.Basic) cost = Math.Max(1, cost + stats.SkillCostModifier);
        bool area = skill.Area || Has(Support.Fan);
        int lifeCost = Has(Support.BloodPrice) ? DamageCalculation.Round(stats.Life * .12) : 0;
        double basis = stats.BaseDamage(type) * skill.Percent / 100.0;
        if (Has(Support.Echo)) basis *= .68;
        if (Has(Support.Fan)) basis *= .7;
        if (Has(Support.Thrift)) basis *= .8;
        if (reaction) basis *= .7;
        // Ailments scale from the unmitigated skill base, never from a critical or final hit.
        double hit = basis * (100 + stats.HitBonus) / 100;
        double dot = basis * (100 + stats.DotBonus) / 100;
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
        int leech = (Has(Support.Leech) ? 16 : 0) + (hero.Has(Talent.Pact) ? 15 : 0);
        if (facet == Facet.Siphon) leech += 10;
        int duration = (hero.Has(Talent.Duration) ? 4 : 3) + (facet == Facet.Tenacity ? 1 : 0);
        if (hero.School == Discipline.Lingering) duration++;
        if (hero.Mastery == Discipline.Torment) duration += 2;
        bool cull = Has(Support.Cull) || hero.Mastery == Discipline.Execute && !area;
        return new SkillPlan(id, type, DamageCalculation.Round(hit), DamageCalculation.Round(dot),
            duration, effect, Has(Support.Echo) ? 2 : skill.Hits,
            area, lifeCost > 0 ? 0 : cost, lifeCost, leech,
            cull, Has(Support.Brutality), facet, stats.ActiveSigils, stats.Aura,
            Has(Support.Confluence), Has(Support.Fortify), Has(Support.Breach), Has(Support.Contagion));
    }

    public int Power(Status status) => status switch
    {
        Status.Bleed => DamageCalculation.Round(AilmentBase * .22),
        Status.Burn => DamageCalculation.Round(AilmentBase * .26),
        Status.Poison => DamageCalculation.Round(AilmentBase * .24),
        _ => 0
    };

    // Resolve the complete set from the conditions before the hit. In particular, reciprocal
    // burn/shock triggers cannot recurse. Only Plague may add a second dose of poison.
    public IEnumerable<Status> Inflicts(Character hero, bool critical = false, bool burning = false,
        bool fractured = false, IEnumerable<Item>? equipment = null, bool bleeding = false)
    {
        if (NoEffects) yield break;
        bool Wears(Relic relic) => (equipment ?? hero.Inventory.Equipped.Values).Any(i => i.Relic == relic);
        bool physical = Type == DamageType.PhysicalDamage;
        bool magic = Type == DamageType.MagicalDamage;
        bool chaos = Type == DamageType.ChaosDamage;
        bool bleed = Effect == Status.Bleed || physical && hero.School == Discipline.Rend ||
            magic && hero.School == Discipline.Stigma || critical && hero.School == Discipline.Incision;
        bool burn = Effect == Status.Burn || bleeding && Aura == Aura.Ember ||
            critical && (ActiveSigils & Sigil.Flame) != 0 ||
            magic && hero.School == Discipline.Kindle || chaos && hero.School == Discipline.BlackFlame;
        bool shock = Effect == Status.Shock || critical && Wears(Relic.Rod) ||
            burning && hero.Has(Talent.Conductivity) && magic || physical && hero.School == Discipline.Judgment;
        bool poison = Effect == Status.Poison || Contagion && (bleeding || burning) ||
            bleed && (Wears(Relic.Salt) || hero.School == Discipline.Blight) ||
            critical && (hero.Has(Talent.Needle) || hero.School == Discipline.Infection) ||
            chaos && hero.Path == Ascendancy.Occultist || physical && hero.Mastery == Discipline.VenomBlade;
        if (hero.Path == Ascendancy.Elementalist && (burn || shock)) burn = shock = true;
        if (bleed) yield return Status.Bleed;
        if (burn) yield return Status.Burn;
        if (shock) yield return Status.Shock;
        if (Effect == Status.Fracture || physical && (hero.Has(Talent.Crusher) || (ActiveSigils & Sigil.Anvil) != 0) ||
            chaos && hero.School == Discipline.Erosion ||
            burn && Wears(Relic.Cinder) || poison && hero.Has(Talent.Corrosion)) yield return Status.Fracture;
        if (poison) yield return Status.Poison;
        if (Id == SkillId.Plague && fractured) yield return Status.Poison;
    }
}
