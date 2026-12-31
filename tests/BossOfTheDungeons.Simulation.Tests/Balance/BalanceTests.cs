namespace BossOfTheDungeons.Tests.Simulation;

public sealed class BalanceTests(ITestOutputHelper output)
{
    [Theory]
    [InlineData(CharacterClassEnum.Warrior)]
    [InlineData(CharacterClassEnum.Shadow)]
    [InlineData(CharacterClassEnum.Mage)]
    public void EachPathCanFinishTheEchoAndTriggerReactions(CharacterClassEnum heroClass)
    {
        const int count = 16;
        foreach (var path in Talents.Paths(heroClass))
        {
            var build = Build.For(path);
            var expeditions = Enumerable.Range(100, count)
                .Select(seed => new Expedition(heroClass, seed, Strategy.Tactical, build)).ToArray();
            var runs = expeditions.Select(p => p.Play(training: Training.Path)).ToArray();
            int victories = runs.Count(r => r.Cleared >= Dungeon.CampaignDepth);
            int echo = runs.Count(r => r.Cleared == Dungeon.FinalDepth);
            int reactions = expeditions.Sum(e => e.Reactions);
            output.WriteLine($"{path}: {victories}/{count} campaigns, {echo} echoes; {reactions} reactions.");
            Assert.Contains(runs, r => r.Hero.Path == path && r.Cleared == Dungeon.FinalDepth);
            Assert.True(reactions > 0, $"{path} triggered no reactions on seeds 100–115.");
        }
    }

    [Theory]
    [InlineData(CharacterClassEnum.Warrior)]
    [InlineData(CharacterClassEnum.Shadow)]
    [InlineData(CharacterClassEnum.Mage)]
    public void GuardianClearRatesStayWithinBoundsForEachStrategy(CharacterClassEnum heroClass)
    {
        const int count = 128;
        foreach (var strategy in Enum.GetValues<Strategy>())
        {
            var expeditions = Enumerable.Range(0, count)
                .Select(seed => new Expedition(heroClass, seed, strategy)).ToArray();
            var runs = expeditions.Select(p => p.Play()).ToArray();
            var clears = Enumerable.Range(1, Dungeon.FinalDepth / Dungeon.BossInterval)
                .Select(i => runs.Count(r => r.Cleared >= Dungeon.BossInterval * i)).ToArray();
            var meanTicksByFloor = Enumerable.Range(1, Dungeon.FinalDepth)
                .Select(floor => expeditions.Where(run => run.BattleTimes.Count >= floor)
                    .Select(run => (double)run.BattleTimes[floor - 1] / Initiative.Tick)
                    .DefaultIfEmpty().Average());
            output.WriteLine($"{heroClass} / {strategy}: {string.Join(", ", clears)} of {count}, " +
                $"ticks: {string.Join(" ", meanTicksByFloor.Select(r => r.ToString("F1")))}");
            Assert.All(runs, run => Assert.True(run.State is CampaignState.Fallen or CampaignState.Completed));
            // Broad bounds catch balance regressions in the three bot strategies.
            int campaignWins = clears[Dungeon.CampaignDepth / Dungeon.BossInterval - 1];
            switch (strategy)
            {
                case Strategy.Basic:
                    Assert.InRange(clears[0], 0, count / 4);
                    break;
                case Strategy.Equipped:
                    Assert.InRange(campaignWins, 0, count / 4);
                    break;
                case Strategy.Tactical:
                    Assert.InRange(campaignWins, count / 2, count - 1);
                    // This control skips the subclass tree, interrupts and empowerment.
                    // Echo clearance is conditional on surviving floor 16.
                    Assert.InRange(clears[^2], 1, campaignWins * 60 / 100);
                    Assert.InRange(clears[^1], 0, campaignWins * 10 / 100);
                    break;
            }
        }
    }
}
