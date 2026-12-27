namespace BossOfTheDungeons.Tests.Simulation;

internal static class AtlasCheckpoint
{
    private static readonly Decision[] Decisions = new Expedition(CharacterClassEnum.Warrior, 100,
        Strategy.Tactical, Build.For(Ascendancy.Berserker)).Play().History.ToArray();

    public static Campaign Completed()
    {
        var run = Campaign.Start("Дозор", CharacterClassEnum.Warrior, 100);
        foreach (var action in Decisions) Assert.True(run.Play(action));
        Assert.Equal(CampaignState.Completed, run.State);
        return run;
    }

    public static Campaign Open()
    {
        var run = Completed();
        Assert.True(run.Play(new Decision.OpenAtlas()));
        return run;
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
