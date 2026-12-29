namespace BossOfTheDungeons.Tests.Simulation;

internal static class AtlasCheckpoint
{
    private static readonly Decision[] Decisions = new Expedition(CharacterClassEnum.Warrior, 100,
        Strategy.Tactical, ClassBuilds.For(CharacterClassEnum.Warrior, Ascendancy.Berserker))
        .Play(training: Training.Path).History.ToArray();

    private const int TacticalSeed = 104;
    private static readonly Decision[] TacticalDecisions = new Expedition(CharacterClassEnum.Warrior, TacticalSeed,
        Strategy.Tactical, ClassBuilds.For(CharacterClassEnum.Warrior, Ascendancy.Berserker), tactical: true)
        .Play(training: Training.Path).History.ToArray();

    public static Campaign CompletedTactical() => Complete(Campaign.Start("Дозор", CharacterClassEnum.Warrior, TacticalSeed), TacticalDecisions);
    public static Campaign Completed() => Complete(Campaign.Start("Дозор", CharacterClassEnum.Warrior, 100, tactical: false), Decisions);

    private static Campaign Complete(Campaign run, Decision[] history)
    {
        foreach (var action in history) Assert.True(run.Play(action));
        Assert.Equal(CampaignState.Completed, run.State);
        return run;
    }

    public static Campaign Open() => Open(Completed());
    public static Campaign OpenTactical() => Open(CompletedTactical());

    public static Campaign AfterThreeCrowns()
    {
        var game = new Expedition(CharacterClassEnum.Warrior, TacticalSeed, Strategy.Tactical,
            ClassBuilds.For(CharacterClassEnum.Warrior, Ascendancy.Berserker), tactical: true);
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

    private static Campaign Open(Campaign run)
    {
        Assert.True(run.Play(new Decision.OpenAtlas()));
        return run;
    }

    public static Campaign OpenWithoutUniques(int seed) => OpenWithoutUniques(seed, tactical: false);
    public static Campaign OpenWithoutUniquesTactical(int seed) => OpenWithoutUniques(seed, tactical: true);

    private static Campaign OpenWithoutUniques(int seed, bool tactical)
    {
        var build = ClassBuilds.For(CharacterClassEnum.Warrior, Ascendancy.Berserker);
        var game = new Expedition(CharacterClassEnum.Warrior, seed, Strategy.Tactical, build, tactical) { IgnoreUniques = true };
        var run = game.Play(training: Training.Path);
        Assert.True(run.Play(new Decision.OpenAtlas()));
        return run;
    }

    // Each stake gets the same hero at the same instant. Do not spend earnings between attempts.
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
                Finish(run);
            } while (run.State == CampaignState.Crossroads);
            if (run.Atlas!.LastReturn!.Kind is ReturnKind.Conquered or ReturnKind.Crowned) return;
        }
        Assert.Fail($"Could not finish {district} at rank {run.Atlas!.Rank}.");
    }
}
