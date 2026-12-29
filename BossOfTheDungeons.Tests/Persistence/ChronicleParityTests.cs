using System.Text.Json;
using System.Text.Json.Serialization;
using BossOfTheDungeons.GUI;
using BossOfTheDungeons.Persistence;
using BossOfTheDungeons.Tests.Interface;
using BossOfTheDungeons.Tests.Simulation;

namespace BossOfTheDungeons.Tests.Persistence;

public sealed class ChronicleParityTests(ITestOutputHelper output) : IDisposable
{
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("botd-parity-");
    public void Dispose() => _directory.Delete(recursive: true);

    [Fact]
    public void EmptyAndPopulatedChroniclesMatchUnsavedPlayThroughARetryAndTheFirstCrown()
    {
        const int seed = 78001;
        var sample = AtlasSample.All(seed, 1).First(s => s.Path == Ascendancy.Berserker && s.Tactic.Key == Discipline.BloodOath);
        var game = sample.Start();
        var source = game.Play(training: Training.Path);
        AtlasComparisonTests.Sail(source, new(), peril: true, refit: game.Refit, circles: 1);
        Assert.Equal(1, source.Atlas!.Crowns);
        Assert.NotEmpty(source.Atlas.Losses);

        var clean = new SaveStore(Path.Combine(_directory.FullName, "empty.json"));
        var known = new SaveStore(Path.Combine(_directory.FullName, "known.json"));
        using var cleanLock = clean.OpenSession();
        using var knownLock = known.OpenSession();
        clean.WriteChronicle(RunBook.Empty);
        known.Write(source);
        known.WriteChronicle(RunBook.Empty.Record(source));
        Assert.Contains(Achievement.Crown, known.ReadChronicle().Achievements);

        Session Start(SaveStore? store)
        {
            var archive = store == null ? null : new RunArchive(store);
            archive?.Load();
            var menu = new Menu(new ScriptedTerminal()) { Knowledge = archive?.Book.Knowledge ?? Discoveries.Empty };
            var run = Campaign.Start(source.Hero.Name, sample.Kind, seed);
            return new Session(run, menu, () =>
            {
                if (archive == null) return;
                store!.Write(run);
                archive.Update(run);
                Assert.Null(archive.Error);
                menu.Knowledge = archive.Book.Knowledge;
            });
        }

        var unsaved = Start(null);
        var empty = Start(clean);
        var populated = Start(known);
        Assert.Empty(empty.Menu.Knowledge.Enemies);
        Assert.NotEmpty(populated.Menu.Knowledge.Enemies);
        Assert.Distinct(new[] { source.AttemptId, unsaved.Run.AttemptId, empty.Run.AttemptId, populated.Run.AttemptId });
        SameStep();
        foreach (var decision in source.History)
        {
            Assert.True(unsaved.Play(decision));
            Assert.True(empty.Play(decision));
            Assert.True(populated.Play(decision));
            SameStep();
        }
        Assert.Single(clean.ReadChronicle().Attempts);
        Assert.Equal(2, known.ReadChronicle().Attempts.Length);
        Assert.Equal(source.ElapsedTicks, populated.Run.ElapsedTicks);
        Assert.Equal(source.History, known.Read()!.History);
        Assert.Equal(source.History, clean.Read()!.History);
        output.WriteLine($"{source.History.Count} decisions, {source.Turns} turns, {source.ElapsedTicks} ticks, " +
            $"{source.Atlas.Encounters} Atlas encounters, {source.Atlas.Losses.Count} lost.");

        void SameStep()
        {
            string baseline = Snapshot(unsaved);
            Assert.Equal(baseline, Snapshot(empty));
            Assert.Equal(baseline, Snapshot(populated));
        }
    }

    // Structural snapshots include the item modifiers and effect lists inside the records.
    // The attempt identifier and the menu's encyclopedia are intentionally different.
    private static readonly JsonSerializerOptions Format = new() { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault };

    private static string Snapshot(Session session)
    {
        var run = session.Run;
        var hero = run.Hero;
        var battle = run.Battle;
        return JsonSerializer.Serialize(new
        {
            run.Seed,
            run.Rules,
            run.State,
            run.Cleared,
            run.Turns,
            run.ElapsedTicks,
            run.DecisionsLeft,
            run.Kills,
            run.Crafts,
            run.EssenceCrafts,
            run.EnteredEcho,
            run.Contract,
            run.Shop,
            run.Atlas,
            run.Encountered,
            run.Witnessed,
            run.Collected,
            run.LastRewards,
            run.LastTurn,
            run.OpeningDefeat,
            hero,
            Stats = hero.Stats(),
            Known = Enum.GetValues<SkillId>().Where(hero.Knows),
            Materials = Enum.GetValues<DamageType>().Select(hero.EssenceCount),
            Facets = hero.Skills.Select(hero.ActiveSet.FacetOf),
            Reserve = hero.ReserveSet?.Skills.Select(hero.ReserveSet.FacetOf),
            battle,
            Queue = battle?.Pending.ToArray(),
            Timers = battle?.Enemies.Select(e => new { e.AidReady, e.TauntReady, e.Oblivions, e.Resonated }),
            Actions = Actions(session)
        }, Format);
    }

    private static object? Actions(Session session)
    {
        var run = session.Run;
        if (run.Battle is { } battle)
        {
            var view = new BattleView(run.Hero, battle, run.Seed, 0, run.LastAction);
            var commands = from skill in run.Hero.Skills.Append(SkillId.Basic)
                           from target in Enumerable.Range(0, battle.Enemies.Count)
                           from kind in new[] { ActionKind.Attack, ActionKind.Interrupt, ActionKind.Empower }
                           select new Command(kind, skill, target);
            return new
            {
                view.Build().Options,
                Choices = commands.Append(Command.Flask).Append(Command.Guard)
                    .Select(c => new { Command = c, Blocked = view.Combat.Blocked(c), Preview = view.Combat.Preview(c) })
            };
        }
        if (run.State is not (CampaignState.Camp or CampaignState.Crossroads)) return null;
        var menu = run.State == CampaignState.Camp ? new CampScreen(session).Build().Options : null;
        if (run.Atlas is not { } city) return new { menu, Rooms = Dungeon.Routes(run.Depth).Select(run.Scout) };
        var ventures = from district in Enum.GetValues<District>()
                       from peril in new[] { false, true }
                       from flags in Enumerable.Range(-1, 9)
                       let route = new AtlasRoute((flags & 1) != 0, (flags & 2) != 0, (flags & 4) != 0)
                       let order = new Decision.Venture(district, peril, flags == -1 ? null : route)
                       let room = run.Scout(order)
                       where room != null
                       select new { order, room };
        return new
        {
            menu,
            ventures,
            Learn = Enum.GetValues<AtlasTalent>().Where(city.CanLearn),
            Trial = Enum.GetValues<District>().Where(city.CanChallenge)
        };
    }
}
