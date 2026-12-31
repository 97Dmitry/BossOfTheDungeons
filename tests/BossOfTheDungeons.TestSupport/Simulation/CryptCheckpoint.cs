namespace BossOfTheDungeons.Tests.Simulation;

// Leave the target camp untouched so the caller can still choose a trade, prayer or route.
internal static class CryptCheckpoint
{
    internal static Campaign Before(int depth, CharacterClassEnum kind = CharacterClassEnum.Warrior,
        int seed = 37, bool open = true, bool? bargain = null, RunRules rules = default)
    {
        var run = Campaign.Start("Свеча", kind, seed, rules);
        while (run.State == CampaignState.Camp && run.Depth < depth)
        {
            if (run.Cache is { } cache && open && run.Hero.Gold >= cache.Price)
                Assert.True(run.Play(new Decision.Cache(true)));
            if (run.Trade is { } offer && bargain != null)
                Assert.True(run.Play(new Decision.Bargain(bargain.Value && offer.CanAccept(run.Hero))));
            Prepare(run);
            Fight(run, run.Depth % Dungeon.BossInterval == 0 ? Route.Boss : Route.Treasury);
        }
        return run;
    }

    internal static void Prepare(Campaign run)
    {
        void Choose(Decision order) => Assert.True(run.Play(order), $"Seed {run.Seed}, floor {run.Depth} rejected {order}.");
        var hero = run.Hero;
        var build = PartyTactics.Plan(hero.Class);
        if (hero.Rules.SelfReliant)
            build = build with { Links = build.Links.Where(link => !Skill.IsReaction(link.Support)).ToArray() };
        PartyRelease.Train(hero, build, run.Cleared, Choose);
        int reserve = Shop.SkillPrice * build.Skills.Count(id => !hero.Knows(id));
        if (hero.Health * 4 < hero.Stats().Life * 3 && hero.Gold >= reserve + run.RestPrice)
            Choose(new Decision.Rest());
        PartyRelease.Refit(hero, run.Shop, run.Cleared, reserve, true, Choose);
    }

    internal static void Fight(Campaign run, Route route, Strategy strategy = Strategy.Tactical)
    {
        Assert.True(run.Play(new Decision.Enter(route)));
        while (run.Battle is { } battle)
            Assert.True(run.Play(new Decision.Act(Expedition.Move(run.Hero, battle, run.Seed, strategy,
                interrupt: strategy == Strategy.Tactical, empower: strategy == Strategy.Tactical))));
    }
}
