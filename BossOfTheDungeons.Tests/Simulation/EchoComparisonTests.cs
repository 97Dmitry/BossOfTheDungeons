namespace BossOfTheDungeons.Tests.Simulation;

public sealed class EchoComparisonTests(ITestOutputHelper output)
{
    [Theory]
    [InlineData(CharacterClassEnum.Shadow, Ascendancy.Trickster)]
    [InlineData(CharacterClassEnum.Shadow, Ascendancy.Assassin)]
    [InlineData(CharacterClassEnum.Mage, Ascendancy.Elementalist)]
    public void CompareChangesFromTheSameCampaign(CharacterClassEnum heroClass, Ascendancy path)
    {
        var alternative = EchoPlan.For(path);
        Compare(heroClass, path, 100, 16,
            ("links", new EchoPlan(Links: alternative.Links)),
            ("infusion", new EchoPlan(Infusion: alternative.Infusion)),
            ("scouting", new EchoPlan(Scout: true)),
            ("combined", alternative));
    }

    [Theory]
    [InlineData(CharacterClassEnum.Shadow, Ascendancy.Trickster)]
    [InlineData(CharacterClassEnum.Shadow, Ascendancy.Assassin)]
    [InlineData(CharacterClassEnum.Mage, Ascendancy.Elementalist)]
    public void CheckNewLinksOnIndependentSeeds(CharacterClassEnum heroClass, Ascendancy path) =>
        Compare(heroClass, path, 200, 32, ("links", new EchoPlan(Links: EchoPlan.For(path).Links)));

    private void Compare(CharacterClassEnum heroClass, Ascendancy path, int start, int count,
        params (string Name, EchoPlan Plan)[] trials)
    {
        var build = Build.For(path);
        var control = Enumerable.Range(start, count)
            .Select(seed => Expedition.Classic(heroClass, seed, Strategy.Tactical, build).Play())
            .Where(run => run.EnteredEcho).ToArray();
        Assert.NotEmpty(control);
        int wins = control.Count(Won);
        output.WriteLine($"{path}, {start}–{start + count - 1}: entered {control.Length}/{count}, cleared {wins}.");
        var losses = control.Where(r => !Won(r)).Select(r => new BattleReview(r, r.Depth).Defeat!).ToArray();
        int immediate = losses.Count(r => !r.Escapes.IsEmpty && !r.LookedBack);
        int earlier = losses.Count(r => !r.Escapes.IsEmpty && r.LookedBack);
        output.WriteLine($"Deaths: {losses.Length}, survival on last round: {immediate}, from prior round: {earlier}.");

        foreach (var (name, plan) in trials)
        {
            int gained = 0, lost = 0;
            foreach (var original in control)
            {
                var test = Expedition.Classic(heroClass, original.Seed, Strategy.Tactical, build).Play(plan);
                Assert.Equal(CampaignPrefix(original), CampaignPrefix(test));
                Assert.Equal(plan.Infusion, test.Hero.Infusion);
                Assert.True(test.State is CampaignState.Completed or CampaignState.Fallen);
                if (plan.Links != null)
                    foreach (var (link, skill) in plan.Links) Assert.Equal(skill, test.Hero.Links[link]);
                if (Won(test) && !Won(original)) gained++;
                if (!Won(test) && Won(original)) lost++;
            }
            output.WriteLine($"{name}: cleared {wins + gained - lost}/{control.Length} (+{gained} -{lost})");
        }
    }

    private static bool Won(Campaign run) => run.State == CampaignState.Completed;
    private static IEnumerable<Decision> CampaignPrefix(Campaign run) =>
        run.History.TakeWhile(d => d is not Decision.EnterEcho);
}
