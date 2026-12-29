namespace BossOfTheDungeons.Tests.Simulation;

public sealed class EndgameTests(ITestOutputHelper output)
{
    // Separate from the per-path checks. Keep the links, path and tactical policy
    // identical, even in the control that spends all 20 points without a plan.
    [Fact]
    public void LateVictoriesRequirePreparationAndTheBreachCostsMoreThanPatrol()
    {
        int starts = 0, campaign = 0, echo = 0, patrol = 0, breach = 0;
        int frozen = 0, scattered = 0, basic = 0, alternating = 0, finals = 0;
        int frozenCrowns = 0, scatteredCrowns = 0;
        foreach (var kind in Enum.GetValues<CharacterClassEnum>())
            foreach (var path in Talents.Paths(kind))
            {
                var plan = ClassBuilds.For(kind, path);
                foreach (int seed in Enumerable.Range(3000, 12))
                {
                    Campaign Play(Build build, int lastGear = Dungeon.FinalDepth) =>
                        new Expedition(kind, seed, Strategy.Tactical, build)
                        {
                            IgnoreUniques = true,
                            LastGearFloor = lastGear
                        }.Play(training: Training.Path);

                    starts++;
                    var run = Play(plan);
                    var oldGear = Play(plan, 9);
                    var random = Play(plan with { Priorities = RandomGroups(seed) });
                    if (oldGear.State == CampaignState.Completed)
                    {
                        frozen++;
                        if (AtlasCheckpoint.FirstCrown(oldGear, true)) frozenCrowns++;
                    }
                    if (random.State == CampaignState.Completed)
                    {
                        scattered++;
                        if (AtlasCheckpoint.FirstCrown(random, true)) scatteredCrowns++;
                    }
                    if (run.Cleared >= Dungeon.CampaignDepth) campaign++;
                    if (run.Depth >= Dungeon.FinalDepth)
                    {
                        finals++;
                        var fight = new BattleReview(run, Dungeon.FinalDepth);
                        if (BasicWins(fight, alternate: false)) basic++;
                        if (BasicWins(fight, alternate: true)) alternating++;
                    }
                    if (run.State != CampaignState.Completed) continue;
                    echo++;
                    if (AtlasCheckpoint.FirstCrown(run, false)) patrol++;
                    if (AtlasCheckpoint.FirstCrown(run, true)) breach++;
                }
            }
        output.WriteLine($"Started {starts}, campaign {campaign}, Echo {echo}, gear 9 {frozen}, random groups {scattered}, " +
            $"basic/flask, guard/basic, tactical on floor 24 {basic}/{alternating}/{echo} of {finals}, " +
            $"patrol {patrol}, breach {breach}, " +
            $"gear 9 breach {frozenCrowns}, random groups breach {scatteredCrowns}");
        Assert.Equal(24 * 12, starts);
        Assert.True(echo >= 2 * frozen);
        Assert.True(100 * (echo - scattered) >= 15 * starts);
        Assert.True(2 * basic < echo);
        Assert.True(2 * alternating < echo);
        Assert.True(breach < patrol);
        Assert.True(5 * breach < 4 * echo);
        Assert.True(100 * (breach - Math.Max(frozenCrowns, scatteredCrowns)) >= 15 * starts);
    }

    internal static Talent[] RandomGroups(int seed, bool tactical = false)
    {
        var dice = new Dice((ulong)seed);
        var groups = Talents.For(tactical).ToArray();
        dice.Shuffle(groups);
        return groups.Take(5).SelectMany(g => new[]
        {
            g.Root, g.Junction, g.Nodes[2 + dice.Next(2)], g.Nodes[4 + dice.Next(2)]
        }).ToArray();
    }

    // Same health, flasks, reactions and opponents as in the real run.
    internal static bool BasicWins(BattleReview fight, bool alternate)
    {
        var battle = fight.Opening;
        while (!battle.Over)
        {
            var move = alternate && !battle.Guarded ? Command.Guard
                : Expedition.Move(fight.Hero, battle, fight.Seed, alternate ? Strategy.Basic : Strategy.Equipped);
            battle = new Combat(fight.Hero, battle, fight.Seed).Commit(move)!.Next;
        }
        return battle.Won;
    }
}
