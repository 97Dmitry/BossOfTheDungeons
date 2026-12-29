using BossOfTheDungeons.GUI;
using BossOfTheDungeons.Persistence;
using BossOfTheDungeons.Tests.Simulation;

namespace BossOfTheDungeons.Tests.Interface;

public sealed class AtlasScreenTests : IDisposable
{
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("botd-atlas-");
    private SaveStore Store => new(Path.Combine(_directory.FullName, "run.json"));
    public void Dispose() => _directory.Delete(recursive: true);

    private List<string> Play(int width, int height, params string[] inputs)
    {
        var terminal = new ScriptedTerminal(inputs) { Width = width, Height = height };
        Assert.Equal(0, new Game(new Menu(terminal), Store, null).Run());
        Assert.Equal(0, terminal.Remaining);
        Assert.DoesNotContain(terminal.Frames, f => f.Contains("/24") && f.Contains("Этаж 25/"));
        return terminal.Frames;
    }

    [Theory]
    [InlineData(42, 16)]
    [InlineData(75, 20)]
    [InlineData(76, 16)]
    [InlineData(120, 36)]
    public void ExtraItemAppearsOnBothStakesWithoutChangingTheOffer(int width, int height)
    {
        var run = AtlasCheckpoint.OpenWithoutUniquesTactical(4);
        var order = new Decision.Venture(District.Foundry, false);
        var drops = run.Scout(order)!.Visit!.Prize.Drops;
        var extra = Assert.Single(drops.Skip(1));
        Store.Write(run);
        var frames = Play(width, height, "1", "1", "1", "s", "q");
        Assert.Contains("Волна −", frames[^1]);
        Assert.Contains(drops[0].Name, frames[^1]);
        Assert.Contains(drops[0].Name, frames[^2]);
        foreach (bool peril in new[] { false, true })
        {
            string[] keys = ["1", "1", "1", .. peril ? new[] { "s" } : Array.Empty<string>(),
                .. Enumerable.Repeat("]", 55), "q"];
            var report = Play(width, height, keys);
            Assert.Contains(report, f => f.Contains(extra.Name));
            Assert.Contains(report, f => f.Contains("уже учтён"));
            Assert.All(report, f => Assert.All(f.Split('\n'), line => Assert.True(line.Length < width)));
        }
        var saved = Store.Read()!;
        Assert.Equal(run.History.Count, saved.History.Count);
        Assert.Same(extra, saved.Scout(order)!.Visit!.Prize.Drops[1]);
    }

    [Theory]
    [InlineData(42, 16)]
    [InlineData(75, 20)]
    [InlineData(76, 16)]
    [InlineData(120, 36)]
    public void AtlasOnlyStartsAtThePlayersRequestAndBothStakesHaveExactScouting(int width, int height)
    {
        var run = AtlasCheckpoint.CompletedTactical();
        Store.Write(run);
        var end = Play(width, height, "1", "q");
        Assert.Contains("Открыть Атлас", end[^1]);
        Assert.Null(Store.Read()!.Atlas);
        var frames = Play(width, height, "1", "1", "1", "4", "1", "s", "q");
        Assert.Contains(frames, f => f.Contains("Убежище") && f.Contains("Печати 0/3"));
        Assert.Contains(frames, f => f.Contains("Литейная") && f.Contains("Сердце города"));
        Assert.Contains("Пролом", frames[^1]);
        Assert.Contains("60 з.", frames[^2]);
        Assert.Contains("120 з.", frames[^1]);
        Assert.Contains("6 оск.", frames[^1]);
        var saved = Store.Read()!;
        int damage = Crossing.WaveDamage(saved.Hero.Stats().Life);
        Assert.Contains($"Волна −{damage}", frames[^1]);
        Assert.DoesNotContain("Волна", frames[^2]);
        Assert.Equal(run.History.Count + 1, saved.History.Count);
        var treasure = saved.Scout(new Decision.Venture(District.Foundry, true))!.Visit!.Prize;
        Assert.Contains(treasure.Drops.Single().Name, frames[^1]);
        var battle = Play(width, height, "1", "1", "1", "2", "q");
        Assert.Contains("Литейная 1/3", battle[^1]);
        var state = Store.Read()!.Battle!;
        Assert.True(state.Room.Visit!.Peril);
        Assert.Equal(3, state.NextWave);
        Assert.Contains($"До волны {TacticalInfo.Time(3 * Initiative.Tick - state.Time)} т. · −{damage}", battle[^1]);
    }

    [Theory]
    [InlineData(42, 16)]
    [InlineData(75, 16)]
    [InlineData(76, 16)]
    [InlineData(120, 36)]
    public void WaveTimerStaysVisibleButOnlyConfirmedActionsResolveTheWave(int width, int height)
    {
        var run = AtlasCheckpoint.OpenTactical();
        Assert.True(run.Play(new Decision.Venture(District.Observatory, false)));
        AtlasCheckpoint.Finish(run);
        Assert.True(run.Play(new Decision.Venture(District.Observatory, true)));
        Assert.True(run.Play(new Decision.Act(Command.Attack(SkillId.Basic))));
        var state = run.Battle!;
        Assert.Equal(3, state.Enemies.Count(e => e.Alive));
        Assert.NotEmpty(state.Wounds.Active);
        var view = new BattleView(run.Hero, state, run.Seed, 0);
        var page = view.Build();
        int loss = Crossing.WaveDamage(run.Hero.Stats().Life);

        var attack = Layout.Render(page, 0, 0, width, height, false).Text;
        string warning = $"До волны {TacticalInfo.Time(3 * Initiative.Tick - state.Time)} т. · −{loss}";
        Assert.Contains(warning, attack);
        Assert.Contains("ПРОГНОЗ", attack);
        int choice = view.IndexOfAction(Command.Guard);
        var guard = Layout.Render(page, choice, 0, width, height, false).Text;
        Assert.Contains(warning, guard);
        Assert.DoesNotContain("Волна погашена", guard);
        Assert.Contains("Защита", guard);
        Assert.Equal(3, state.Round);
        var preview = view.Combat.Preview(Command.Guard)!;
        Assert.Equal(state.Time, preview.Next.Time);
        Assert.DoesNotContain(preview.Events, e => e.Kind is EventKind.Wave or EventKind.WaveStopped);
        var exposed = view.Combat.Commit(view.Commands[0])!;
        Assert.Contains(exposed.Events, e => e.Kind == EventKind.Wave && e.Amount == loss);
        var protectedTurn = view.Combat.Commit(Command.Guard)!;
        Assert.Contains(protectedTurn.Events, e => e.Kind == EventKind.WaveStopped);
        Assert.DoesNotContain(protectedTurn.Events, e => e.Kind == EventKind.Wave);
        var log = new Panel();
        BattleLog.Append(log, protectedTurn);
        Assert.Contains(log, l => l.Text.Contains("Волна погашена"));
    }

    [Theory]
    [InlineData(42, 16)]
    [InlineData(75, 16)]
    [InlineData(76, 16)]
    [InlineData(120, 36)]
    public void GuardIsUnavailableBeforeTheNextWaveAfterDefending(int width, int height)
    {
        var run = AtlasCheckpoint.OpenTactical();
        Assert.True(run.Play(new Decision.Venture(District.Foundry, false)));
        AtlasCheckpoint.Finish(run);
        Assert.True(run.Play(new Decision.Venture(District.Foundry, true)));
        var state = run.Battle!;
        var view = new BattleView(run.Hero, state, run.Seed, 0);
        int guard = view.IndexOfAction(Command.Guard);
        string Frame(int choice) => Layout.Render(view.Build(), choice, 0, width, height, false).Text;
        Assert.Contains($"До волны {TacticalInfo.Time(3 * Initiative.Tick - state.Time)} т.", Frame(guard));
        Assert.False(state.Guarded);
        var next = view.Combat.Commit(Command.Guard)!.Next;
        Assert.True(next.Guarded);
        view = new BattleView(run.Hero, next, run.Seed, 0);
        string warning = $"До волны {TacticalInfo.Time(3 * Initiative.Tick - next.Time)} т.";
        Assert.Contains(warning, Frame(0));
        Assert.Contains(warning, Frame(guard));
        Assert.Contains("Нельзя защищаться два хода подряд.", Frame(guard));
        Assert.Null(view.Combat.Preview(Command.Guard));
        Assert.Contains(view.Combat.Commit(view.Commands[0])!.Events, e => e.Kind == EventKind.Wave);
    }

    [Theory]
    [InlineData(42, 16)]
    [InlineData(75, 18)]
    [InlineData(76, 18)]
    [InlineData(120, 36)]
    public void CrossroadsShowTheStakesAndAllowCancellingOrBanking(int width, int height)
    {
        var run = AtlasCheckpoint.OpenTactical();
        Assert.True(run.Play(new Decision.Venture(District.Foundry, false)));
        AtlasCheckpoint.Finish(run);
        var cargo = run.Atlas!.Cargo;
        Store.Write(run);
        var frames = Play(width, height, "1", "4", "0", "3", "1", "q");
        Assert.Contains(frames, f => f.Contains("Добыча вылазки") && f.Contains($"{cargo.Gold} з.") && f.Contains("Тревога"));
        Assert.Contains(frames, f => f.Contains(cargo.Drops.Single().Name));
        Assert.Contains("Забрать добычу", frames[^1]);
        Assert.Equal(run.History, Store.Read()!.History);
        var saved = Play(width, height, "1", "3", "2", "1", "q");
        Assert.Contains("Убежище", saved[^1]);
        Assert.Equal(run.Hero.Gold + cargo.Gold, Store.Read()!.Hero.Gold);
    }

    [Fact]
    public void ThirdCircleMapShowsTheCurrentEnemiesAndTheCostOfTakingANewSeal()
    {
        var run = AtlasCheckpoint.OpenTactical();
        for (int i = 0; i < 2; i++)
        {
            foreach (var district in new[] { District.Gardens, District.Observatory, District.Foundry, District.Heart })
                AtlasCheckpoint.Conquer(run, district);
            if (i == 0) Assert.True(run.Play(new Decision.Carry(Keepsake.Lens)));
        }
        Assert.Equal(34, Atlas.EnemyPowerBonus(3));
        Assert.Contains(AtlasScreen.Overview(run.Atlas!), l => l.Text.Contains("жизнь +70% · сила +34%"));
        AtlasCheckpoint.Conquer(run, District.Gardens);
        Store.Write(run);
        var frames = Play(120, 36, "1", "1", "s", "q");
        Assert.Contains("Враги: жизнь +75% · сила +39%", frames[^2]);
        Assert.Contains("После победы над хозяином: жизнь +85% · сила +49%", frames[^2]);
        Assert.Contains("Печать получена", frames[^1]);
        Assert.DoesNotContain("После победы над хозяином", frames[^1]);
        Assert.Single(Store.Read()!.Atlas!.Seals);
    }

    [Fact]
    public void SealsOpenTheHeartAndTheRefugeLetsYouEquipOneKeepsake()
    {
        var run = AtlasCheckpoint.OpenTactical();
        foreach (var district in new[] { District.Foundry, District.Gardens, District.Observatory })
            AtlasCheckpoint.Conquer(run, district);
        Store.Write(run);
        var frames = Play(100, 26, "1", "7", "2", "1", "4", "1", "q");
        Assert.Contains(frames, f => f.Contains("Мехи") && f.Contains("Оберег"));
        Assert.Contains("Сердце", frames[^1]);
        var current = Store.Read()!;
        Assert.Equal(Keepsake.Bellows, current.Hero.Keepsake);
        Assert.Equal(EnemyKind.Namesake, current.Battle!.Enemies.Single().Kind);
    }

    [Fact]
    public void AFailedExpeditionRemainsReviewableAfterReturningToTheRefuge()
    {
        var run = AtlasCheckpoint.OpenTactical();
        foreach (var slot in run.Hero.Inventory.Equipped.Keys.ToArray())
            Assert.True(run.Play(new Decision.Unequip(slot)));
        Assert.True(run.Play(new Decision.Venture(District.Gardens, true)));
        AtlasCheckpoint.Lose(run);
        var history = run.History.Count;
        var terminal = new ScriptedTerminal("", "q");
        Chronicle.ReadOnly(run, new Menu(terminal));
        Assert.Contains("Солёные сады", terminal.Frames[0]);
        Assert.Contains("Поражение", terminal.Frames[0]);
        Assert.Contains("Разбор боя", terminal.Frames[1]);
        Assert.Equal(history, run.History.Count);
    }

    [Fact]
    public void ASealLightsTheSelectedDistrictButLeavesTheHeartLocked()
    {
        var run = AtlasCheckpoint.OpenTactical();
        AtlasCheckpoint.Conquer(run, District.Gardens);
        Store.Write(run);
        var frames = Play(100, 28, "1", "1", "s", "q");
        var map = frames[^1];
        Assert.Contains("◆ Солёные сады", map);
        Assert.Contains("◇ Литейная", map);
        Assert.Contains("◇ Обсерватория", map);
        Assert.Contains("Сердце города · 1/3", map);
        Assert.Contains("Садовница", map);
        Assert.Contains("Печать получена", map);
        Assert.Equal(run.History, Store.Read()!.History);
    }

    [Fact]
    public void AllAtlasEnemiesHaveTheirOwnPortraitThatFitsOneCombatLane()
    {
        EnemyKind[] kinds = [EnemyKind.Cinderling, EnemyKind.Briar, EnemyKind.Wisp, EnemyKind.Smelter,
            EnemyKind.Gardener, EnemyKind.Astronomer, EnemyKind.Namesake];
        var silhouettes = new HashSet<string>();
        foreach (var kind in kinds.Append(EnemyKind.Guard))
        {
            var art = Sprites.Monster(kind);
            Assert.InRange(art.Width, 1, 15);
            Assert.InRange(art.Height, 1, 7);
            var screen = new Canvas(15, 7, false);
            art.Paint(screen, 7, 6, Tone.Red, Tone.Gold);
            Assert.True(silhouettes.Add(screen.Encode(false, false, true)), kind.ToString());
        }
    }
}
