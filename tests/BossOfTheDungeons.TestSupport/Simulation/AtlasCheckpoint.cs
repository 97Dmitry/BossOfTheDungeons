namespace BossOfTheDungeons.Tests.Simulation;

internal static class AtlasCheckpoint
{
    // This Berserker finishes the Echo and can earn all three crowns on seed 104.
    private const int Seed = 104;
    private static readonly Decision[] Decisions = new Expedition(CharacterClassEnum.Warrior, Seed,
        Strategy.Tactical, ClassBuilds.For(CharacterClassEnum.Warrior, Ascendancy.Berserker))
        .Play(training: Training.Path).History.ToArray();

    public static Campaign Completed()
    {
        var run = Campaign.Start("Дозор", CharacterClassEnum.Warrior, Seed);
        foreach (var action in Decisions) Assert.True(run.Play(action));
        Assert.Equal(CampaignState.Completed, run.State);
        return run;
    }

    public static Campaign AfterThreeCrowns()
    {
        var game = new Expedition(CharacterClassEnum.Warrior, Seed, Strategy.Tactical,
            ClassBuilds.For(CharacterClassEnum.Warrior, Ascendancy.Berserker));
        var run = game.Play(training: Training.Path);
        Assert.True(run.Play(new Decision.OpenAtlas()));
        for (int circle = 0; circle < Atlas.LastRank; circle++)
        {
            foreach (var district in new[] { District.Gardens, District.Observatory, District.Foundry, District.Heart })
                Conquer(run, district);
            game.Refit();
        }
        return run;
    }

    public static Campaign Open()
    {
        var run = Completed();
        Assert.True(run.Play(new Decision.OpenAtlas()));
        return run;
    }

    public static Campaign OpenWithoutUniques(int seed)
    {
        var build = ClassBuilds.For(CharacterClassEnum.Warrior, Ascendancy.Berserker);
        var game = new Expedition(CharacterClassEnum.Warrior, seed, Strategy.Tactical, build) { IgnoreUniques = true };
        var run = game.Play(training: Training.Path);
        Assert.True(run.Play(new Decision.OpenAtlas()));
        return run;
    }

    // Both stakes start with the equipment and gold the hero had on leaving the Echo.
    public static bool FirstCrown(Campaign source, bool peril)
    {
        var run = source.Restart();
        foreach (var decision in source.History) Assert.True(run.Play(decision));
        Assert.True(run.Play(new Decision.OpenAtlas()));
        bool won = PlayFirstCircle(run, peril);
        Assert.True(source.Hero.Trophies.IsSubsetOf(run.Hero.Trophies));
        return won;
    }

    // The caller may change gear or the skill bar in the refuge before the first trip.
    internal static bool PlayFirstCircle(Campaign run, bool peril)
    {
        Assert.Equal(0, run.Atlas!.Encounters);
        foreach (var district in Enum.GetValues<District>())
        {
            for (int attempt = 1; attempt <= 4; attempt++)
            {
                do
                {
                    Assert.True(run.Play(new Decision.Venture(district, peril)));
                    if (run.OpeningDefeat == null) Finish(run);
                } while (run.State == CampaignState.Crossroads);
                if (run.Atlas!.LastReturn!.Kind != ReturnKind.Lost) break;
                if (attempt == 4) return false;
            }
        }
        Assert.Equal(1, run.Atlas!.Crowns);
        return true;
    }

    public static void Finish(Campaign run)
    {
        Assert.NotNull(run.Battle);
        while (run.Battle is { } battle)
        {
            var move = Expedition.Move(run.Hero, battle, run.Seed, Strategy.Tactical, interrupt: true, empower: true);
            Assert.True(run.Play(new Decision.Act(move)));
        }
    }

    public static void Lose(Campaign run)
    {
        // Basic hits can still carry a strong build through the first encounter.
        var district = run.Battle!.Room.Visit!.District;
        while (true)
        {
            while (run.Battle is { } battle)
            {
                int target = Enumerable.Range(0, battle.Enemies.Count).First(i => battle.Enemies[i].Alive);
                Assert.True(run.Play(new Decision.Act(Command.Attack(SkillId.Basic, target))));
            }
            if (run.State != CampaignState.Crossroads) break;
            Assert.True(run.Play(new Decision.Venture(district, true)));
        }
        Assert.Equal(ReturnKind.Lost, run.Atlas!.LastReturn!.Kind);
    }

    public static void Conquer(Campaign run, District district)
    {
        for (int attempt = 0; attempt < 12; attempt++)
        {
            do
            {
                Assert.True(run.Play(new Decision.Venture(district, false)));
                if (run.OpeningDefeat == null) Finish(run);
            } while (run.State == CampaignState.Crossroads);
            if (run.Atlas!.LastReturn!.Kind is ReturnKind.Conquered or ReturnKind.Crowned) return;
        }
        Assert.Fail($"Could not finish {district} at rank {run.Atlas!.Rank}.");
    }
}
