using static BossOfTheDungeons.Tests.Battles.Arena;
using static BossOfTheDungeons.Tests.Battles.TrainingExamples;
using static BossOfTheDungeons.Domain.Heroes.Talent;

namespace BossOfTheDungeons.Tests.Simulation;

public sealed class CrossingTests(ITestOutputHelper output)
{
    [Fact]
    public void EveryAreaPlanReachesItsFirstKeystoneInTheCampaign()
    {
        const int seed = 74000;
        foreach (var area in Talents.Areas)
        {
            int trained = 0, campaign = 0, echo = 0;
            foreach (var plan in ClassBuilds.AreaPlans(area))
            {
                var run = new Expedition(area.Class, seed, Strategy.Tactical, plan).Play(training: Training.Path);
                var purchases = run.History.OfType<Decision.Learn>().Select(d => d.Talent).ToArray();
                Assert.Equal(plan.Priorities.Take(purchases.Length), purchases);
                if (run.Hero.Has(plan.Priorities[4])) trained++;
                if (run.Cleared >= Dungeon.CampaignDepth) campaign++;
                if (run.State == CampaignState.Completed) echo++;
            }
            output.WriteLine($"{area.Name} | trained {trained} | campaign {campaign} | echo {echo}");
            Assert.Equal(20, trained);
        }
    }

    [Fact]
    public void TheWarriorKeepsBleedingAndChoosesBetweenArmourAndStrongerPoison()
    {
        const CharacterClassEnum kind = CharacterClassEnum.Warrior;
        var build = ClassBuilds.For(kind, Ascendancy.Berserker);
        foreach (var ninth in new[] { Plates, VenomSac })
        {
            var plan = build with
            {
                Priorities = [Vigor, Barb, SaltWound, RedFangs, PowderKeg, Spores, FirstArrow, Twinsign, ninth,
                    Alchemy, Harvest, Pact, Lancet, Basin, VeinNeedle, TaintedBlood, Might, Edge, Crusher, Shatter]
            };
            int trained = 0, campaign = 0, echo = 0;
            foreach (int seed in Enumerable.Range(74000, 32))
            {
                var run = new Expedition(kind, seed, Strategy.Tactical, plan).Play(training: Training.Path);
                if (run.Cleared >= Dungeon.CampaignDepth) campaign++;
                if (run.State == CampaignState.Completed) echo++;
                var purchases = run.History.OfType<Decision.Learn>().Select(d => d.Talent).ToArray();
                Assert.Equal(plan.Priorities.Take(purchases.Length), purchases);
                Assert.False(run.Hero.Has(Blood));
                Assert.False(run.Hero.Has(ninth == Plates ? VenomSac : Plates));
                if (run.Hero.Has(TaintedBlood)) trained++;
            }
            Assert.Equal(32, trained);
            output.WriteLine($"{ninth} | TaintedBlood {trained}/32 | campaign {campaign}/32 | echo {echo}/32");
        }
    }

    [Fact]
    public void EachNewGroupHasTwoFourPointPathsThatChangeTheBotsNextMove()
    {
        var missing = new List<string>();
        foreach (var branch in Talents.Areas.SelectMany(area => area.Branches.Skip(4)))
        {
            var plans = (from focus in new[] { branch.Focus, branch.OtherFocus }
                         from key in new[] { branch.Keystone, branch.OtherKeystone }
                         select Fighter(branch, focus, key)).ToArray();
            if (!Enumerable.Range(75000, 256).Any(seed => DifferentMoves(branch, plans, seed)))
                missing.Add(branch.Name);
        }
        Assert.Empty(missing);
    }

    private static Character Fighter(TalentBranch branch, Talent focus, Talent key)
    {
        var hero = Veteran(CharacterClassEnum.Warrior);
        hero.Study(SkillId.FireBall);
        hero.Study(SkillId.DoubleStrike);
        Assert.True(hero.SetSkill(1, SkillId.FireBall));
        Assert.True(hero.SetSkill(2, SkillId.DoubleStrike));
        Assert.True(hero.Link(Support.OnGuard, SkillId.DoubleStrike));
        foreach (var id in new[] { branch.Root, branch.Junction, focus, key }) Assert.True(hero.Learn(id));
        return hero;
    }

    private bool DifferentMoves(TalentBranch branch, Character[] plans, int seed)
    {
        var rng = new Random(seed);
        var target = Foe(seed % 3 == 0 ? EnemyKind.Keeper : EnemyKind.Guard, life: rng.Next(50, 230),
            blocking: seed % 2 == 0) with
        {
            Defense = new(70, 32, 24)
        };
        if (seed % 4 != 0) target.Health = rng.Next(10, target.MaxHealth);
        if (seed % 5 != 0)
        {
            target.Effects.Apply(Status.Bleed, 5, 3);
            target.Effects.Apply(Status.Poison, 4, 3);
        }
        if (seed % 3 != 1)
        {
            target.Effects.Apply(Status.Shock, 0, 3);
            target.Effects.Apply(Status.Burn, 6, 3);
            target.Effects.Apply(Status.Fracture, 0, 3);
        }
        var state = seed % 3 == 1 ? Fight(plans[0], target) : Fight(plans[0], target, Foe(life: rng.Next(35, 155)));
        state.LastAttack = seed % 2 == 0 ? SkillId.Basic : SkillId.FireBall;
        state.Guarded = seed % 4 == 1;
        state.Life = plans.Min(h => h.Stats().Life) / 2;
        state.Mana = rng.Next(3, plans.Min(h => h.Stats().Mana) + 1);
        state.Barrier = seed % 2 * 10;
        state.Flasks = 0;
        var moves = plans.Select(h => Expedition.Move(h, state, seed, Strategy.Tactical)).ToArray();
        int other = Array.FindIndex(moves, move => move != moves[0]);
        if (other < 0) return false;
        static string Describe(Command order) => order == Command.Guard ? "Защита" :
            $"{Skill.Get(order.Skill).Name} → {order.Target + 1}";
        string Path(int index) => string.Join(" + ", branch.Nodes.Skip(2).Where(plans[index].Has)
            .Select(t => Talents.Describe(t).Name));
        output.WriteLine($"| {branch.Name} | {seed} | {Path(0)} | {Describe(moves[0])} | {Path(other)} | {Describe(moves[other])} |");
        return true;
    }
}
