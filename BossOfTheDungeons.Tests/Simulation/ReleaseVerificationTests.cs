namespace BossOfTheDungeons.Tests.Simulation;

public sealed class ReleaseVerificationTests(ITestOutputHelper output)
{
    [Fact]
    public void EveryGuardianGivesTwoDifferentPagesAcrossCampaignAndEcho()
    {
        const int samples = 4096;
        var first = Grimoire.All.ToDictionary(id => id, _ => 0);
        var both = Grimoire.All.ToDictionary(id => id, _ => 0);
        foreach (int seed in Enumerable.Range(10_000, samples))
        {
            var random = new RunRandom(seed);
            var known = new HashSet<SkillId>();
            for (int depth = Dungeon.BossInterval; depth <= Dungeon.FinalDepth; depth += Dungeon.BossInterval)
            {
                var room = Dungeon.Generate(random, depth, Route.Boss);
                var pages = Rewards.GuardianPages(random, room, known);
                Assert.Equal(room.Enemies.Count, pages.Length);
                for (int i = 0; i < pages.Length; i++)
                {
                    var id = pages[i];
                    Assert.Equal(room.Enemies[i].Kind, Skill.Get(id).Source);
                    Assert.True(known.Add(id));
                    if (depth <= Dungeon.CampaignDepth) first[id]++;
                    both[id]++;
                }
            }
            Assert.Equal(8, known.Count);
        }
        foreach (var id in Grimoire.All)
        {
            output.WriteLine($"{id}: first {first[id]}, through Echo {both[id]} / {samples}");
            // Broad regression bands around 1/3 and 2/3, conditional on both victories.
            Assert.InRange(first[id], samples * 28 / 100, samples * 39 / 100);
            Assert.InRange(both[id], samples * 61 / 100, samples * 72 / 100);
        }
    }

    [Theory]
    [InlineData(CharacterClassEnum.Warrior)]
    [InlineData(CharacterClassEnum.Shadow)]
    [InlineData(CharacterClassEnum.Mage)]
    public void AFreeFourthSlotIsComparedWithRealTrophiesOnFreshSeeds(CharacterClassEnum heroClass)
    {
        foreach (var path in Talents.Paths(heroClass))
        {
            int campaign = 0, withPage = 0, controlWins = 0, wins = 0, gained = 0, lost = 0;
            int eligible = 0, users = 0, uses = 0, patrol = 0, breach = 0;
            foreach (int seed in Enumerable.Range(1200, 24))
            {
                Campaign Play(Training policy) =>
                    new Expedition(heroClass, seed, Strategy.Tactical, Build.For(path)).Play(training: policy);
                var control = Play(Training.Schools);
                var variant = Play(Training.Trophies);
                var prefix = variant.History.TakeWhile(d => d is not Decision.SetSkill { Index: 3 }).ToArray();
                Assert.Equal(prefix, control.History.Take(prefix.Length));
                Assert.DoesNotContain(control.History, d => d is Decision.SetSkill { Index: 3 });
                if (prefix.Length == variant.History.Count)
                {
                    Assert.True(variant.Cleared < Schools.SchoolFloor);
                    Assert.Equal(control.History.Count, prefix.Length);
                    continue;
                }

                eligible++;
                int casts = variant.History.OfType<Decision.Act>().Count(d => Grimoire.All.Contains(d.Command.Skill));
                if (casts > 0) users++;
                uses += casts;
                if (control.Cleared >= Dungeon.CampaignDepth) campaign++;
                if (variant.Cleared >= Dungeon.CampaignDepth) withPage++;
                bool controlWon = control.State == CampaignState.Completed;
                bool variantWon = variant.State == CampaignState.Completed;
                if (controlWon) controlWins++;
                if (controlWon && !variantWon) lost++;
                if (!variantWon) continue;
                wins++;
                if (!controlWon) gained++;
                Assert.Equal(8, variant.Hero.Trophies.Count);
                if (FirstCrown(variant, peril: false)) patrol++;
                if (FirstCrown(variant, peril: true)) breach++;
            }
            output.WriteLine($"{path}: eligible {eligible}, users {users}, casts {uses}, " +
                $"campaign {campaign}→{withPage}, Echo {controlWins}→{wins} (+{gained} -{lost}), " +
                $"crowns patrol {patrol} / breach {breach}");
            Assert.Equal(wins, controlWins + gained - lost);
            Assert.True(users > 0, $"The {path} build never used a trophy.");
            Assert.True(patrol > 0, $"The {path} build never earned a crown on patrol.");
            Assert.True(breach > 0, $"The {path} build never earned a crown in the breach.");
        }
    }

    // Each stake gets the same hero at the same instant. Do not spend earnings between attempts.
    private static bool FirstCrown(Campaign source, bool peril)
    {
        var run = Campaign.Start(source.Hero.Name, source.Hero.Class, source.Seed);
        foreach (var decision in source.History) Assert.True(run.Play(decision));
        Assert.True(run.Play(new Decision.OpenAtlas()));
        foreach (var district in Enum.GetValues<District>())
        {
            for (int attempt = 1; attempt <= 4; attempt++)
            {
                do
                {
                    Assert.True(run.Play(new Decision.Venture(district, peril)));
                    AtlasCheckpoint.Finish(run);
                } while (run.State == CampaignState.Crossroads);
                if (run.Atlas!.LastReturn!.Kind != ReturnKind.Lost) break;
                if (attempt == 4) return false;
            }
        }
        Assert.Equal(1, run.Atlas!.Crowns);
        Assert.True(run.Hero.Trophies.SetEquals(Grimoire.All));
        return true;
    }
}
