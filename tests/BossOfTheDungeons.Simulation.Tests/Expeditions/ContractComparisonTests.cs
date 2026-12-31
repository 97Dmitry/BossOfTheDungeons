namespace BossOfTheDungeons.Tests.Simulation;

public sealed class ContractComparisonTests(ITestOutputHelper output)
{
    [Theory]
    [InlineData(CharacterClassEnum.Warrior, Ascendancy.Berserker)]
    [InlineData(CharacterClassEnum.Shadow, Ascendancy.Trickster)]
    [InlineData(CharacterClassEnum.Mage, Ascendancy.Elementalist)]
    public void AllContractTypesYieldWearableRewardsAndPilgrimageChangesTheRoute(CharacterClassEnum heroClass, Ascendancy path)
    {
        var build = Build.For(path);
        var plan = new EchoPlan(Links: path == Ascendancy.Berserker ? null : EchoPlan.For(path).Links);
        // Include enough independent starts to exercise Haste under the initiative clock.
        const int starts = 64;
        var controls = Enumerable.Range(300, starts)
            .Select(seed => new Expedition(heroClass, seed, Strategy.Tactical, build).Play(plan))
            .Where(r => r.EnteredEcho).ToArray();
        Assert.NotEmpty(controls);
        output.WriteLine($"{path}, 300–{299 + starts}: entered {controls.Length}/{starts}, cleared {controls.Count(Won)}.");

        // Isolate signing from the decision to spend shards at the forge. Both
        // members of each pair use the same crafting policy, even if one runs out.
        var smiths = controls.Select(original =>
        {
            var smith = new Expedition(heroClass, original.Seed, Strategy.Tactical, build)
                .Play(plan with { Craft = true });
            Assert.Equal(Prefix(original), Prefix(smith));
            return smith;
        }).ToArray();
        Assert.True(smiths.Sum(r => r.Crafts) > 0);
        output.WriteLine($"No contract, craft True: {smiths.Sum(r => r.Crafts)} crafts, cleared {smiths.Count(Won)}.");

        foreach (bool craft in new[] { false, true })
        {
            var pairs = craft ? smiths : controls;
            foreach (var kind in Enum.GetValues<ContractKind>())
            {
                int signed = 0, earned = 0, worn = 0, forged = 0, crafts = 0, changed = 0, gained = 0, lost = 0;
                foreach (var original in pairs)
                {
                    var bot = new Expedition(heroClass, original.Seed, Strategy.Tactical, build);
                    var result = bot.Play(plan with { Contract = kind, Craft = craft });
                    Assert.Equal(Prefix(original), Prefix(result));
                    var orders = result.History.OfType<Decision.Sign>().ToArray();
                    Assert.InRange(orders.Length, 1, 2);
                    Assert.All(orders, d => Assert.Equal(kind, d.Kind));
                    Assert.InRange(bot.RewardsEarned, 0, orders.Length);
                    Assert.InRange(bot.RewardsForged, 0, craft ? bot.RewardsEarned : 0);
                    Assert.InRange(bot.RewardsEquipped, 0, bot.RewardsEarned);
                    signed += orders.Length;
                    earned += bot.RewardsEarned;
                    worn += bot.RewardsEquipped;
                    forged += bot.RewardsForged;
                    crafts += result.Crafts;
                    // Only compare passages that both characters reached.
                    changed += Routes(original).Zip(Routes(result)).Count(pair => pair.First != pair.Second);
                    if (Won(result) && !Won(original)) gained++;
                    if (Won(original) && !Won(result)) lost++;
                }
                Assert.True(worn > 0, $"{path} {kind}, craft {craft}: {signed} signed, {earned} earned, none worn");
                if (craft) Assert.True(forged > 0, $"{path} {kind}: {earned} earned, none forged");
                else Assert.Equal(0, crafts);
                if (kind == ContractKind.Pilgrimage) Assert.True(changed > 0);
                output.WriteLine($"{kind}, craft {craft}: {signed} signed, {earned} earned, " +
                    $"{worn} worn, {forged} forged, {crafts} crafts, {changed} routes changed, " +
                    $"cleared {pairs.Count(Won) + gained - lost} (+{gained} -{lost}).");
            }
        }
    }

    private static bool Won(Campaign run) => run.State == CampaignState.Completed;
    private static IEnumerable<Decision> Prefix(Campaign run) => run.History.TakeWhile(d => d is not Decision.EnterEcho);
    private static IEnumerable<Route> Routes(Campaign run) =>
        run.History.OfType<Decision.Enter>().Skip(Dungeon.CampaignDepth).Select(d => d.Route);
}
