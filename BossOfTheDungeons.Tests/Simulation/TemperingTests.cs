using static BossOfTheDungeons.Tests.Simulation.AtlasComparisonTests;

namespace BossOfTheDungeons.Tests.Simulation;

public sealed class TemperingTests(ITestOutputHelper output)
{
    private sealed class Duels
    {
        public int Changed, Gained, Lost, RoundsBefore, RoundsAfter, FlasksBefore, FlasksAfter, BothWon;

        public void Record(EncounterTrial before, EncounterTrial after)
        {
            if (before != after) Changed++;
            if (!before.Won && after.Won) Gained++;
            if (before.Won && !after.Won) Lost++;
            if (!before.Won || !after.Won) return;
            BothWon++;
            RoundsBefore += before.Rounds;
            RoundsAfter += after.Rounds;
            FlasksBefore += before.Flasks;
            FlasksAfter += after.Flasks;
        }
    }

    private sealed class Journeys
    {
        public int Count, Before, After, Gained, Lost, TripsLostBefore, TripsLostAfter;
        public string? Gain, Cost;

        public void Record(Campaign before, Campaign after, ForgeStrategy.Work order)
        {
            Count++;
            int prior = before.Atlas?.Crowns ?? 0, actual = after.Atlas?.Crowns ?? 0;
            if (prior == Atlas.LastRank) Before++;
            if (actual == Atlas.LastRank) After++;
            TripsLostBefore += before.Atlas?.Losses.Count ?? 0;
            TripsLostAfter += after.Atlas?.Losses.Count ?? 0;
            string Example() => $"{after.Hero.Path} {after.Seed} after {order.Battles} fights, " +
                $"{order.Slot} {order.Plan.Original.Affixes[order.Plan.Affix]}, crowns {prior}→{actual}";
            if (actual == Atlas.LastRank && prior < actual)
            {
                Gained++;
                Gain ??= Example();
            }
            if (prior == Atlas.LastRank && actual < prior)
            {
                Lost++;
                Cost ??= Example();
            }
        }
    }

    [Fact]
    public void CompareTheFirstPaidTemperWithDecliningAndReplayEveryOutcomeOnTheSameItem()
    {
        int[] tiers = [Modifier.ExceptionalTier, 1, 4];
        var duels = tiers.ToDictionary(t => t, _ => new Duels());
        var journeys = tiers.ToDictionary(t => t, _ => new Journeys());
        foreach (var (_, kind, path) in EssenceRouteTests.Builds)
            foreach (int seed in Enumerable.Range(60000, 512))
            {
                var plan = BuildPairs.For(kind, path).A.Plan;
                Campaign Play(ForgeStrategy smith)
                {
                    var game = new Expedition(kind, seed, Strategy.Tactical, plan) { IgnoreUniques = true, Forge = smith };
                    var run = game.Play(training: Training.Path);
                    if (run.State == CampaignState.Completed) Sail(run, new Voyage(), true, refit: game.Refit);
                    return run;
                }

                var forge = new ForgeStrategy { StopAtFirstTemper = true };
                var paid = Play(forge);
                if (forge.Orders.LastOrDefault() is not { Plan.Temper: true } work) continue;
                var declined = Play(new ForgeStrategy { StopAtFirstTemper = true, DeclineTemper = true });
                Assert.Equal(declined.History.Take(work.DecisionIndex), paid.History.Take(work.DecisionIndex));
                Assert.Equal(declined.EssenceCrafts + 1, paid.EssenceCrafts);
                journeys[work.Tier].Record(declined, paid, work);

                // Only the following four isolated fights get hypothetical items. Both
                // complete runs above use the actual earned materials and rolled stats.
                var fight = new BattleReview(paid, work.Battles + 1);
                var inventory = fight.Hero.Inventory;
                Assert.Equal(work.Tier, inventory.Equipped[work.Slot].Affixes[work.Plan.Affix].Tier);
                EncounterTrial Wearing(Item item)
                {
                    inventory.Backpack.Add(item);
                    Assert.True(inventory.Equip(inventory.Bag.Count - 1, work.Slot));
                    return EncounterTrial.Play(fight.Hero, fight.Opening.Room, seed);
                }
                var before = Wearing(work.Plan.Original);
                for (int band = 0; band < work.Plan.Bands.Length; band++)
                {
                    int tier = work.Plan.Bands[band].Tier;
                    var trial = Wearing(work.Plan.Preview(band, false));
                    if (tier == 1) Assert.Equal(before, trial);
                    duels[tier].Record(before, trial);
                }
            }
        int paired = journeys.Values.Sum(j => j.Count);
        foreach (int tier in tiers)
        {
            var d = duels[tier];
            var j = journeys[tier];
            output.WriteLine($"Temper trial {tier}: changed {d.Changed}/{paired} (+{d.Gained} -{d.Lost}), " +
                $"joint wins {d.BothWon}, rounds {d.RoundsBefore}→{d.RoundsAfter}, flasks {d.FlasksBefore}→{d.FlasksAfter}");
            output.WriteLine($"Temper run {tier}: {j.Count} paid, III {j.Before}→{j.After} (+{j.Gained} -{j.Lost}), " +
                $"expeditions lost {j.TripsLostBefore}→{j.TripsLostAfter}, gained [{j.Gain}], lost [{j.Cost}]");
            Assert.Equal(j.After, j.Before + j.Gained - j.Lost);
            Assert.True(j.Count > 0);
        }
        Assert.True(journeys[Modifier.ExceptionalTier].Gained > 0);
        Assert.True(journeys[4].Lost > 0);
        Assert.True(duels[Modifier.ExceptionalTier].RoundsBefore > duels[Modifier.ExceptionalTier].RoundsAfter);
        Assert.True(duels[4].RoundsBefore < duels[4].RoundsAfter);
    }
}
