using BossOfTheDungeons.Tests.Simulation;

namespace BossOfTheDungeons.Tests.Interface;

public sealed class SecretPassageTests
{
    [Theory]
    [InlineData(42, 16)]
    [InlineData(75, 24)]
    [InlineData(76, 16)]
    [InlineData(120, 36)]
    public void TheBridgeOfferCanBeInspectedAndLeftWithoutSpendingOrRerolling(int width, int height)
    {
        var run = EchoCheckpoint.Before(5);
        var history = run.History.ToArray();
        var terminal = new ScriptedTerminal("m", "ч", "0", "x", "2", "esc", "q") { Width = width, Height = height };
        new CampScreen(new Session(run, new Menu(terminal), () => Assert.Fail("Просмотр не меняет поход."))).Open();
        Assert.Equal(0, terminal.Remaining);
        var frames = terminal.Frames;
        Assert.Contains("X обмен", frames[0]);
        Assert.Contains("Обмен", frames[2]);
        Assert.Contains("этаж 6", frames[2]);
        Assert.Equal(frames[1], frames[3]);
        Assert.Equal(frames[2], frames[4]);
        Assert.Equal(frames[1], frames[6]);
        Assert.Equal(history, run.History);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TheOfferIsResolvedOnlyOnceAndItsActualTermsMatchThePreview(bool accept)
    {
        var run = EchoCheckpoint.Before(5);
        var trade = run.Trade!;
        int gold = run.Hero.Gold, shards = run.Hero.Shards, writes = 0;
        var terminal = new ScriptedTerminal("x", accept ? "1" : "2", "2", "x", "q") { Width = 42, Height = 16 };
        new CampScreen(new Session(run, new Menu(terminal), () => writes++)).Open();
        Assert.Equal(0, terminal.Remaining);
        Assert.Equal(1, writes);
        Assert.Contains(trade.Name, terminal.Frames[1]);
        Assert.Contains(trade.Terms, terminal.Frames[1]);
        Assert.Contains($"Золото {gold} → {gold + trade.Gold}", terminal.Frames[1]);
        Assert.Contains($"Осколки {shards} → {shards + trade.Shards}", terminal.Frames[1]);
        Assert.Equal(new Decision.Bargain(accept), run.History[^1]);
        Assert.Equal(accept, run.SecretUnlocked);
        Assert.Equal(gold + (accept ? trade.Gold : 0), run.Hero.Gold);
        Assert.Equal(shards + (accept ? trade.Shards : 0), run.Hero.Shards);
        Assert.Equal(terminal.Frames[3], terminal.Frames[4]);
        Assert.DoesNotContain("X обмен", terminal.Frames[3]);
    }

    [Fact]
    public void ABlockedTradeNeverShowsNegativeBalancesOrReachesConfirmation()
    {
        var run = EchoCheckpoint.Before(5);
        run.Hero.Gold = run.Hero.Shards = 0;
        var terminal = new ScriptedTerminal("x", "1", "esc", "q") { Width = 42, Height = 16 };
        new CampScreen(new Session(run, new Menu(terminal), () => Assert.Fail())).Open();
        Assert.Equal(0, terminal.Remaining);
        Assert.Contains("Не хватает", terminal.Frames[2]);
        Assert.DoesNotContain("→ -", terminal.Frames[2]);
        Assert.Equal(terminal.Frames[1], terminal.Frames[2]);
        Assert.NotNull(run.Trade);
    }

    private static Campaign SixthFloor(bool accept)
    {
        var run = EchoCheckpoint.Before(5);
        int before = run.History.Count;
        Assert.True(run.Play(new Decision.Bargain(accept)));
        foreach (var decision in EchoCheckpoint.Through(6).Skip(before))
            Assert.True(run.Play(decision));
        Assert.Equal(6, run.DisplayDepth);
        return run;
    }

    [Theory]
    [InlineData(42, 16)]
    [InlineData(75, 24)]
    [InlineData(76, 16)]
    [InlineData(100, 24)]
    [InlineData(101, 16)]
    [InlineData(120, 36)]
    public void TheFourthHallFitsThePlanAndScoutingAndIsStillSelectedAfterCancellation(int width, int height)
    {
        var run = SixthFloor(true);
        var history = run.History.ToArray();
        var terminal = new ScriptedTerminal("m", "a", "1", "4", "esc", "e", "1", "q") { Width = width, Height = height };
        new CampScreen(new Session(run, new Menu(terminal), () => Assert.Fail())).Open();
        var frames = terminal.Frames;
        Assert.Equal(0, terminal.Remaining);
        Assert.Contains("четвёртый зал", frames[0]);
        Assert.Contains("Затопленный склеп", frames[1]);
        Assert.Contains("▸ Затопленный склеп", frames[2]);
        Assert.Contains("50 золота · 126 опыта", frames[3]);
        Assert.Contains("Лечение 20% · Осколки 4", frames[3]);
        Assert.Contains("Реликвия · без печати", frames[3]);
        Assert.Contains("Сборщик долгов", frames[3]);
        Assert.Contains("Взыскание", frames[4]);
        Assert.Contains("шок на 3 такта", frames[4]);
        Assert.Contains("этаж 7, затем врата", frames[4]);
        Assert.Equal(frames[2], frames[5]);
        Assert.Equal(frames[4], frames[6]);
        Assert.Equal(frames[2], frames[7]);
        Assert.Equal(history, run.History);
        Assert.All(frames, frame =>
        {
            var lines = frame.Split('\n');
            Assert.Equal(height, lines.Length);
            Assert.All(lines, line => Assert.True(line.Length < width));
        });
    }

    [Fact]
    public void APlayerWhoDeclinedCannotChooseTheFourthHallByItsNumber()
    {
        var run = SixthFloor(false);
        var history = run.History.ToArray();
        var terminal = new ScriptedTerminal("m", "1", "4", "esc", "q") { Width = 120, Height = 36 };
        new CampScreen(new Session(run, new Menu(terminal), () => Assert.Fail())).Open();
        Assert.Equal(0, terminal.Remaining);
        Assert.All(terminal.Frames, frame => Assert.DoesNotContain("склеп", frame));
        Assert.Equal(history, run.History);
    }

    [Fact]
    public void RiskConfirmationPrecedesPrayerChoiceAndOnlyEnteringConsumesThePrayer()
    {
        var run = SixthFloor(true);
        run.Hero.AddPrayer(Prayer.Protection, 1);
        int writes = 0;
        var terminal = new ScriptedTerminal("1", "4", "2", "0", "e", "2", "2", "2") { Width = 42, Height = 16 };
        new CampScreen(new Session(run, new Menu(terminal), () => writes++)).Open();
        Assert.Equal(0, terminal.Remaining);
        Assert.Equal(1, writes);
        Assert.Contains("Войти в склеп", terminal.Frames[2]);
        Assert.Contains("Молитва перед боем", terminal.Frames[3]);
        Assert.Equal(Route.Secret, run.Battle!.Room.Route);
        Assert.Equal(Prayer.Protection, run.Battle.Prayer);
        Assert.Equal(0, run.Hero.Count(Prayer.Protection));
        Assert.Equal(EnemyKind.Tollkeeper, Assert.Single(run.Battle.Enemies).Kind);
    }
}
