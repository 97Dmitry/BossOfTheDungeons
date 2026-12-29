namespace BossOfTheDungeons.Tests.Simulation;

public sealed class ClassBalanceTests(ITestOutputHelper output)
{
    // Keep the verification sample disjoint from the support and talent trials.
    private const int Start = 4100;
    private const int Count = 32;

    [Fact]
    public void TheBuildsExerciseEveryGroupAndSpendTwentyPointsLegally()
    {
        var learned = new HashSet<Talent>();
        var paths = new HashSet<Ascendancy>();
        foreach (var kind in Enum.GetValues<CharacterClassEnum>())
            foreach (var path in Talents.Paths(kind))
            {
                var build = ClassBuilds.For(kind, path);
                Assert.True(paths.Add(build.Path));
                var shared = ClassBuilds.Shared(kind);
                Assert.Equal(8, shared.Zip(build.Priorities).Count(p => p.First == p.Second));
                var control = Campaign.Start("Сокол", kind, Start, tactical: false).Hero;
                control.GainExperience(10000);
                foreach (var talent in shared) Assert.True(control.Learn(talent), $"{path}: {talent}");
                Assert.Equal(0, control.Points);
                Assert.Equal(Character.LevelCap, build.Priorities.Length);
                Assert.Equal(12, build.Priorities.Except(shared).Count());
                learned.UnionWith(build.Priorities);
                var hero = Campaign.Start("Сокол", kind, Start, tactical: false).Hero;
                hero.GainExperience(10000);
                foreach (var talent in build.Priorities) Assert.True(hero.Learn(talent), $"{path}: {talent}");
                Assert.Equal(0, hero.Points);
                Assert.True(hero.Specialize(path, Dungeon.BossInterval));
                Assert.Equal(PathTalents.PointLimit, build.PathOrder!.Length);
                foreach (var id in build.PathOrder)
                {
                    hero.GuardiansDefeated++;
                    Assert.True(hero.Train(id), $"{path}: {id}");
                    Assert.Equal(0, hero.PathPoints);
                }
            }
        Assert.Equal(24, paths.Count);
        foreach (var (kind, path, final) in KeystoneBalanceTests.Cases)
        {
            var build = KeystoneBalanceTests.WithKeystone(ClassBuilds.For(kind, path), final);
            var hero = Campaign.Start("Сокол", kind, Start, tactical: false).Hero;
            hero.GainExperience(10000);
            foreach (var talent in build.Priorities) Assert.True(hero.Learn(talent), $"{path}: {talent}");
            Assert.Equal(0, hero.Points);
            learned.UnionWith(build.Priorities);
        }
        Assert.All(Talents.For(tactical: false), group => Assert.Contains(group.Root, learned.Union(ClassBuilds.Shared(CharacterClassEnum.Warrior))));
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
    public void CompareFocusedAndGeneralInvestments(CharacterClassEnum kind)
    {
        var failures = new List<string>();
        foreach (var path in Talents.Paths(kind))
        {
            var build = ClassBuilds.For(kind, path);
            var shared = build with { Priorities = ClassBuilds.Shared(kind) };
            int first = 0, second = 0, campaign = 0, echo = 0, patrol = 0, breach = 0;
            int oldFirst = 0, oldSecond = 0, oldCampaign = 0, oldEcho = 0, gained = 0, lost = 0;
            int casts1 = 0, casts2 = 0, powers = 0, auto1 = 0, auto2 = 0;
            var solo = new Matches();
            var twins = new Matches();
            foreach (int seed in Enumerable.Range(Start, Count))
            {
                var control = new Expedition(kind, seed, Strategy.Tactical, shared).Play(training: Training.Path);
                var personal = new Expedition(kind, seed, Strategy.Tactical, build);
                var run = personal.Play(training: Training.Path);
                auto1 += personal.Triggered.Count(id => id == run.Hero.Profile.First);
                auto2 += personal.Triggered.Count(id => id == run.Hero.Profile.Second);
                if (control.Cleared >= 4) oldFirst++;
                if (control.Cleared >= 8) oldSecond++;
                if (control.Cleared >= Dungeon.CampaignDepth) oldCampaign++;
                if (control.State == CampaignState.Completed) oldEcho++;
                if (run.Cleared >= 4) first++;
                if (run.Cleared >= 8) second++;
                if (run.Cleared >= Dungeon.CampaignDepth) campaign++;
                foreach (var act in run.History.OfType<Decision.Act>())
                {
                    if (act.Command.Kind == ActionKind.Empower) powers++;
                    if (act.Command.Skill == run.Hero.Profile.First) casts1++;
                    if (act.Command.Skill == run.Hero.Profile.Second) casts2++;
                }

                for (int depth = Dungeon.BossInterval; depth <= run.Depth; depth += Dungeon.BossInterval)
                {
                    var fight = new BattleReview(run, depth);
                    (depth <= Dungeon.CampaignDepth ? solo : twins).Compare(fight, shared);
                }
                if (run.State != CampaignState.Completed)
                {
                    if (control.State == CampaignState.Completed) lost++;
                    continue;
                }
                if (control.State != CampaignState.Completed) gained++;
                Assert.Equal(build.Path, run.Hero.Path);
                Assert.True(run.Hero.Disciplines.SetEquals(build.PathOrder!));
                Assert.Equal(0, run.Hero.PathPoints);
                Assert.True(run.Hero.Learned.SetEquals(build.Priorities));
                echo++;
                if (AtlasCheckpoint.FirstCrown(run, peril: false)) patrol++;
                if (AtlasCheckpoint.FirstCrown(run, peril: true)) breach++;
            }
            output.WriteLine($"{path}: 4 {oldFirst}→{first}, 8 {oldSecond}→{second}, 16 {oldCampaign}→{campaign}, " +
                $"24 {oldEcho}→{echo} (+{gained} -{lost}), Atlas {patrol}/{breach}, " +
                $"casts {casts1}+{auto1}/{casts2}+{auto2}/{powers}");
            output.WriteLine($"    solo {solo}; twins {twins}");
            Assert.Equal(echo, oldEcho + gained - lost);
            if (casts1 + auto1 == 0 || casts2 + auto2 == 0 || powers == 0) failures.Add($"{path}: unused class mechanics");
            if (campaign == 0 || echo == 0) failures.Add($"{path}: no full clear");
            if (patrol == 0 || breach == 0) failures.Add($"{path}: missing Atlas crown");
        }
        Assert.Empty(failures);
    }

    private sealed class Matches
    {
        private int _count, _before, _after, _commonWins, _beforeRounds, _afterRounds;

        public void Compare(BattleReview fight, Build shared)
        {
            // Change only the tree on the isolated pre-fight hero. Keep life fraction,
            // equipment, room, flasks, links and other choices of the personal run.
            var hero = fight.Hero;
            var result = fight.Turns[^1].Result.Next;
            var fraction = hero.LifeFraction;
            hero.Gold += hero.RefundCost;
            Assert.True(hero.Refund());
            foreach (var id in shared.Priorities.Take(hero.Level)) Assert.True(hero.Learn(id), $"{hero.Class}: {id}");
            Assert.Equal(fraction, hero.LifeFraction);
            var current = EncounterTrial.Play(hero, fight.Opening.Room, fight.Seed);
            _count++;
            if (current.Won) _before++;
            if (result.Won) _after++;
            if (!current.Won || !result.Won) return;
            _commonWins++;
            _beforeRounds += current.Rounds;
            _afterRounds += result.Round;
        }

        public override string ToString() =>
            $"{_before}→{_after}/{_count}, rounds {_beforeRounds}→{_afterRounds}/{_commonWins}";
    }
}
