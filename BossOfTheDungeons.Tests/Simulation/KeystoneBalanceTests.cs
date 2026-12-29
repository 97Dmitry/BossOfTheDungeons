namespace BossOfTheDungeons.Tests.Simulation;

public sealed class KeystoneBalanceTests(ITestOutputHelper output)
{
    internal static readonly (CharacterClassEnum Kind, Ascendancy Path, Talent Final)[] Cases =
    [
        (CharacterClassEnum.Mage, Ascendancy.Elementalist, Talent.MagicToFire),
        (CharacterClassEnum.Thief, Ascendancy.Arsonist, Talent.MagicToFire),
        (CharacterClassEnum.Mage, Ascendancy.Necromancer, Talent.BurnToPoison),
        (CharacterClassEnum.ShadowMage, Ascendancy.Alchemist, Talent.BurnToPoison)
    ];

    internal static Build WithKeystone(Build plan, Talent final) => plan with
    {
        Priorities = [plan.Priorities[0], Talent.WeaponSparks, Talent.PotentWounds,
            final == Talent.MagicToFire ? Talent.VenomFocus : Talent.FractureIgnition, final, .. plan.Priorities[5..]]
    };

    [Fact]
    public void ExchangingFourPointsCanBothHelpAndCostAWinOnMatchingRooms()
    {
        var failures = new List<string>();
        foreach (var (kind, path, final) in Cases)
        {
            var control = ClassBuilds.For(kind, path);
            // Both poison comparisons keep the investment in dose strength. Replacing Black Sap
            // at the same time as adding a source of extra doses confounds the comparison.
            if (final == Talent.BurnToPoison)
                control = control with
                {
                    Priorities = [control.Priorities[0], .. control.Priorities[8..12], .. control.Priorities[5..8],
                        Talent.VenomSac, Talent.Spores, Talent.Envenom, Talent.BlackSap, .. control.Priorities[12..]]
                };
            if (path == Ascendancy.Alchemist)
                control = control with
                {
                    Skills = [SkillId.Hex, SkillId.Nightfall, SkillId.FireBall],
                    Links = [.. control.Links[..^1], (Support.Confluence, SkillId.FireBall)]
                };
            if (path == Ascendancy.Necromancer)
                control = control with
                {
                    Skills = [SkillId.FireBall, SkillId.Storm, SkillId.Harvest],
                    Links = [(Support.Rot, SkillId.FireBall), (Support.Echo, SkillId.FireBall),
                        (Support.Thrift, SkillId.Storm), (Support.OnGuard, SkillId.Storm),
                        (Support.Confluence, SkillId.Harvest)],
                    Aura = Aura.Miasma
                };
            var plan = WithKeystone(control, final);
            int gained = 0, lost = 0, moves = 0, prepared = 0;
            int enabled = 0, disabled = 0, changed = 0;
            var rooms = new int[3];
            string? example = null, price = null;
            foreach (int seed in Enumerable.Range(42000, 128))
            {
                var run = new Expedition(kind, seed, Strategy.Tactical, plan) { IgnoreUniques = true }
                    .Play(training: Training.Path);
                var copy = run.Restart();
                foreach (var choice in run.History)
                {
                    Assert.True(copy.Play(choice));
                    if (choice is not Decision.Enter || copy.Depth < Dungeon.CampaignDepth) continue;
                    var room = copy.Battle!.Room;
                    var hero = copy.Hero;
                    var original = hero.PreviewTalents(control.Priorities.Take(hero.Level));
                    Assert.Equal(4, hero.Learned.Except(original.Learned).Count());
                    rooms[room.Enemies.Count - 1]++;
                    var a = EncounterTrial.Play(original, room, seed);
                    var b = EncounterTrial.Play(hero, room, seed);
                    var omitted = hero.PreviewTalents(hero.Learned.Where(t => t != final));
                    var c = EncounterTrial.Play(omitted, room, seed);
                    if (c != b) changed++;
                    if (b.Won && !c.Won) enabled++;
                    if (!b.Won && c.Won) disabled++;
                    if (a.Won != b.Won)
                    {
                        if (b.Won) gained++;
                        else lost++;
                    }
                    var x = Battle.Begin(original, room);
                    var y = Battle.Begin(hero, room);
                    while (!x.Over && !y.Over)
                    {
                        var first = Expedition.Move(original, x, seed, Strategy.Tactical, interrupt: true, empower: true);
                        var second = Expedition.Move(hero, y, seed, Strategy.Tactical, interrupt: true, empower: true);
                        if (first != second)
                        {
                            moves++;
                            string decision = $"{seed}/{copy.Depth}/{x.Round} {first} → {second}";
                            if (!b.Won && a.Won && c.Won) price ??= decision;
                            if (b.Won && !a.Won && !c.Won) example ??= decision;
                            break;
                        }
                        x = new Combat(original, x, seed).Preview(first)!.Next;
                        y = new Combat(hero, y, seed).Preview(second)!.Next;
                    }
                    if (b.Won && b.Wounds > a.Wounds) prepared++;
                }
            }
            output.WriteLine($"Keystone {path} {final}: {string.Join('/', rooms)} rooms +{gained} -{lost}; " +
                $"{moves} decisions, {prepared} wins with more wounds; final alone {changed} +{enabled} -{disabled}; " +
                $"gained {example}; lost {price}");
            Assert.All(rooms, count => Assert.True(count > 0));
            Assert.True(changed > 0);
            if (example == null || price == null) failures.Add(path.ToString());
        }
        Assert.Empty(failures);
    }
}
