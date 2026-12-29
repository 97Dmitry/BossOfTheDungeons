using static BossOfTheDungeons.Tests.Battles.Arena;
using static BossOfTheDungeons.Domain.Battles.Command;
using static BossOfTheDungeons.Domain.Heroes.Talent;

namespace BossOfTheDungeons.Tests.Battles;

public sealed class TalentTests
{
    private static Character Build(params Talent[] talents)
    {
        var hero = Hero();
        hero.GainExperience(10_000);
        foreach (var talent in talents) Assert.True(hero.Learn(talent));
        return hero;
    }

    [Theory]
    [InlineData(false, 186)]
    [InlineData(true, 192)]
    public void EveryBranchHasFourDistinctPathsWithSymmetricExclusions(bool tactical, int count)
    {
        var branches = Talents.For(tactical);
        var nodes = branches.SelectMany(b => b.Nodes).Order().ToArray();
        Assert.Equal(count, nodes.Length);
        Assert.Equal(Enum.GetValues<Talent>().Take(count), nodes);
        foreach (var branch in branches)
            foreach (var focus in new[] { branch.Focus, branch.OtherFocus })
                foreach (var keystone in new[] { branch.Keystone, branch.OtherKeystone })
                {
                    var hero = Build();
                    hero.Tactical = tactical;
                    Assert.True(hero.Learn(branch.Root));
                    Assert.True(hero.Learn(branch.Junction));
                    Assert.False(hero.Learn(keystone));
                    Assert.True(hero.Learn(focus));
                    Assert.False(hero.Learn(Talents.Rule(focus).Excludes!.Value));
                    Assert.True(hero.Learn(keystone));
                    Assert.False(hero.Learn(Talents.Rule(keystone).Excludes!.Value));
                    Assert.Equal(Talents.PointsPerBranch, hero.Learned.Count);
                    hero.Gold = hero.RefundCost;
                    Assert.True(hero.Refund());
                    Assert.True(hero.Learn(branch.Root));
                    Assert.True(hero.Learn(branch.Junction));
                    Assert.True(hero.Learn(Talents.Rule(focus).Excludes!.Value));
                    Assert.True(hero.Learn(Talents.Rule(keystone).Excludes!.Value));
                }
    }

    [Fact]
    public void WeaponTalentsUseThePreviewedLoadoutAndTheCostCannotFallToZero()
    {
        var hero = Build(Vigor, Plates, Shieldcraft, Might, Edge, Heavy, Agility, Precision, TwinBlades);
        var blade = new Item(ItemTypeEnum.Weapon, WeaponItemTypeEnum.OneHanded, 1, ItemRate.Common, []);
        var axe = blade with { Weapon = WeaponItemTypeEnum.TwoHanded };
        var shield = blade with { Weapon = WeaponItemTypeEnum.Shield };
        var guarded = HeroStats.Calculate(hero, [blade, shield]);
        var paired = HeroStats.Calculate(hero, [blade, blade]);
        var heavy = HeroStats.Calculate(hero, [axe]);
        Assert.Equal(guarded.Defense.Armor * 60 / 100, guarded.Barrier);
        Assert.Equal(0, paired.Barrier);
        Assert.Equal(paired.HitBonus + 28, heavy.HitBonus);
        Assert.Equal(3, SkillPlan.Build(hero, paired, SkillId.SteelStrike).Cost);
        Assert.Equal(4, SkillPlan.Build(hero, guarded, SkillId.SteelStrike).Cost);
        Assert.True(hero.Link(Support.Thrift, SkillId.Sunder));
        Assert.Equal(1, SkillPlan.Build(hero, paired, SkillId.Sunder).Cost);
        Assert.Equal(0, SkillPlan.Build(hero, paired, SkillId.Basic).Cost);
    }

    [Fact]
    public void RiposteGivesUpManaForOneEmpoweredActionEvenAfterDrinking()
    {
        var hero = Build(Vigor, Plates, Shelter, Riposte, Might, Edge, Heavy, Meteor);
        var start = Fight(hero, Foe(life: 2000, step: 2));
        start.Mana = 0;
        var guarded = Play(hero, start, Guard).Next;
        Assert.Equal(0, guarded.Mana);
        var afterFlask = Play(hero, guarded, Flask).Next;
        Assert.True(afterFlask.Guarded);
        int power = SkillPlan.Build(hero, hero.Stats(), SkillId.Basic).Hit;
        var riposte = Play(hero, afterFlask, Attack(SkillId.Basic));
        Assert.Equal(DamageCalculation.Round(power * 1.7), riposte.Events[0].Amount);
        Assert.Equal(hero.ManaGain, riposte.Next.Mana);
        Assert.False(riposte.Next.Guarded);
    }

    [Fact]
    public void ShatterConsumesTheOldFractureAndCrusherMayReapplyIt()
    {
        var hero = Build(Might, Edge, Crusher, Shatter);
        var enemy = Foe();
        var plain = Play(hero, Fight(hero, enemy), Attack(SkillId.Basic));
        enemy.Effects.Apply(Status.Fracture, 0, 1);
        var combo = Play(hero, Fight(hero, enemy), Attack(SkillId.Basic));
        Assert.True(combo.Events[0].Amount > plain.Events[0].Amount);
        Assert.Equal(new Effect(Status.Fracture, 0, 2), Assert.Single(combo.Next.Enemies[0].Effects.Active));
        Assert.True(hero.Link(Support.Brutality, SkillId.SteelStrike));
        var consumed = Play(hero, Fight(hero, enemy), Attack(SkillId.SteelStrike));
        Assert.Empty(consumed.Next.Enemies[0].Effects.Active);
    }

    [Fact]
    public void DuelistUsesTheFinalAreaTagEvenAgainstOneEnemy()
    {
        var hero = Build(Agility, Precision, Ambush, Duelist);
        var single = SkillPlan.Build(hero, hero.Stats(), SkillId.SteelStrike);
        Assert.True(hero.Link(Support.Fan, SkillId.SteelStrike));
        var area = SkillPlan.Build(hero, hero.Stats(), SkillId.SteelStrike);
        Assert.InRange((double)area.Hit / single.Hit, .33, .40);
        Assert.InRange((double)area.AilmentBase / single.AilmentBase, .68, .72);
    }

    [Fact]
    public void EchoScalesEachHitAndWoundByTheFinalAreaTag()
    {
        var hero = Build();
        var stats = hero.Stats() with { Power = 100 };
        void Check(SkillId id, double scale, params Support[] supports)
        {
            var plan = SkillPlan.Preview(hero, stats, id, supports);
            double power = stats.BaseDamage(Skill.Get(id).Type) * Skill.Get(id).Percent / 100.0 * scale;
            Assert.Equal(2, plan.Hits);
            Assert.Equal(DamageCalculation.Round(power), plan.Hit);
            Assert.Equal(DamageCalculation.Round(power), plan.AilmentBase);
        }
        Check(SkillId.SteelStrike, .68, Support.Echo);
        Check(SkillId.FireBall, .56, Support.Echo);
        Check(SkillId.SteelStrike, .7 * .56, Support.Fan, Support.Echo);
    }

    [Fact]
    public void CorrosionPreparesTheNextHitWithoutDoublingItsOwnPoison()
    {
        var hero = Build(Blight, Venom, Corrosion);
        hero.Study(SkillId.Plague);
        Assert.True(hero.SetSkill(2, SkillId.Plague));
        Assert.True(hero.Link(Support.Echo, SkillId.Plague));
        var enemy = Play(hero, Fight(hero, Foe()), Attack(SkillId.Plague)).Next.Enemies[0];
        Assert.True(enemy.Effects.Has(Status.Fracture));
        Assert.Equal(3, enemy.Effects.Active.Count(e => e.Kind == Status.Poison));
    }

    [Fact]
    public void OutbreakSpreadsOnlyRemainingDosesBeforeTheNextTick()
    {
        var hero = Build(Blight, Venom, Duration, Outbreak);
        Assert.Equal(5, hero.Stats().Mana);
        var dying = Foe(life: 1);
        dying.Effects.Apply(Status.Poison, 6, 2);
        dying.Effects.Apply(Status.Burn, 10, 2);
        var turn = Play(hero, Fight(hero, dying, Foe(), Foe()), Attack(SkillId.Basic));
        foreach (var enemy in turn.Next.Enemies.Skip(1))
        {
            Assert.Equal(494, enemy.Health);
            Assert.Equal(new Effect(Status.Poison, 6, 1), Assert.Single(enemy.Effects.Active));
        }
    }

    [Fact]
    public void OverloadChecksManaOnceAndConductivityNeedsAnExistingBurn()
    {
        var hero = Build(Insight, Reservoir, Conductivity, Overload, Might, Edge, Heavy, Meteor);
        hero.Study(SkillId.FireBall);
        Assert.True(hero.SetSkill(2, SkillId.FireBall));
        Assert.True(hero.Link(Support.Echo, SkillId.FireBall));
        var skill = SkillPlan.Build(hero, hero.Stats(), SkillId.FireBall);
        Assert.Equal(8, skill.Cost);
        var start = Fight(hero, Foe());
        var turn = Play(hero, start, Attack(SkillId.FireBall));
        var hits = turn.Events.Where(e => e.Kind == EventKind.Strike).ToArray();
        Assert.Equal(2, hits.Length);
        Assert.All(hits, e => Assert.Equal(DamageCalculation.Round(skill.Hit * 1.6), e.Amount));
        Assert.True(turn.Next.Enemies[0].Effects.Has(Status.Shock));
        start.Mana--;
        Assert.Equal(skill.Hit, Play(hero, start, Attack(SkillId.FireBall)).Events[0].Amount);
        Assert.True(hero.Link(Support.BloodPrice, SkillId.FireBall));
        start.Mana++;
        Assert.Equal(skill.Hit, Play(hero, start, Attack(SkillId.FireBall)).Events[0].Amount);
    }

    [Fact]
    public void ThirstLeechesOnTheSecondHitAndFlaskConvertsToCappedBarrier()
    {
        var hero = Build(Blood, Alchemy, Thirst, Transfusion);
        Assert.True(hero.Link(Support.Echo, SkillId.SteelStrike));
        var start = Fight(hero, Foe(step: 1));
        var drink = Play(hero, start, Flask).Next;
        Assert.Equal(hero.Stats().Life * 55 / 100, drink.Barrier);
        drink.Life -= 50;
        var turn = Play(hero, drink, Attack(SkillId.SteelStrike));
        Assert.Single(turn.Events, e => e.Kind == EventKind.Leech);
        var next = Play(hero, turn.Next, Flask).Next;
        Assert.Equal(turn.Next.Life, next.Life);
        Assert.Equal(hero.Stats().Life * 60 / 100, next.Barrier);
        next.Drank = false;
        Assert.Null(new Combat(hero, next, 1).Preview(Flask));
        next.Wounds.Apply(Status.Shock, 0, 2);
        Assert.Empty(Play(hero, next, Flask).Next.Wounds.Active);
    }
}
