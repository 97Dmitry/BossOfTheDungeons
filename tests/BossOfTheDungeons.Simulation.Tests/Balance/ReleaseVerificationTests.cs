namespace BossOfTheDungeons.Tests.Simulation;

public sealed class ReleaseVerificationTests(ITestOutputHelper output)
{
    [Fact]
    public void FirstPageFrequencyMatchesEachEnemyCategory()
    {
        const int samples = 10_000;
        var empty = new HashSet<SkillId>();
        Check("Plain", 4, random => Dungeon.Generate(random, 1, Route.Shelter));
        Check("Trait", 8, random => Dungeon.Generate(random, 1, Route.Altar));
        Check("Hunter", 12, random => Dungeon.Generate(random, 5, Route.Altar));
        Check("Guardian", 25, random => Dungeon.Generate(random, 4, Route.Boss));
        Check("Twin", 30, random => Dungeon.Generate(random, 20, Route.Boss));
        Check("Ruler", 35, random => AtlasRooms.Generate(random, 3, new Decision.Venture(District.Foundry, false),
            1, Atlas.Stages, 0, empty));

        void Check(string label, int chance, Func<RunRandom, Dungeon> generate)
        {
            int drops = 0;
            foreach (int seed in Enumerable.Range(20_000, samples))
            {
                var random = new RunRandom(seed);
                var room = generate(random);
                // Keep the first position's stream intact and exclude all other rolls.
                var foe = room.Enemies[0];
                Assert.Equal(chance, Grimoire.Chance(room, foe));
                var pages = Grimoire.Roll(random, room with { Enemies = [foe] }, empty);
                if (pages.IsEmpty) continue;
                Assert.Contains(Assert.Single(pages), Grimoire.Pages(foe.Kind));
                drops++;
            }
            output.WriteLine($"{label}: {drops}/{samples} at {chance}%");
            double p = chance / 100.0;
            Assert.True(Math.Abs(drops - samples * p) <= 4 * Math.Sqrt(samples * p * (1 - p)), label);
        }
    }

    [Fact]
    public void EachGuardianCanDropOneUnknownPageInCampaignAndEcho()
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
                var pages = Grimoire.Roll(random, room, known);
                Assert.InRange(pages.Length, 0, room.Enemies.Count);
                foreach (var id in pages)
                {
                    Assert.Contains(room.Enemies, foe => Skill.Get(id).Source == foe.Kind);
                    Assert.True(known.Add(id));
                    if (depth <= Dungeon.CampaignDepth) first[id]++;
                    both[id]++;
                }
            }
            Assert.InRange(known.Count, 0, 8);
        }
        foreach (var id in Grimoire.All)
        {
            output.WriteLine($"{id}: first {first[id]}, through Echo {both[id]} / {samples}");
            // Every guardian appears once in each region. The second draw skips
            // known pages, so the expected number of distinct pages is .25 + .30.
            int pool = Grimoire.Pages(Skill.Get(id).Source!.Value).Length;
            Check(first[id], .25 / pool);
            Check(both[id], .55 / pool);

            void Check(int observed, double p) =>
                Assert.True(Math.Abs(observed - samples * p) <= 4 * Math.Sqrt(samples * p * (1 - p)), id.ToString());
        }
    }

    [Fact]
    public void EquippingNeedlesAndThenLinkingFanEachChangeTwinGuardianOutcomes()
    {
        const CharacterClassEnum kind = CharacterClassEnum.Shadow;
        var build = ClassBuilds.For(kind, Ascendancy.Trickster);
        var fights = new List<(EncounterTrial Empty, EncounterTrial Needles, EncounterTrial Fan)>();
        int reached = 0;
        foreach (int seed in Enumerable.Range(7300, 128))
        {
            var run = new Expedition(kind, seed, Strategy.Tactical, build).Play(training: Training.Path);
            for (int depth = Dungeon.CampaignDepth + Dungeon.BossInterval; depth <= run.Depth; depth += Dungeon.BossInterval)
            {
                reached++;
                var fight = new BattleReview(run, depth);
                var hero = fight.Hero;
                if (!hero.Trophies.Contains(SkillId.Needles)) continue;
                Assert.Equal(3, hero.Skills.Count);
                Assert.False(hero.Links.ContainsKey(Support.Fan));
                EncounterTrial Play() => EncounterTrial.Play(hero, fight.Opening.Room, seed);
                var empty = Play();
                Assert.True(hero.SetSkill(3, SkillId.Needles));
                var needles = Play();
                Assert.True(hero.Link(Support.Fan, SkillId.Needles));
                fights.Add((empty, needles, Play()));
            }
        }
        int pageChanges = fights.Count(f => f.Empty != f.Needles);
        int fanChanges = fights.Count(f => f.Needles != f.Fan);
        var wins = fights.Where(f => f.Empty.Won && f.Needles.Won && f.Fan.Won).ToArray();
        output.WriteLine($"Needles known at {fights.Count}/{reached} gates, changes {pageChanges}/{fanChanges}, " +
            $"wins {fights.Count(f => f.Empty.Won)}→{fights.Count(f => f.Needles.Won)}→{fights.Count(f => f.Fan.Won)}, " +
            $"page +{fights.Count(f => !f.Empty.Won && f.Needles.Won)} -{fights.Count(f => f.Empty.Won && !f.Needles.Won)}, " +
            $"fan +{fights.Count(f => !f.Needles.Won && f.Fan.Won)} -{fights.Count(f => f.Needles.Won && !f.Fan.Won)}");
        output.WriteLine($"Fan differs from empty at {fights.Count(f => f.Empty != f.Fan)} gates. " +
            $"Rounds in {wins.Length} common wins: {wins.Sum(f => f.Empty.Rounds)}→{wins.Sum(f => f.Needles.Rounds)}" +
            $"→{wins.Sum(f => f.Fan.Rounds)}");
        Assert.True(pageChanges > 0 && fanChanges > 0);
    }

    [Theory]
    [InlineData(CharacterClassEnum.Warrior)]
    [InlineData(CharacterClassEnum.Shadow)]
    [InlineData(CharacterClassEnum.Mage)]
    [InlineData(CharacterClassEnum.ShadowMage)]
    [InlineData(CharacterClassEnum.Rogue)]
    [InlineData(CharacterClassEnum.Thief)]
    [InlineData(CharacterClassEnum.Paladin)]
    [InlineData(CharacterClassEnum.Ranger)]
    public void TrophyBuildsMatchTheControlUntilTheyFillTheFourthSlot(CharacterClassEnum heroClass)
    {
        foreach (var path in Talents.Paths(heroClass))
        {
            int campaign = 0, withPage = 0, controlWins = 0, wins = 0, gained = 0, lost = 0;
            int eligible = 0, users = 0, uses = 0, patrol = 0, breach = 0;
            foreach (int seed in Enumerable.Range(1200, 24))
            {
                Campaign Play(Training policy) =>
                    new Expedition(heroClass, seed, Strategy.Tactical, ClassBuilds.For(heroClass, path)).Play(training: policy);
                var control = Play(Training.Path);
                var variant = Play(Training.Trophies);
                var prefix = variant.History.TakeWhile(d => d is not Decision.SetSkill { Index: 3 }).ToArray();
                Assert.Equal(prefix, control.History.Take(prefix.Length));
                Assert.DoesNotContain(control.History, d => d is Decision.SetSkill { Index: 3 });
                if (prefix.Length == variant.History.Count)
                {
                    Assert.True(variant.Hero.SkillSlots < 4 || variant.Hero.Trophies.Count == 0 ||
                        variant.LastRewards is { Trophies.Length: > 0 } && variant.Cleared == Dungeon.FinalDepth);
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
                Assert.NotEmpty(variant.Hero.Trophies);
                if (AtlasCheckpoint.FirstCrown(variant, peril: false)) patrol++;
                if (AtlasCheckpoint.FirstCrown(variant, peril: true)) breach++;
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
}
