namespace BossOfTheDungeons.Tests.Simulation;

internal static class AtlasVoyages
{
    internal sealed class Voyage
    {
        public int Attempts;
        public int Lost;
        public int Fights;
        public int Rounds;
        public int Gold;
        public int Shards;
        public int LostGear;
        public int LostEssences;
        public int[] Finished { get; } = new int[Atlas.LastRank];
        public int[] Defeats { get; } = new int[Enum.GetValues<District>().Length];
    }

    internal sealed class Pair
    {
        public int Fights;
        public int SafeWins;
        public int RiskWins;
        public int Saved;
        public int Lost;
        public int AtRisk;
        public int LostCargo;
    }

    internal static Campaign Copy(Campaign source)
    {
        var copy = source.Restart();
        foreach (var decision in source.History) Assert.True(copy.Play(decision));
        return copy;
    }


    // Only refit at the refuge. Optional paired fights follow the frozen patrol branch.
    internal static void Sail(Campaign run, Voyage totals, bool peril, Pair[]? pairs = null,
        Action? refit = null, Action<Campaign>? retrain = null, int circles = Atlas.LastRank)
    {
        Assert.True(run.Play(new Decision.OpenAtlas()));
        var city = run.Atlas!;
        retrain?.Invoke(run);
        foreach (var skill in run.Hero.Skills)
            Assert.True(run.Play(new Decision.Shape(skill, Facets.For(skill).First)));

        for (int rank = 0; rank < circles; rank++)
        {
            foreach (var district in Enum.GetValues<District>())
            {
                for (int attempt = 1; ; attempt++)
                {
                    refit?.Invoke();
                    totals.Attempts++;
                    do
                    {
                        if (pairs != null) Compare(run, district, pairs[rank]);
                        Assert.True(run.Play(new Decision.Venture(district, peril)));
                        if (run.OpeningDefeat == null) AtlasCheckpoint.Finish(run);
                        else Assert.Equal(ReturnKind.Lost, city.LastReturn!.Kind);
                        totals.Fights++;
                    } while (run.State == CampaignState.Crossroads);
                    var trip = city.LastReturn!;
                    totals.Rounds += trip.Rounds;
                    if (trip.Kind != ReturnKind.Lost)
                    {
                        totals.Gold += trip.Cargo.Gold;
                        totals.Shards += trip.Cargo.Shards;
                        break;
                    }
                    totals.Lost++;
                    totals.Defeats[(int)district]++;
                    totals.LostGear += trip.Cargo.Drops.Length;
                    totals.LostEssences += trip.Cargo.Essences.Length;
                    if (attempt == 4) return;
                }
            }
            Assert.Equal(rank + 1, city.Crowns);
            totals.Finished[rank]++;
        }
        Assert.Equal(circles == Atlas.LastRank, city.Complete);
    }

    // The counterfactual starts before choosing a stake, with the same mana pool, flasks and prior alarm.
    private static void Compare(Campaign run, District district, Pair pair)
    {
        bool Win(bool peril)
        {
            var room = run.Scout(new Decision.Venture(district, peril))!;
            var battle = Battle.Begin(run.Hero, room);
            while (!battle.Over)
            {
                var action = Expedition.Move(run.Hero, battle, run.Seed, Strategy.Tactical, interrupt: true, empower: true);
                battle = new Combat(run.Hero, battle, run.Seed).Preview(action)!.Next;
            }
            return battle.Won;
        }

        bool patrol = Win(false), breach = Win(true);
        int cargo = run.Atlas!.Cargo.Drops.Length;
        pair.Fights++;
        pair.AtRisk += cargo;
        if (patrol) pair.SafeWins++;
        if (breach) pair.RiskWins++;
        if (!patrol && breach) pair.Saved++;
        if (patrol && !breach)
        {
            pair.Lost++;
            pair.LostCargo += cargo;
        }
    }
}
