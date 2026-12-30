using BossOfTheDungeons.Tests.Simulation;

namespace BossOfTheDungeons.Tests.Interface;

public sealed class CampPlanTests
{
    private static ScriptedTerminal Visit(Campaign run, int width, int height, params string[] choices)
    {
        var terminal = new ScriptedTerminal(choices) { Width = width, Height = height };
        new CampScreen(new Session(run, new Menu(terminal), () => Assert.Fail("Просмотр не должен сохранять решение."))).Open();
        Assert.Equal(0, terminal.Remaining);
        Assert.All(terminal.Frames, frame =>
        {
            var rows = frame.Split('\n');
            Assert.Equal(height, rows.Length);
            Assert.All(rows, line => Assert.True(line.Length < width));
        });
        return terminal;
    }

    [Theory]
    [InlineData(42, 16)]
    [InlineData(75, 24)]
    [InlineData(76, 16)]
    [InlineData(120, 36)]
    public void ThePlanKeepsTheSelectedHallAndConnectsTheThreeKeepers(int width, int height)
    {
        var run = BeforeCache();
        var history = run.History.ToArray();
        int turns = run.Turns;
        var frames = Visit(run, width, height, "d", "ь", "4", "0", "6", "0", "8", "0", "1", "0", "m", "q").Frames;
        Assert.Contains("M план", frames[0]);
        Assert.Contains("План лагеря", frames[2]);
        Assert.Contains("✓2", frames[2]);
        Assert.Contains("◈3", frames[2]);
        Assert.Contains("4◆", frames[2]);
        Assert.Contains("4 Кузнец", frames[2]);
        Assert.Contains("6 Торговец", frames[2]);
        Assert.Contains(width >= 76 ? "8 Хранитель хроники" : "8 Хроника", frames[2]);
        Assert.Contains("Тихий ход", frames[2]);
        Assert.Contains("Сокровищница", frames[2]);
        Assert.Contains("Алтарь охоты", frames[2]);
        Assert.Contains("40%", frames[2]);
        Assert.Contains("15%", frames[2]);
        Assert.Contains("6 з. за 2 оск.", frames[2]);
        Assert.Contains("Сумка и кузня", frames[3]);
        Assert.Contains("Лавка у спуска", frames[5]);
        Assert.Contains("Разбор боёв", frames[7]);
        Assert.Contains("Сокровищница — добыча", frames[9]);
        if (width >= 76 && height >= 24) Assert.Contains("Вход закроет тайник", frames[9]);
        Assert.Equal(frames[1], frames[^1]);
        Assert.Equal(turns, run.Turns);
        Assert.Equal(history, run.History);
    }

    [Theory]
    [InlineData(42, 16)]
    [InlineData(76, 16)]
    [InlineData(120, 36)]
    public void TheGuardianIsTheOnlyRouteAtTheGate(int width, int height)
    {
        var run = EchoCheckpoint.Before(4);
        var frames = Visit(run, width, height, "m", "d", "esc", "q").Frames;
        Assert.Contains("◈4◆", frames[1]);
        Assert.Contains("Ключник", frames[1]);
        Assert.Contains("Обязательный бой", frames[1]);
        Assert.Contains("Лечение 100%", frames[1]);
        Assert.DoesNotContain("Тихий ход", frames[1]);
        Assert.Equal(frames[1], frames[2]);
        Assert.Equal(frames[0], frames[3]);
    }

    [Theory]
    [InlineData(19)]
    [InlineData(20)]
    public void TheNarrowPlanNamesBothGuardiansAtTheEchoGate(int floor)
    {
        var run = EchoCheckpoint.Before(floor);
        var frame = Visit(run, 42, 16, "m", "q").Frames[1];
        Assert.Contains("✓17─✓18", frame);
        Assert.Contains($"◈{floor}", frame);
        Assert.Contains("20◆", frame);
        Assert.Contains(Dungeon.Gate(run.Seed, floor), frame);
    }

    [Fact]
    public void NeitherLookingAtTheCacheNorCancellingEitherConfirmationConsumesIt()
    {
        var run = BeforeCache();
        var history = run.History.ToArray();
        var frames = Visit(run, 42, 16, "m", "ч", "1", "1", "x", "2", "esc", "x", "0", "q").Frames;
        Assert.Contains("X тайник", frames[0]);
        Assert.Contains(CampCache.Name, frames[1]);
        Assert.Contains("Цена 6 золота · Награда 2 оск.", frames[2]);
        Assert.Contains("схема склепа · этаж 6", frames[2]);
        Assert.Contains("Заплатить смотрителю", frames[3]);
        Assert.Contains("схему склепа · этаж 6", frames[3]);
        Assert.Contains("Оставить тайник навсегда?", frames[6]);
        Assert.Equal(frames[1], frames[4]);
        Assert.Equal(frames[1], frames[7]);
        Assert.Equal(frames[1], frames[9]);
        Assert.Equal(history, run.History);
        Assert.NotNull(run.Cache);
        Assert.Null(run.CacheResult);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void OnlyTheConfirmedCacheChoiceIsSaved(bool open)
    {
        var run = BeforeCache();
        int gold = run.Hero.Gold, shards = run.Hero.Shards, turns = run.Turns, saves = 0;
        var terminal = new ScriptedTerminal("x", open ? "1" : "2", "2", "x", "m", "q") { Width = 42, Height = 16 };
        new CampScreen(new Session(run, new Menu(terminal), () => saves++)).Open();
        Assert.Equal(0, terminal.Remaining);
        Assert.Equal(1, saves);
        Assert.Equal(new Decision.Cache(open), run.History[^1]);
        Assert.Null(run.Cache);
        Assert.Equal(open, run.CacheResult?.Opened);
        Assert.Equal(open, run.SecretUnlocked);
        Assert.Equal(open ? gold - 6 : gold, run.Hero.Gold);
        Assert.Equal(open ? shards + 2 : shards, run.Hero.Shards);
        Assert.Equal(turns, run.Turns);
        Assert.Equal(3, run.DisplayDepth);
        Assert.Equal(terminal.Frames[3], terminal.Frames[4]);
        Assert.Contains(open ? "Тайник открыт" : "Тайник оставлен", terminal.Frames[5]);
    }

    [Fact]
    public void TheCacheCannotBeOpenedOnCredit()
    {
        var run = BeforeCache();
        run.Hero.Gold = 5;
        var frames = Visit(run, 42, 16, "x", "1", "0", "q").Frames;
        Assert.Contains("Не хватает 1 золота", frames[2]);
        Assert.Equal(frames[0], frames[3]);
        Assert.NotNull(run.Cache);
    }

    [Theory]
    [InlineData(42, 16)]
    [InlineData(75, 24)]
    [InlineData(76, 16)]
    [InlineData(120, 36)]
    public void TheRefugeLeadsToTheCurrentStakeAndItsFixedPrize(int width, int height)
    {
        var run = AtlasCheckpoint.Open();
        var history = run.History.ToArray();
        var frames = Visit(run, width, height, "m", "1", "1", "s", "0", "0", "q").Frames;
        Assert.Contains("План убежища", frames[1]);
        Assert.Contains("Карта", frames[1]);
        Assert.DoesNotContain("Этаж 25", frames[1]);
        foreach (bool peril in new[] { false, true })
        {
            var view = frames[peril ? 4 : 3];
            var crossing = run.Scout(new Decision.Venture(District.Foundry, peril))!.Visit!;
            Assert.Contains($"Тревога {crossing.Alarm}/{Atlas.MaxAlarm}", view);
            Assert.Contains(peril ? "Пролом" : "Дозор", view);
            Assert.Contains(crossing.Prize.Drops[0].Name, view);
            Assert.Contains($"{crossing.Prize.Gold} з.", view);
            Assert.Contains("◈1", view);
            Assert.Contains("3◆", view);
        }
        Assert.Equal(history, run.History);
    }

    [Theory]
    [InlineData(42, 16)]
    [InlineData(120, 36)]
    public void AtTheCrossroadsTheCarriedCargoIsSeparateFromTheNextPrize(int width, int height)
    {
        var run = AtlasCheckpoint.Open();
        Assert.True(run.Play(new Decision.Venture(District.Foundry, false)));
        AtlasCheckpoint.Finish(run);
        var city = run.Atlas!;
        var carried = city.Cargo;
        var terminal = new ScriptedTerminal("s", "0") { Width = width, Height = height };
        var session = new Session(run, new Menu(terminal), () => Assert.Fail("Просмотр не должен сохранять решение."));
        Assert.False(new AtlasScreen(session).Continue());
        Assert.Equal(0, terminal.Remaining);
        foreach (bool peril in new[] { false, true })
        {
            string view = terminal.Frames[peril ? 1 : 0];
            var crossing = run.Scout(new Decision.Venture(District.Foundry, peril))!.Visit!;
            Assert.Contains("✓1─◈2─3◆", view);
            Assert.Contains($"Добыча вылазки: {carried.Gold} з.", view);
            Assert.Contains($"За бой: {crossing.Prize.Gold} з.", view);
            Assert.Contains(crossing.Prize.Drops[0].Name, view);
        }
        Assert.Equal(carried, city.Cargo);
    }

    private static Campaign BeforeCache()
    {
        var run = Campaign.Start("Лис", CharacterClassEnum.Mage, 37);
        for (int i = 0; i < 2; i++)
        {
            Assert.True(run.Play(new Decision.Enter(Route.Shelter)));
            while (run.Battle is { } battle)
                Assert.True(run.Play(new Decision.Act(Expedition.Move(run.Hero, battle, run.Seed, Strategy.Tactical))));
        }
        Assert.Equal(3, run.DisplayDepth);
        return run;
    }
}
