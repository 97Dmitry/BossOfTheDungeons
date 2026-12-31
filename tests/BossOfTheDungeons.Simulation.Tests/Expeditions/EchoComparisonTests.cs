namespace BossOfTheDungeons.Tests.Simulation;

public sealed class EchoComparisonTests(ITestOutputHelper output)
{
    [Theory]
    [InlineData(CharacterClassEnum.Shadow, Ascendancy.Trickster)]
    [InlineData(CharacterClassEnum.Shadow, Ascendancy.Assassin)]
    [InlineData(CharacterClassEnum.Mage, Ascendancy.Elementalist)]
    public void LinksAndInfusionsLeaveTheCampaignUnchangedUntilEchoEntry(CharacterClassEnum heroClass, Ascendancy path)
    {
        var alternative = EchoPlan.For(path);
        Compare(heroClass, path, 100, 16,
            ("links", new EchoPlan(Links: alternative.Links)),
            ("infusion", new EchoPlan(Infusion: alternative.Infusion)),
            ("combined", alternative));
    }

    [Theory]
    [InlineData(CharacterClassEnum.Shadow, Ascendancy.Trickster)]
    [InlineData(CharacterClassEnum.Shadow, Ascendancy.Assassin)]
    [InlineData(CharacterClassEnum.Mage, Ascendancy.Elementalist)]
    public void EchoLinksPreserveCampaignDecisionsOnIndependentSeeds(CharacterClassEnum heroClass, Ascendancy path) =>
        Compare(heroClass, path, 200, 32, ("links", new EchoPlan(Links: EchoPlan.For(path).Links)));

    private void Compare(CharacterClassEnum heroClass, Ascendancy path, int firstSeed, int seedCount,
        params (string Name, EchoPlan Plan)[] trials)
    {
        var build = Build.For(path);
        var echoEntrants = Enumerable.Range(firstSeed, seedCount)
            .Select(seed => new Expedition(heroClass, seed, Strategy.Tactical, build).Play())
            .Where(run => run.EnteredEcho).ToArray();
        Assert.NotEmpty(echoEntrants);
        int wins = echoEntrants.Count(Won);
        output.WriteLine($"{path}, {firstSeed}–{firstSeed + seedCount - 1}: " +
            $"entered {echoEntrants.Length}/{seedCount}, cleared {wins}.");

        foreach (var (name, plan) in trials)
        {
            int gained = 0, lost = 0;
            foreach (var original in echoEntrants)
            {
                var variant = new Expedition(heroClass, original.Seed, Strategy.Tactical, build).Play(plan);
                Assert.Equal(CampaignPrefix(original), CampaignPrefix(variant));
                Assert.Equal(plan.Infusion, variant.Hero.Infusion);
                Assert.True(variant.State is CampaignState.Completed or CampaignState.Fallen);
                if (plan.Links != null)
                    foreach (var (link, skill) in plan.Links) Assert.Equal(skill, variant.Hero.Links[link]);
                if (Won(variant) && !Won(original)) gained++;
                if (!Won(variant) && Won(original)) lost++;
            }
            output.WriteLine($"{name}: cleared {wins + gained - lost}/{echoEntrants.Length} (+{gained} -{lost})");
        }
    }

    private static bool Won(Campaign run) => run.State == CampaignState.Completed;
    private static IEnumerable<Decision> CampaignPrefix(Campaign run) =>
        run.History.TakeWhile(d => d is not Decision.EnterEcho);
}
