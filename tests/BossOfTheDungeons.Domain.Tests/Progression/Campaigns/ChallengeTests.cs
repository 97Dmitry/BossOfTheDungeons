using BossOfTheDungeons.Tests.Simulation;

namespace BossOfTheDungeons.Tests.Progression;

public sealed class ChallengeTests
{
    private static readonly RunRules NoFlask = new(RunMode.Challenge, ChallengeId.NoFlask);
    private static readonly RunRules SelfReliant = new(RunMode.Challenge, ChallengeId.SelfReliant);
    private static readonly RunRules OneLife = new(RunMode.OneLife);

    [Fact]
    public void OnlyTheFourPresetsCanStartAnAttempt()
    {
        RunRules[] presets = [default, NoFlask, SelfReliant, OneLife];
        foreach (var mode in Enum.GetValues<RunMode>().Append((RunMode)99))
            foreach (var challenge in Enum.GetValues<ChallengeId>().Append((ChallengeId)99))
            {
                var rules = new RunRules(mode, challenge);
                Assert.Equal(presets.Contains(rules), rules.Valid);
                if (!rules.Valid)
                    Assert.Throws<ArgumentOutOfRangeException>(() => Campaign.Start("Дозор", CharacterClassEnum.Mage, 7, rules));
            }
        Assert.Throws<ArgumentException>(() => Campaign.Start("Дозор", CharacterClassEnum.Mage, 7, NoFlask, Guid.Empty));
        Assert.Equal(4, presets.Select(r => r.Name).Distinct().Count());
        Assert.All(presets, r => Assert.Equal(r != default, r.HasGoal));
    }

    [Fact]
    public void RetryCreatesANewAttemptAndReviewKeepsItsIdWithoutChangingRolls()
    {
        foreach (var kind in Enum.GetValues<CharacterClassEnum>())
        {
            var control = Campaign.Start("Иней", kind, -37);
            var expected = control.Scout(Route.Treasury);
            foreach (var rules in new[] { default, NoFlask, SelfReliant, OneLife })
            {
                var run = Campaign.Start("Иней", kind, -37, rules);
                var retry = Campaign.Start("Иней", kind, -37, rules);
                var copy = run.Restart();
                Assert.NotEqual(Guid.Empty, run.AttemptId);
                Assert.NotEqual(run.AttemptId, retry.AttemptId);
                Assert.Equal(run.AttemptId, copy.AttemptId);
                foreach (var current in new[] { run, retry, copy })
                {
                    Assert.Equal(rules, current.Hero.Rules);
                    Assert.Equal(rules, current.Rules);
                    Assert.Equal(control.Shop.Products.SelectMany(i => i.Affixes), current.Shop.Products.SelectMany(i => i.Affixes));
                    Assert.Equal(control.Hero.Inventory.Bag.Single().Affixes.ToArray(),
                        current.Hero.Inventory.Bag.Single().Affixes.ToArray());
                    var room = current.Scout(Route.Treasury);
                    Assert.Equal(expected.Hazards, room.Hazards);
                    Assert.Equal(expected.Enemies.Select(e => (e.Kind, e.Strength, e.Health)),
                        room.Enemies.Select(e => (e.Kind, e.Strength, e.Health)));
                    Assert.Empty(current.History);
                }
            }
        }
    }

    [Fact]
    public void NoFlaskStillAllowsRestAndRejectsDrinkingWithoutAdvancingTheQueue()
    {
        var run = Campaign.Start("Иней", CharacterClassEnum.Mage, 37, NoFlask);
        int max = run.Hero.Stats().Life;
        run.Hero.ChangeHealth(-max / 2, max);
        Assert.True(run.Play(new Decision.Rest()));
        Assert.Equal(max, run.Hero.Health);
        Assert.True(run.Play(new Decision.Enter(Route.Shelter)));
        var battle = run.Battle!;
        battle.Wounds.Apply(Status.Poison, 1, 2);
        var history = run.History.ToArray();
        var before = (battle.Life, battle.Flasks, battle.Time, battle.Pending, battle.HeroReadiness);
        Assert.False(run.Play(new Decision.Act(Command.Flask)));
        Assert.Same(battle, run.Battle);
        Assert.Equal(before, (battle.Life, battle.Flasks, battle.Time, battle.Pending, battle.HeroReadiness));
        Assert.True(battle.Wounds.Has(Status.Poison));
        Assert.Equal(history, run.History);
        Assert.Null(run.LastAction);
    }

    [Theory]
    [InlineData(Support.OnGuard)]
    [InlineData(Support.OnCritical)]
    [InlineData(Support.OnKill)]
    public void SelfRelianceRejectsReactionsInBothSetsButAllowsOrdinarySupportsAndAuras(Support trigger)
    {
        var run = Campaign.Start("Иней", CharacterClassEnum.Warrior, 37, SelfReliant);
        var hero = run.Hero;
        hero.GainExperience(10000);
        const SkillId skill = SkillId.Sunder;
        for (int set = 1; set <= 2; set++)
        {
            Assert.Equal(set, hero.ActiveSet.Number);
            Assert.True(Skill.Compatible(trigger, skill, hero.Supports(skill), hero.Level));
            Assert.Contains("Своими руками", Skill.LinkBlock(trigger, skill, hero.Supports(skill), hero));
            var history = run.History.ToArray();
            var links = hero.Links.ToArray();
            Assert.False(run.Play(new Decision.Link(trigger, skill)));
            Assert.Equal(history, run.History);
            Assert.Equal(links, hero.Links.ToArray());
            if (set == 1) Assert.True(run.Play(new Decision.SwitchSkills()));
        }
        Assert.True(run.Play(new Decision.Link(Support.Leech, skill)));
        Assert.True(run.Play(new Decision.Attune(Aura.Ward)));
        Assert.Equal(Aura.Ward, hero.ActiveSet.Aura);
        Assert.True(run.Play(new Decision.SwitchSkills()));
        Assert.DoesNotContain(Support.Leech, hero.Links.Keys);
        Assert.Equal(skill, hero.ReserveSet!.Links[Support.Leech]);
    }

    [Theory]
    [InlineData(ChallengeId.NoFlask, 78000, 16)]
    [InlineData(ChallengeId.SelfReliant, 78002, 24)]
    public void TheGoalEndsTheAttemptOnTheExactWinningAction(ChallengeId challenge, int seed, int goal)
    {
        var plan = BuildPairs.For(CharacterClassEnum.Warrior, Ascendancy.Berserker).A.Plan;
        var game = new Expedition(CharacterClassEnum.Warrior, seed, Strategy.Tactical, plan,
            rules: new RunRules(RunMode.Challenge, challenge))
        { IgnoreUniques = true, Forge = new ForgeStrategy() };
        var played = game.Play(training: Training.Path);
        var run = played.Restart();
        var ordinary = Campaign.Start(run.Hero.Name, run.Hero.Class, seed);
        foreach (var decision in played.History.SkipLast(1))
        {
            Assert.NotEqual(CampaignState.Victory, run.State);
            Assert.True(run.Play(decision));
            Assert.True(ordinary.Play(decision));
        }
        Assert.Equal(goal - 1, run.Cleared);
        Assert.Equal(CampaignState.Fighting, run.State);
        Assert.True(run.Play(played.History[^1]));
        Assert.True(ordinary.Play(played.History[^1]));
        Assert.Equal(goal, run.Cleared);
        Assert.Equal(goal, run.LastAction!.Before.Room.Depth);
        Assert.Equal(goal, run.DisplayDepth);
        Assert.Equal(CampaignState.Victory, run.State);
        Assert.Equal(goal == 16 ? CampaignState.Crowned : CampaignState.Completed, ordinary.State);
        Assert.Equal(ordinary.LastRewards!.Drops.SelectMany(d => d.Affixes), run.LastRewards!.Drops.SelectMany(d => d.Affixes));
        Assert.Equal(ordinary.Hero.Gold, run.Hero.Gold);
        Assert.Equal(ordinary.Hero.Shards, run.Hero.Shards);
        Assert.Equal(played.LastTurn!.Events, new BattleReview(run, goal).Turns[^1].Result.Events);
        AssertFinal(run);
    }

    private static Campaign OpenAtlas()
    {
        var source = AtlasCheckpoint.Open();
        var run = Campaign.Start(source.Hero.Name, source.Hero.Class, source.Seed, OneLife);
        foreach (var decision in source.History) Assert.True(run.Play(decision));
        Assert.Equal(CampaignState.Camp, run.State);
        return run;
    }

    private static void EnterBreach(Campaign run, District district, AtlasRoute? route = null)
    {
        var patrol = new Decision.Venture(district, false, route);
        var city = run.Atlas!;
        var before = (city.Encounters, city.Alarm, city.Cargo, run.Hero.Health, run.Hero.Flasks, run.History.Count);
        Assert.Null(run.Scout(patrol));
        Assert.False(run.Play(patrol));
        Assert.Equal(before, (city.Encounters, city.Alarm, city.Cargo, run.Hero.Health, run.Hero.Flasks, run.History.Count));
        Assert.True(run.Play(patrol with { Peril = true }));
        Assert.True(city.Visits[^1].Peril);
    }

    [Fact]
    public void BreachIsRequiredForBothSquadsAndTheRuler()
    {
        var run = OpenAtlas();
        for (int stage = 1; stage <= 3; stage++)
        {
            EnterBreach(run, District.Gardens);
            Assert.Equal(stage, run.Atlas!.Visits[^1].Stage);
            AtlasCheckpoint.Finish(run);
        }
        Assert.Contains(District.Gardens, run.Atlas!.Seals);
        Assert.Equal(CampaignState.Camp, run.State);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void TheBreachStillAllowsMapsOnBothRoutes(bool siege, bool raisedAlarm)
    {
        foreach (bool direct in new[] { false, true })
        {
            var run = OpenAtlas();
            var map = new AtlasRoute(direct, siege, raisedAlarm);
            EnterBreach(run, District.Gardens, map);
            var visit = Assert.Single(run.Atlas!.Visits);
            Assert.Equal(map, visit.Route);
            Assert.Equal(map.StartingAlarm, visit.Alarm);
        }
    }

    [Fact]
    public void LosingInADistrictEndsOnlyTheOneLifeRunAndForfeitsTheCargo()
    {
        var run = OpenAtlas();
        int gold = run.Hero.Gold;
        EnterBreach(run, District.Foundry);
        AtlasCheckpoint.Finish(run);
        Assert.NotEmpty(run.Atlas!.Cargo.Drops);
        EnterBreach(run, District.Foundry);
        AtlasCheckpoint.Finish(run);
        Assert.Equal(CampaignState.Fallen, run.State);
        Assert.Empty(run.Atlas.Cargo.Drops);
        Assert.Equal(gold, run.Hero.Gold);
        AssertFinal(run);
        var ordinary = Campaign.Start(run.Hero.Name, run.Hero.Class, run.Seed);
        foreach (var action in run.History) Assert.True(ordinary.Play(action));
        Assert.Equal(CampaignState.Camp, ordinary.State);
        Assert.Equal(ReturnKind.Lost, ordinary.Atlas!.LastReturn!.Kind);
        Assert.Equal(ordinary.Hero.Stats().Life, ordinary.Hero.Health);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [InlineData(false, true)]
    public void ExtractionKeepsOneLifeButTheHeartAlwaysEndsIt(bool win, bool beforeInput)
    {
        var run = OpenAtlas();
        int gold = run.Hero.Gold;
        var direct = new AtlasRoute(Direct: true);
        EnterBreach(run, District.Foundry, direct);
        AtlasCheckpoint.Finish(run);
        Assert.True(run.Play(new Decision.Extract()));
        Assert.True(run.Hero.Gold > gold);
        Assert.Empty(run.Atlas!.Seals);
        foreach (var district in new[] { District.Foundry, District.Gardens, District.Observatory })
        {
            EnterBreach(run, district, direct);
            AtlasCheckpoint.Finish(run);
            EnterBreach(run, district);
            AtlasCheckpoint.Finish(run);
        }
        Assert.True(run.Atlas.HeartOpen);
        if (beforeInput)
            foreach (var slot in run.Hero.Inventory.Equipped.Keys.ToArray())
                Assert.True(run.Play(new Decision.Unequip(slot)));
        EnterBreach(run, District.Heart);
        Assert.Equal(beforeInput, run.OpeningDefeat != null);
        if (win) AtlasCheckpoint.Finish(run);
        else
            while (run.Battle != null) Assert.True(run.Play(new Decision.Act(Command.Attack(SkillId.Basic))));
        Assert.Equal(win ? CampaignState.Victory : CampaignState.Fallen, run.State);
        Assert.Equal(win ? 1 : 0, run.Atlas.Crowns);
        Assert.Equal(win, run.Hero.Alive);
        var review = new BattleReview(run, run.Depth);
        Assert.Equal(EnemyKind.Namesake, Assert.Single(review.Opening.Enemies).Kind);
        if (beforeInput) Assert.Empty(review.Turns);
        else Assert.Equal(run.LastTurn!.Events, review.Turns[^1].Result.Events);
        AssertFinal(run);
    }

    private static void AssertFinal(Campaign run)
    {
        var history = run.History.ToArray();
        Assert.False(run.Play(new Decision.EnterEcho()));
        Assert.False(run.Play(new Decision.OpenAtlas()));
        Assert.False(run.Play(new Decision.Rest()));
        Assert.False(run.Play(new Decision.Venture(District.Foundry, true)));
        Assert.False(run.Play(new Decision.Act(Command.Attack(SkillId.Basic))));
        Assert.Equal(history, run.History);
    }
}
