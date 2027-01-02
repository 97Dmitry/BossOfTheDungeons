namespace BossOfTheDungeons.Tests.Simulation;

public sealed class SpecializationTests(ITestOutputHelper output)
{
    private const int Starts = 32;

    [Theory]
    [InlineData(CharacterClassEnum.Warrior)]
    [InlineData(CharacterClassEnum.Shadow)]
    [InlineData(CharacterClassEnum.Mage)]
    [InlineData(CharacterClassEnum.ShadowMage)]
    [InlineData(CharacterClassEnum.Rogue)]
    [InlineData(CharacterClassEnum.Thief)]
    [InlineData(CharacterClassEnum.Paladin)]
    [InlineData(CharacterClassEnum.Ranger)]
    public void TwoSpecialistsAndAMixedBuildCanFinishTheEchoWithEverySubclass(CharacterClassEnum kind)
    {
        foreach (var path in Talents.Paths(kind))
        {
            var baseline = PathLoadout.For(kind, path);
            var branches = PathTalents.Branches(path);
            Assert.Equal(3, branches.Length);
            Assert.All(branches, branch => Assert.Equal(5, branch.Nodes.Length));
            var first = branches[0].Nodes;
            var second = branches[1].Nodes;
            var third = branches[2].Nodes;
            var gates = new Dictionary<int, Gate>();

            // The first four purchases are real. Only the copy fighting a keeper can spend the other four.
            var reference = Run([.. first[..4], .. second[..3], second[4]]);
            Run([.. second[..3], second[4], .. third[..4]], reference);
            // Chaos already poisons on an Occultist. Use Black Flame to burn the same target.
            var other = path == Ascendancy.Occultist ? second : first;
            Run([.. third[..3], other[0], third[3], .. other[1..4]], reference);
            foreach (var (depth, count) in gates) output.WriteLine($"{path} gate {depth} {count}");

            HashSet<int> Run(Discipline[] purchases, HashSet<int>? control = null)
            {
                var build = baseline with { PathOrder = purchases[..4] };
                var victories = new HashSet<int>();
                int crowns = 0, rare = 0, thirdUsed = 0, fourthUsed = 0, fourthEvent = 0;
                foreach (int seed in Enumerable.Range(74000, Starts))
                {
                    var game = new Expedition(kind, seed, Strategy.Tactical, build).Play(training: Training.Trophies);
                    if (game.Cleared >= Dungeon.CampaignDepth) crowns++;
                    if (game.State == CampaignState.Completed) victories.Add(seed);
                    var usage = Replay(game, purchases, gates);
                    if (usage.Rare) rare++;
                    if (usage.Third) thirdUsed++;
                    if (usage.Fourth) fourthUsed++;
                    if (usage.Event) fourthEvent++;
                }
                control ??= victories;
                string label = $"{path} {purchases[2]} {purchases[3]}";
                output.WriteLine($"{label} crowns {crowns} echo {victories.Count} " +
                    $"gained {victories.Except(control).Count()} lost {control.Except(victories).Count()} " +
                    $"rare {rare} third {thirdUsed} fourth {fourthUsed} event {fourthEvent}");
                Assert.True(victories.Count >= Starts * 3 / 8, $"{label} won {victories.Count}/{Starts}");
                Assert.True(rare >= Starts / 4, $"{label} used a rare skill in {rare}/{Starts}");
                Assert.True(thirdUsed >= Starts / 4, $"{label} triggered {purchases[2]} in {thirdUsed}/{Starts}");
                Assert.True(fourthUsed >= Starts / 4, $"{label} changed a turn or barrier in {fourthUsed}/{Starts}");
                if (PathTalents.Parent(path, purchases[3]) != Discipline.None)
                    Assert.True(fourthEvent >= Starts / 4, $"{label} triggered {purchases[3]} in {fourthEvent}/{Starts}");
                CheckOtherSeeds(kind, build, label);
                return victories;
            }
        }
    }

    // A separate set of starts guards against tuning the route for the same 32 expeditions.
    private void CheckOtherSeeds(CharacterClassEnum kind, Build build, string label)
    {
        const int count = 16;
        int crowns = 0, victories = 0;
        foreach (int seed in Enumerable.Range(75000, count))
        {
            var game = new Expedition(kind, seed, Strategy.Tactical, build).Play(training: Training.Trophies);
            if (game.Cleared >= Dungeon.CampaignDepth) crowns++;
            if (game.State == CampaignState.Completed) victories++;
        }
        output.WriteLine($"{label} holdout crowns {crowns} echo {victories}");
        Assert.True(victories >= count * 3 / 8, $"{label} won {victories}/{count} on the second set of seeds");
    }

    private static (bool Rare, bool Third, bool Fourth, bool Event) Replay(Campaign run, Discipline[] purchases,
        Dictionary<int, Gate> gates)
    {
        var replay = run.Restart();
        var hero = replay.Hero;
        bool rare = false, third = false, fourth = false, fourthEvent = false;
        Character? previous = null;
        foreach (var decision in run.History)
        {
            if (decision is Decision.Train order)
                Assert.Equal(purchases[hero.Disciplines.Count], order.Choice);
            if (decision is Decision.Enter enter && hero.Path != Ascendancy.None)
            {
                int points = hero.GuardiansDefeated;
                Assert.Equal(points, hero.Disciplines.Count);
                if (enter.Route == Route.Boss)
                {
                    if (!gates.TryGetValue(replay.Depth, out var gate)) gates[replay.Depth] = gate = new();
                    var doubled = hero.PreviewDisciplines(purchases.Take(points * 2));
                    Assert.Equal(2 * points, doubled.Disciplines.Count);
                    var trial = EncounterTrial.Play(doubled, replay.Scout(enter.Route), run.Seed);
                    gate.Compare(run.Cleared >= replay.Depth, trial.Won);
                }
                if (!fourth && points == 4)
                {
                    previous = hero.PreviewDisciplines(purchases[..3]);
                    fourth = previous.Stats().Barrier != hero.Stats().Barrier;
                }
            }
            var before = replay.Battle;
            if (!replay.Play(decision)) Assert.Fail($"Seed {run.Seed}, depth {replay.Depth}, {decision}");
            if (decision is not Decision.Act action) continue;
            rare |= Skill.Get(action.Command.Skill).Source != null;
            var turn = replay.LastTurn!;
            foreach (var entry in turn.Events)
            {
                if (entry.Kind != EventKind.PathEffect) continue;
                if (entry.Source == purchases[2]) third = true;
                if (entry.Source == purchases[3]) fourthEvent = true;
            }

            // A mixed build spends its last point on a root. Its effect can change a hit without a dedicated event.
            if (fourth || previous == null || action.Command.Kind == ActionKind.Flask) continue;
            var other = new Combat(previous, before!, run.Seed).Commit(action.Command);
            fourth = TalentUseTests.Changed(turn.Next, other?.Next) || other != null &&
                turn.Next.Enemies.Zip(other.Next.Enemies).Any(pair =>
                    pair.First.Blocking != pair.Second.Blocking || !pair.First.Slows.Active.SequenceEqual(pair.Second.Slows.Active));
        }
        Assert.Equal(run.State, replay.State);
        Assert.Equal(run.Cleared, replay.Cleared);
        return (rare, third, fourth, fourthEvent);
    }

    private sealed class Gate
    {
        private int _fights, _wins, _gained, _lost;

        public void Compare(bool recorded, bool doubled)
        {
            _fights++;
            if (recorded) _wins++;
            if (!recorded && doubled) _gained++;
            if (recorded && !doubled) _lost++;
        }

        public override string ToString() =>
            $"fights {_fights} wins {_wins} doubled {_wins + _gained - _lost} gained {_gained} lost {_lost}";
    }
}

// Use the same general talents, equipment policy and skills on all three branches of a subclass.
internal static class PathLoadout
{
    internal static Build For(CharacterClassEnum kind, Ascendancy path)
    {
        var (a, b) = BuildPairs.For(kind, path);
        var plan = ClassBuilds.For(kind, path);
        return path switch
        {
            Ascendancy.Guardian or Ascendancy.Templar => plan with
            {
                Priorities = [.. plan.Priorities.Select(t => t == Talent.Shelter ? Talent.Shieldcraft : t)]
            },
            Ascendancy.Occultist => a.Plan with
            {
                Aura = Aura.Miasma,
                Priorities = [.. a.Plan.Priorities[..8], Talent.Barb, Talent.SaltWound, Talent.Stiletto, Talent.BloodTrail,
                    .. a.Plan.Priorities[12..]]
            },
            Ascendancy.EclipseWeaver => b.Plan with
            {
                Priorities = [.. b.Plan.Priorities[..8], Talent.Static, Talent.Insulation, Talent.Mercy, Talent.ChainBolt,
                    .. b.Plan.Priorities[12..]]
            },
            Ascendancy.Trapper => b.Plan with
            {
                Priorities = [.. b.Plan.Priorities.Select(t => t == Talent.BlackVeil ? Talent.VeinTap : t)]
            },
            Ascendancy.Swashbuckler or Ascendancy.Elementalist or Ascendancy.Justicar or Ascendancy.VoidCaller =>
                a.Plan,
            Ascendancy.Corsair or Ascendancy.Raider or Ascendancy.Arsonist or Ascendancy.Alchemist => b.Plan,
            _ => plan
        };
    }
}
