namespace BossOfTheDungeons.Tests.Simulation;

public sealed class BalanceTests(ITestOutputHelper output)
{
    [Theory]
    [InlineData(CharacterClassEnum.Warrior)]
    [InlineData(CharacterClassEnum.Shadow)]
    [InlineData(CharacterClassEnum.Mage)]
    public void EachSpecializationHasAPlayableBuild(CharacterClassEnum heroClass)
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
            Assert.True(reactions > 0);
        }
    }

    [Theory]
    [InlineData(CharacterClassEnum.Warrior)]
    [InlineData(CharacterClassEnum.Shadow)]
    [InlineData(CharacterClassEnum.Mage)]
    public void CompareStrategies(CharacterClassEnum heroClass)
    {
        const int count = 128;
        foreach (var strategy in Enum.GetValues<Strategy>())
        {
            var parties = Enumerable.Range(0, count)
                .Select(seed => new Expedition(heroClass, seed, strategy)).ToArray();
            var runs = parties.Select(p => p.Play()).ToArray();
            var clears = Enumerable.Range(1, Dungeon.FinalDepth / Dungeon.BossInterval)
                .Select(i => runs.Count(r => r.Cleared >= Dungeon.BossInterval * i)).ToArray();
            var rounds = Enumerable.Range(1, Dungeon.FinalDepth)
                .Select(i => parties.Where(p => p.BattleTimes.Count >= i).Select(p => (double)p.BattleTimes[i - 1] / Initiative.Tick).DefaultIfEmpty().Average());
            output.WriteLine($"{heroClass} / {strategy}: {string.Join(", ", clears)} of {count}, " +
                $"ticks: {string.Join(" ", rounds.Select(r => r.ToString("F1")))}");
            Assert.All(runs, run => Assert.True(run.State is CampaignState.Fallen or CampaignState.Completed));
            // Deliberately broad bounds: this is a regression alarm, not a human win-rate estimate.
            int campaign = clears[Dungeon.CampaignDepth / Dungeon.BossInterval - 1];
            switch (strategy)
            {
                case Strategy.Basic:
                    Assert.InRange(clears[0], 0, count / 4);
                    break;
                case Strategy.Equipped:
                    Assert.InRange(campaign, 0, count / 4);
                    break;
                case Strategy.Tactical:
                    Assert.InRange(campaign, count / 2, count - 1);
                    // This control skips the subclass tree, interrupts and empowerment.
                    // On seeds 0–127, among heroes clearing floor 16, Warrior/Shadow/Mage
                    // clear floor 20 at 32%/54%/45% and floor 24 at 0%/1.6%/0%.
                    // Broad ceilings flag regressions while allowing ordinary variation.
                    Assert.InRange(clears[^2], 1, campaign * 60 / 100);
                    Assert.InRange(clears[^1], 0, campaign * 10 / 100);
                    break;
            }
        }
    }
}
