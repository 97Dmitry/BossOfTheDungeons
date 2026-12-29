namespace BossOfTheDungeons.Tests.Simulation;

internal static class AtlasVoyages
{
    internal sealed class Voyage
    {
        public int Lost;
        public int LostEssences;
        public int[] Finished { get; } = new int[Atlas.LastRank];
        public int[] Defeats { get; } = new int[Enum.GetValues<District>().Length];
    }

    internal static Campaign Copy(Campaign source)
    {
        var copy = source.Restart();
        foreach (var decision in source.History) Assert.True(copy.Play(decision));
        return copy;
    }

    internal static void Sail(Campaign run, Voyage totals, bool peril,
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
                    do
                    {
                        Assert.True(run.Play(new Decision.Venture(district, peril)));
                        if (run.OpeningDefeat == null) AtlasCheckpoint.Finish(run);
                        else Assert.Equal(ReturnKind.Lost, city.LastReturn!.Kind);
                    } while (run.State == CampaignState.Crossroads);
                    var trip = city.LastReturn!;
                    if (trip.Kind != ReturnKind.Lost) break;
                    totals.Lost++;
                    totals.LostEssences += trip.Cargo.Essences.Length;
                    totals.Defeats[(int)district]++;
                    if (attempt == 4) return;
                }
            }
            Assert.Equal(rank + 1, city.Crowns);
            totals.Finished[rank]++;
        }
        Assert.Equal(circles == Atlas.LastRank, city.Complete);
    }
}
