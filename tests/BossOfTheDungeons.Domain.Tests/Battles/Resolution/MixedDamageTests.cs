using static BossOfTheDungeons.Domain.Equipment.ItemPropertyType;
using static BossOfTheDungeons.Tests.Battles.Arena;

namespace BossOfTheDungeons.Tests.Battles;

public sealed class MixedDamageTests
{
    private static Item Sword(params Modifier[] affixes) =>
        new(ItemTypeEnum.Weapon, WeaponItemTypeEnum.OneHanded, 1, ItemRate.Rare, [.. affixes]);

    [Fact]
    public void FireJewelryOnlyScalesTheFirePartForEveryClass()
    {
        foreach (var kind in Enum.GetValues<CharacterClassEnum>())
        {
            var hero = Hero(kind);
            Wear(hero, Sword(new(AddedFire, 3), new(AddedMagic, 5)));
            SkillPlan Plan(SkillId id) => SkillPlan.Build(hero, hero.Stats(), id);
            var before = Plan(SkillId.SteelStrike);
            Assert.Equal(5, before.Parts.Fire);
            Assert.Equal(8, before.Parts.Magic);
            Wear(hero, new Item(ItemTypeEnum.Amulet, null, 1, ItemRate.Magical, [new(FireDamage, 50)]));
            Assert.Equal(before.Parts with { Fire = 7 }, Plan(SkillId.SteelStrike).Parts);
            Assert.True(Plan(SkillId.FireBall).Parts.Fire > 7);
            Assert.True(Plan(SkillId.Smite).Parts.Holy > 0);
        }
    }

    [Fact]
    public void ConversionsKeepTheOriginalBaseAndScaleEachSourceOnce()
    {
        var hero = Hero();
        Wear(hero, Sword(new(AddedFire, 3), new(AddedChaos, 4), new(AddedHoly, 7)));
        Wear(hero, new Item(ItemTypeEnum.Ring, null, 1, ItemRate.Rare, [new(FireDamage, 50), new(ChaosDamage, 20)]));
        Wear(hero, Uniques.Get(UniqueId.AshSeal));
        var stats = hero.Stats();
        var plan = SkillPlan.Preview(hero, stats, SkillId.Sunder, [Support.Kindling, Support.OnGuard]);
        int basis = stats.BaseDamage(DamageType.PhysicalDamage);
        Assert.Equal(DamageCalculation.Round(((basis + 3) * 1.7 + 4 * 1.2) * 1.15 * .7), plan.Parts.Chaos);
        Assert.Equal(DamageCalculation.Round(7 * 1.15 * .7), plan.Parts.Holy);
        Assert.Equal(plan.Hit, plan.Parts.Chaos + plan.Parts.Holy);
        Assert.True(plan.ChaosBurn);
        Assert.Equal([Status.Burn], plan.Inflicts(hero));
    }

    [Fact]
    public void AHitRollsOneCritAndResolvesEachDefenseBeforeABlock()
    {
        var hero = Hero();
        Wear(hero, Sword(new(AddedFire, 10), new(AddedChaos, 9), new(AddedHoly, 6)));
        var stats = hero.Stats();
        var plan = SkillPlan.Build(hero, stats, SkillId.Basic);
        var enemy = Foe(blocking: true) with { Defense = new(55, 75, 10), Catalyst = Catalyst.Bulwark };
        enemy.Effects.Apply(Status.Shock, 0, 2);
        enemy.Resonance = DamageType.FireDamage;
        var fight = Fight(hero, enemy);
        var turn = Play(hero, fight, Command.Attack(SkillId.Basic));
        var strike = Assert.Single(turn.Events, e => e.Kind == EventKind.Strike);
        int Part(int amount, DamageType type, double rate = 1) => DamageCalculation.Dealt(
            DamageCalculation.Round(amount * rate * (strike.Critical ? stats.CriticalMultiplier / 100.0 : 1)),
            type, enemy.Defense, enemy.Effects);
        int damage = Part(plan.Parts.Physical, DamageType.PhysicalDamage, .65)
            + DamageCalculation.Round(Part(plan.Parts.Fire, DamageType.FireDamage) * .5)
            + Part(plan.Parts.Holy, DamageType.HolyDamage) + Part(plan.Parts.Chaos, DamageType.ChaosDamage);
        Assert.Equal(DamageCalculation.Round(damage * .35), strike.Amount);
        Assert.Equal(turn.Events, Play(hero, fight, Command.Attack(SkillId.Basic)).Events);
        var kill = Play(hero, Fight(hero, Foe(life: 1)), Command.Attack(SkillId.Basic));
        Assert.Single(kill.Events, e => e.Kind == EventKind.Death);
    }

    [Fact]
    public void VenomScalesFromFlatDamageBeforeCritHitBonusOrEnemyArmor()
    {
        var hero = Hero();
        var venom = Sword(new Modifier(PoisonOnHit, 15));
        var heavy = Sword(new(PoisonOnHit, 15), new(AddedPhysical, 20));
        SkillPlan Plan(Item item) => SkillPlan.Build(hero, HeroStats.Calculate(hero, [item]), SkillId.SteelStrike);
        int power = Plan(heavy).Power(Status.Poison);
        Assert.True(power > Plan(venom).Power(Status.Poison));
        Assert.Equal(power, Plan(heavy with { Affixes = [.. heavy.Affixes, new(HitDamage, 90)] }).Power(Status.Poison));
        Wear(hero, heavy);
        Assert.DoesNotContain(Status.Poison, SkillPlan.Preview(hero, hero.Stats(), SkillId.SteelStrike,
            [Support.Brutality]).Inflicts(hero));
        var state = Fight(hero, Foe() with { Defense = new(999, 0, 50) });
        foreach (bool crit in new[] { true, false })
        {
            var turn = Enumerable.Range(0, 500).Select(seed => Play(hero, state, Command.Attack(SkillId.SteelStrike), seed))
                .First(t => t.Events.Any(e => e.Critical) == crit);
            var wounds = turn.Next.Enemies[0].Effects;
            var poison = Assert.Single(wounds.Active, e => e.Kind == Status.Poison);
            Assert.Equal(power, poison.Power);
            Assert.Equal(DamageCalculation.Round(power * .5), wounds.DamagePerTurn(poison, state.Enemies[0].Defense));
        }
    }
}
